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
        private const short FightLoss = 1;

        public Task KnockedOutAsync(PlayerComponentBundle owner, Mate mate) => LoseAsync(owner, mate, loyaltyService.KnockOutLoss);

        // Pets win loyalty back while their owner is in their own Miniland, and the one that is out loses some for as
        // long as the fight lasts.
        public async Task TickAsync(MapInstance mapInstance)
        {
            var now = clock.GetCurrentInstant();
            var minilandOwner = minilandRegistry.GetByMapInstanceId(mapInstance.MapInstanceId)?.OwnerId;
            foreach (var session in sessionRegistry.GetClientSessionsByMapInstance(mapInstance.MapInstanceId))
            {
                if (!session.HasPlayerEntity)
                {
                    continue;
                }

                var owner = session.Character;
                foreach (var pet in owner.Mates.Values.Where(m => m.MateType == MateType.Pet && m.NextLoyaltyChangeAt <= now))
                {
                    if (owner.CharacterId == minilandOwner)
                    {
                        pet.NextLoyaltyChangeAt = now.Plus(ChangeInterval);
                        await GainAsync(owner, pet);
                    }
                    else if (pet.Entity is { IsAlive: true } entity && IsFighting(owner, entity, now))
                    {
                        pet.NextLoyaltyChangeAt = now.Plus(ChangeInterval);
                        await LoseAsync(owner, pet, FightLoss);
                    }
                }
            }
        }

        private static bool IsFighting(PlayerComponentBundle owner, MateComponentBundle pet, Instant now) =>
            now - owner.LastAttack < ChangeInterval || now - owner.LastDamaged < ChangeInterval
            || now - pet.LastAttack < ChangeInterval || now - pet.LastDamaged < ChangeInterval;

        private async Task GainAsync(PlayerComponentBundle owner, Mate pet)
        {
            if (pet.Loyalty >= loyaltyService.MaxLoyalty)
            {
                return;
            }

            pet.Loyalty = (short)Math.Min(pet.Loyalty + loyaltyService.MinilandGain, loyaltyService.MaxLoyalty);
            await owner.SendPacketAsync(pet.GenerateScp());
        }

        private static async Task LoseAsync(PlayerComponentBundle owner, Mate pet, short amount)
        {
            if (pet.MateType != MateType.Pet || pet.Loyalty <= 0)
            {
                return;
            }

            pet.Loyalty = (short)Math.Max(pet.Loyalty - amount, 0);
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
