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
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.MateService
{
    // Only a pet's loyalty moves; a partner keeps what it has.
    public sealed class MateLoyaltyService(
        ISessionRegistry sessionRegistry,
        IMinilandRegistry minilandRegistry,
        IClock clock,
        ILoyaltyService loyaltyService) : IMateLoyaltyService, ISingletonService
    {
        public static readonly Duration ChangeInterval = Duration.FromSeconds(10);
        private static readonly Duration FightWindow = Duration.FromSeconds(15);
        private const short FightLoss = 1;

        public Task KnockedOutAsync(PlayerComponentBundle owner, Mate mate) => LoseAsync(owner, mate, loyaltyService.KnockOutLoss);

        // Every pet wins loyalty back while its owner is in a Miniland, theirs or not; the one that is out loses some
        // for as long as it fights itself. A fight does not restart the clock.
        public async Task TickAsync(MapInstance mapInstance)
        {
            var now = clock.GetCurrentInstant();
            var inMiniland = minilandRegistry.GetByMapInstanceId(mapInstance.MapInstanceId) != null;
            foreach (var session in sessionRegistry.GetClientSessionsByMapInstance(mapInstance.MapInstanceId))
            {
                if (!session.HasPlayerEntity)
                {
                    continue;
                }

                var owner = session.Character;
                foreach (var pet in owner.Mates.Values.Where(m => m.MateType == MateType.Pet && m.NextLoyaltyChangeAt <= now))
                {
                    pet.NextLoyaltyChangeAt = now.Plus(ChangeInterval);
                    if (inMiniland)
                    {
                        await GainAsync(owner, pet);
                    }
                    else if (pet.Entity is { IsAlive: true } entity
                        && (now - entity.LastAttack <= FightWindow || now - entity.LastDamaged <= FightWindow))
                    {
                        await LoseAsync(owner, pet, FightLoss);
                    }
                }
            }
        }

        private async Task GainAsync(PlayerComponentBundle owner, Mate pet)
        {
            if (pet.Loyalty >= loyaltyService.MaxLoyalty)
            {
                return;
            }

            pet.SetLoyalty(Math.Min(pet.Loyalty + loyaltyService.MinilandGain, loyaltyService.MaxLoyalty));
            await owner.SendPacketAsync(pet.GenerateScp());
        }

        private static async Task LoseAsync(PlayerComponentBundle owner, Mate pet, short amount)
        {
            if (pet.MateType != MateType.Pet || pet.Loyalty <= 0)
            {
                return;
            }

            pet.SetLoyalty(Math.Max(pet.Loyalty - amount, 0));
            await owner.SendPacketAsync(pet.GenerateScp());
            if (pet.Loyalty > 0)
            {
                return;
            }

            await owner.SendPacketsAsync(owner.GenerateRefusal(Game18NConstString.PetLoyaltyIsEmpty));
            await owner.SendPacketAsync(owner.GenerateSayi(SayColorType.Red, Game18NConstString.FeedPetOrGoToMiniland));
        }
    }
}
