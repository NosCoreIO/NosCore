//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.LoyaltyService;
using System;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.MateService
{
    public sealed class MateLoyaltyService(
        ISessionRegistry sessionRegistry,
        IMinilandRegistry minilandRegistry,
        IRandomProvider random,
        IClock clock,
        IPartnerSkillCatalog partnerSkillCatalog,
        ILoyaltyService loyaltyService) : IMateLoyaltyService, ISingletonService
    {
        public static readonly Duration MinilandGainInterval = Duration.FromSeconds(5);

        public Task HitAsync(PlayerComponentBundle owner, Mate mate) =>
            random.RollsPercent(loyaltyService.HitLossRate)
                ? LoseAsync(owner, mate, (short)random.Next(loyaltyService.MinHitLoss, loyaltyService.MaxHitLoss + 1))
                : Task.CompletedTask;

        public Task KnockedOutAsync(PlayerComponentBundle owner, Mate mate) => LoseAsync(owner, mate, loyaltyService.KnockOutLoss);

        // An owner's mates win back loyalty while the owner is in their own Miniland.
        public async Task TickAsync(MapInstance mapInstance)
        {
            if (minilandRegistry.GetByMapInstanceId(mapInstance.MapInstanceId) is not { } miniland
                || sessionRegistry.Character(miniland.OwnerId) is not { } owner
                || owner.MapInstanceId != mapInstance.MapInstanceId)
            {
                return;
            }

            var now = clock.GetCurrentInstant();
            foreach (var mate in owner.Mates.Values.Where(m => m.Loyalty < loyaltyService.MaxLoyalty && m.NextLoyaltyGainAt <= now))
            {
                mate.NextLoyaltyGainAt = clock.GetCurrentInstant().Plus(MinilandGainInterval);
                mate.Loyalty = (short)Math.Min(mate.Loyalty + loyaltyService.MinilandGain, loyaltyService.MaxLoyalty);
                await RefreshAsync(owner, mate);
            }
        }

        private async Task LoseAsync(PlayerComponentBundle owner, Mate mate, short amount)
        {
            if (mate.Loyalty <= 0)
            {
                return;
            }

            mate.Loyalty = (short)Math.Max(mate.Loyalty - amount, 0);
            await RefreshAsync(owner, mate);
            if (mate.Loyalty > 0)
            {
                return;
            }

            await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.PetLoyaltyIsEmpty));
            await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.FeedPetOrGoToMiniland));
        }

        private Task RefreshAsync(PlayerComponentBundle owner, Mate mate) =>
            owner.SendPacketAsync(mate.MateType == MateType.Pet
                ? mate.GenerateScp()
                : mate.GenerateScn(owner.Inventory, partnerSkillCatalog));
    }
}
