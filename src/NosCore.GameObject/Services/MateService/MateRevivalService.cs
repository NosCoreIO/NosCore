//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Core.Observability;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

using NosCore.Data.Enumerations.Map;

namespace NosCore.GameObject.Services.MateService
{
    public sealed class MateRevivalService(
        IItemCatalog itemCatalog,
        ISessionRegistry sessionRegistry,
        IClock clock,
        IPartnerSpecialistService partnerSpecialistService,
        IPartnerSkillCatalog partnerSkillCatalog,
        IPetSkillBarService petSkillBarService,
        IMateBlessingService mateBlessingService,
        ILogger<MateRevivalService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IMateRevivalService, ISingletonService
    {
        public const short SeedsRequired = 5;
        public static readonly Duration ReviveDelay = Duration.FromMinutes(3);

        // Officially a NosMate knocked out in a raid is back beside its owner 1.0 to 1.3 s later with
        // half its HP, still in the team: no seed spent, no word, no trip home (Fafnir, 2026-12-15/16).
        public static readonly Duration RaidReviveDelay = Duration.FromMilliseconds(1200);

        public async Task KnockOutAsync(PlayerComponentBundle owner, Mate mate)
        {
            if (mate.Entity is { MapInstance: { } mapInstance })
            {
                await mate.DespawnAsync(mapInstance);
            }

            if (owner.MapInstance?.MapInstanceType == MapInstanceType.RaidInstance)
            {
                mate.Hp = 0;
                mate.RevivesAtHalf = true;
                mate.RevivesAt = clock.GetCurrentInstant().Plus(RaidReviveDelay);
                await petSkillBarService.RefreshAsync(owner);
                return;
            }

            await partnerSpecialistService.UntransformAsync(owner, mate);
            await petSkillBarService.RefreshAsync(owner);

            if (!(mate.MateType == MateType.Pet ? owner.PetAutoRelive : owner.PartnerAutoRelive))
            {
                await SendHomeAsync(owner, mate, Game18NConstString.NosMateDeadMiniland);
                return;
            }

            var seedOfPower = itemCatalog.GetMaterialVNum(MaterialType.SeedOfPower);
            if (owner.InventoryService.CountItem(seedOfPower) < SeedsRequired)
            {
                await SendHomeAsync(owner, mate, Game18NConstString.NosMateDeadNoMorePowerSeed);
                return;
            }

            await owner.SendPacketsAsync(owner.InventoryService.RemoveItemAmountByVNum(seedOfPower, SeedsRequired));
            mate.Hp = 0;
            mate.RevivesAt = clock.GetCurrentInstant().Plus(ReviveDelay);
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
                await owner.SendPacketAsync(mate.GenerateCond());
            }

            await petSkillBarService.RefreshAsync(owner);
        }

        private async Task ReviveAsync(PlayerComponentBundle owner, Mate mate, MapInstance mapInstance)
        {
            mate.RevivesAt = null;
            mate.Refill();
            if (mate.RevivesAtHalf)
            {
                mate.RevivesAtHalf = false;
                mate.Hp = mate.MaxHp / 2;
            }
            if (!mate.IsTeamMember || mate.Entity != null || owner.IsVehicled)
            {
                return;
            }

            var (_, x, y) = MatePlacement.Arrange(owner.PositionX, owner.PositionY, mapInstance.Map, new[] { mate })[0];
            await mate.SpawnAsync(owner, mapInstance, x, y, partnerSkillCatalog);
            await owner.SendPacketAsync(mate.GenerateCond());
            await owner.SendPacketAsync(mate.GeneratePst());
            await petSkillBarService.RefreshAsync(owner);
            await mateBlessingService.BlessAsync(owner);
        }

        private async Task SendHomeAsync(PlayerComponentBundle owner, Mate mate, Game18NConstString message)
        {
            mate.IsTeamMember = false;
            mate.Refill();
            await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, message));
            await owner.SendPacketsAsync(owner.GenerateMateRoster(partnerSkillCatalog));
            await owner.SendPacketAsync(owner.GeneratePinit());
        }
    }
}
