//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Core.Observability;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Services.ServicePriceService;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.MateService
{
    public sealed class MateRevivalService(IInventoryService inventoryService,
        IItemCatalog itemCatalog,
        IServicePriceCatalog prices,
        ISessionRegistry sessionRegistry,
        IClock clock,
        IPartnerSpecialistService partnerSpecialistService,
        IPartnerSkillCatalog partnerSkillCatalog,
        IPetSkillBarService petSkillBarService,
        IMateBlessingService mateBlessingService,
        IRandomProvider random,
        IGameEventDispatcher gameEvents,
        ILogger<MateRevivalService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IMateRevivalService, ISingletonService
    {
        public static readonly Duration ReviveDelay = Duration.FromMinutes(3);

        public async Task KnockOutAsync(PlayerComponentBundle owner, Mate mate)
        {
            if (mate.Entity is { MapInstance: { } mapInstance })
            {
                await mate.DespawnAsync(mapInstance);
            }

            await partnerSpecialistService.UntransformAsync(owner, mate);
            await petSkillBarService.RefreshAsync(owner);

            if (await TryGuardianAngelAsync(owner, mate))
            {
                return;
            }

            if (!(mate.MateType == MateType.Pet ? owner.PetAutoRelive : owner.PartnerAutoRelive))
            {
                await SendHomeAsync(owner, mate, Game18NConstString.NosMateDeadMiniland);
                return;
            }

            var seedOfPower = itemCatalog.GetMaterialVNum(MaterialType.SeedOfPower);
            if (prices.Find(ServicePriceType.MateRevival) is not { } price
                || owner.Inventory.CountItem(seedOfPower) < price.SeedsOfPower)
            {
                await SendHomeAsync(owner, mate, Game18NConstString.NosMateDeadNoMorePowerSeed);
                return;
            }

            if (!mate.TryKnockOut(clock.GetCurrentInstant().Plus(ReviveDelay)))
            {
                await SendHomeAsync(owner, mate, Game18NConstString.NosMateDeadMiniland);
                return;
            }

            await owner.SendPacketsAsync(inventoryService.RemoveItemAmountByVNum(owner, seedOfPower, price.SeedsOfPower));
            await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.FivePowerSeedUsed));
            await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NosmateDeadThreeMinutes));
            await owner.SendPacketAsync(mate.GeneratePst());
        }

        public async Task TickAsync(MapInstance mapInstance)
        {
            var now = clock.GetCurrentInstant();
            foreach (var session in sessionRegistry.GetClientSessionsByMapInstance(mapInstance.MapInstanceId))
            {
                if (!session.HasPlayerEntity)
                {
                    continue;
                }

                var owner = session.Character;
                foreach (var mate in owner.Mates.Values.Where(s => s.RevivesAt <= now))
                {
                    try
                    {
                        await ReviveAsync(owner, mate, mapInstance);
                    }
                    catch (Exception ex)
                    {
                        NosCoreMetrics.RecordFailure(FailureBoundary.MapEntity);
                        logger.LogWarning(ex, logLanguage[LogLanguageKey.MATE_REVIVAL_FAILED], mate.MateId);
                    }
                }
            }
        }

        public async Task RejoinOwnerAsync(PlayerComponentBundle owner, short x, short y)
        {
            if (owner.MapInstance is not { } mapInstance || owner.IsVehicled)
            {
                return;
            }

            var team = owner.Mates.Values.Where(s => s.IsTeamMember && s.Entity != null).ToList();
            foreach (var (mate, mateX, mateY) in MatePlacement.Arrange(x, y, mapInstance.Map, team))
            {
                await mate.DespawnAsync(mapInstance);
                await mate.SpawnAsync(owner, mapInstance, mateX, mateY, partnerSkillCatalog);
                await mate.RefreshMovementAsync(gameEvents);
            }

            await petSkillBarService.RefreshAsync(owner);
        }

        private async Task ReviveAsync(PlayerComponentBundle owner, Mate mate, MapInstance mapInstance)
        {
            if (!mate.TryRecover() || owner.IsVehicled)
            {
                return;
            }

            var (x, y) = MatePlacement.Beside(owner, mapInstance.Map, mate);
            await mate.SpawnAsync(owner, mapInstance, x, y, partnerSkillCatalog);
            await mate.RefreshMovementAsync(gameEvents);
            await owner.SendPacketAsync(mate.GeneratePst());
            await petSkillBarService.RefreshAsync(owner);
            await mateBlessingService.BlessAsync(owner);
        }

        // A held guardian angel is spent before anything else, the weakest first, and the mate comes back beside
        // its owner with the share of HP the angel gives. The family bonus can keep the angel from being used up.
        private async Task<bool> TryGuardianAngelAsync(PlayerComponentBundle owner, Mate mate)
        {
            var effect = mate.MateType == MateType.Pet ? ItemEffectType.PetGuardianAngel : ItemEffectType.PartnerGuardianAngel;
            var angel = owner.Inventory.Values
                .Where(s => s.ItemInstance.Item?.Effect == effect && s.ItemInstance.Amount > 0)
                .OrderBy(s => s.ItemInstance.Item?.EffectValue)
                .FirstOrDefault();
            if (angel?.ItemInstance.Item is not { } item || owner.MapInstance is not { } mapInstance || owner.IsVehicled)
            {
                return false;
            }

            if (!random.RollsPercent(owner.Family.BonusValue(FamilyBonus.GuardianAngelPreservation, itemCatalog)))
            {
                await owner.UseUpOneAsync(inventoryService, angel);
            }

            mate.Refill();
            mate.Hp = Math.Max(1, mate.MaxHp * item.EffectValue / 100);
            if (mate.IsTeamMember)
            {
                var (x, y) = MatePlacement.Beside(owner, mapInstance.Map, mate);
                await mate.SpawnAsync(owner, mapInstance, x, y, partnerSkillCatalog);
                await mate.RefreshMovementAsync(gameEvents);
            }

            await owner.SendPacketAsync(mate.GeneratePst());
            await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, mate.MateType == MateType.Pet
                ? Game18NConstString.GuardianProtectPet
                : Game18NConstString.GuardianSaved));
            await petSkillBarService.RefreshAsync(owner);
            await mateBlessingService.BlessAsync(owner);
            return true;
        }

        private async Task SendHomeAsync(PlayerComponentBundle owner, Mate mate, Game18NConstString message)
        {
            mate.TryGoHome();
            mate.Refill();
            await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, message));
            await owner.SendPacketsAsync(owner.GenerateMateRoster(partnerSkillCatalog));
            await owner.SendPartyPanelAsync();
        }
    }
}
