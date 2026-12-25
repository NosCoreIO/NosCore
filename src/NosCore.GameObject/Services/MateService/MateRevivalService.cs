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
using NosCore.GameObject.Services.MinilandService;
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
        IMinilandRegistry minilandRegistry,
        IRandomProvider random,
        IGameEventDispatcher gameEvents,
        ILogger<MateRevivalService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IMateRevivalService, ISingletonService
    {
        public static readonly Duration ReviveDelay = Duration.FromMinutes(3);
        private const int RevivalHealthPercentage = 50;
        public static readonly Duration AngelDelay = Duration.FromMilliseconds(1400);
        public static readonly Duration HomeDelay = Duration.FromMilliseconds(2100);

        public async Task KnockOutAsync(PlayerComponentBundle owner, Mate mate)
        {
            if (mate.Entity is { MapInstance: { } mapInstance })
            {
                mate.Fall(mapInstance);
            }

            await petSkillBarService.RefreshAsync(owner);

            if (IsAtHome(owner, owner.MapInstance))
            {
                await FallAtHomeAsync(owner, mate);
                return;
            }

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

            var revivesAt = clock.GetCurrentInstant().Plus(ReviveDelay);
            if (!mate.TryKnockOut(revivesAt, RevivalHealthPercentage))
            {
                await SendHomeAsync(owner, mate, Game18NConstString.NosMateDeadMiniland);
                return;
            }

            // The body goes before the revival, by as long as its creature takes to come back in the wild.
            mate.BodyLeavesAt = revivesAt - Duration.FromMilliseconds(mate.NpcMonster.RespawnTime * 100);

            await owner.SendPacketsAsync(inventoryService.RemoveItemAmountByVNum(owner, seedOfPower, price.SeedsOfPower));
            if (mate.MateType == MateType.Partner)
            {
                await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NosmateDeadThreeMinutes));
            }

            await owner.SendPacketAsync(owner.GenerateSayi(SayColorType.Yellow, Game18NConstString.FivePowerSeedUsed));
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
                foreach (var mate in owner.Mates.Values.Where(s => s.BodyLeavesAt <= now))
                {
                    await mate.TakeBodyAwayAsync();
                }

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
            if (owner.MapInstance is not { } mapInstance || owner.KeepsTeamAway())
            {
                return;
            }

            var team = owner.Mates.Values.Where(s => s.IsTeamMember && s.Entity != null).ToList();
            foreach (var (mate, mateX, mateY) in MatePlacement.Arrange(x, y, mapInstance.Map, team))
            {
                await mate.WaitAwayAsync(mapInstance);
                await mate.SpawnAsync(owner, mapInstance, mateX, mateY, partnerSkillCatalog);
                await mate.RefreshMovementAsync(gameEvents);
            }

            await petSkillBarService.RefreshAsync(owner);
        }

        public async Task GetUpAtHomeAsync(PlayerComponentBundle owner, MapInstance destination)
        {
            if (!IsAtHome(owner, destination))
            {
                return;
            }

            foreach (var mate in owner.Mates.Values.Where(s => s.State == MateState.Recovering && s.TryRecover()))
            {
                mate.Hp = 1;
                await owner.SendPacketAsync(mate.GenerateSheet(owner.Inventory, partnerSkillCatalog));
            }
        }

        private bool IsAtHome(PlayerComponentBundle owner, MapInstance map) =>
            minilandRegistry.GetByMapInstanceId(map.MapInstanceId)?.OwnerId == owner.CharacterId;

        // In its owner's Miniland a mate, such as one beaten by a trainer, gets up by itself.
        private async Task FallAtHomeAsync(PlayerComponentBundle owner, Mate mate)
        {
            if (mate.TryKnockOut(clock.GetCurrentInstant().Plus(HomeDelay), RevivalHealthPercentage))
            {
                await owner.SendPacketAsync(mate.GeneratePst());
                return;
            }

            StandUp(mate, RevivalHealthPercentage);
            var (x, y) = MatePlacement.MinilandSpot(mate, owner.MapInstance.Map, random);
            await mate.SpawnAsync(owner, owner.MapInstance, x, y, partnerSkillCatalog);
            await owner.SendPacketAsync(mate.GenerateSheet(owner.Inventory, partnerSkillCatalog));
        }

        private static void StandUp(Mate mate, int healthPercentage)
        {
            mate.Refill();
            mate.Hp = Math.Max(1, mate.MaxHp * healthPercentage / 100);
        }

        private async Task ReviveAsync(PlayerComponentBundle owner, Mate mate, MapInstance mapInstance)
        {
            if (!mate.TryRecover())
            {
                return;
            }

            StandUp(mate, mate.RevivalHealth);
            if (owner.KeepsTeamAway())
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

        // A held guardian angel is spent before anything else, the weakest first, and the mate is back beside its
        // owner a moment later with the share of HP the angel gives. The family bonus can keep the angel from being used up.
        private async Task<bool> TryGuardianAngelAsync(PlayerComponentBundle owner, Mate mate)
        {
            var effect = mate.MateType == MateType.Pet ? ItemEffectType.PetGuardianAngel : ItemEffectType.PartnerGuardianAngel;
            var angel = owner.Inventory.Values
                .Where(s => s.ItemInstance.Item?.Effect == effect && s.ItemInstance.Amount > 0)
                .OrderBy(s => s.ItemInstance.Item?.EffectValue)
                .FirstOrDefault();
            if (angel?.ItemInstance.Item is not { } item || owner.KeepsTeamAway()
                || !mate.TryKnockOut(clock.GetCurrentInstant().Plus(AngelDelay), item.EffectValue))
            {
                return false;
            }

            if (!random.RollsPercent(owner.Family.BonusValue(FamilyBonus.GuardianAngelPreservation, itemCatalog)))
            {
                await owner.UseUpOneAsync(inventoryService, angel);
            }

            await owner.SendPacketAsync(mate.GeneratePst());
            return true;
        }

        private async Task SendHomeAsync(PlayerComponentBundle owner, Mate mate, Game18NConstString message)
        {
            await mate.TakeBodyAwayAsync();
            await partnerSpecialistService.UntransformAsync(owner, mate);
            mate.TryGoHome();
            StandUp(mate, RevivalHealthPercentage);
            await mateBlessingService.EndAsync(owner, mate);
            await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, message));
            await owner.SendPacketsAsync(owner.GenerateMateRoster(partnerSkillCatalog));
            await owner.SendPartyPanelAsync();
        }
    }
}
