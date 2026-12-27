//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.EngagementService;
using NosCore.Packets.Enumerations;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.LobbyService
{
    public static class SignUpRules
    {
        // False when something stands in the way, which the player is told.
        public static async Task<bool> MaySignUpAsync(this IEngagementService engagements, ClientSession session, Undertaking undertaking)
        {
            if (engagements.RefusalFor(session.Character, undertaking) == null)
            {
                return true;
            }

            await engagements.TellWhyNotAsync(session, undertaking);
            return false;
        }

        // Those still free to play when the sign-up closes; the others are told what stands in their way.
        public static async Task<List<ClientSession>> WhoMayPlayAsync(this IEngagementService engagements,
            IEnumerable<ClientSession> signedUp, Undertaking undertaking)
        {
            var free = new List<ClientSession>();
            await signedUp.ForEachPlayerAsync((session, _) =>
            {
                if (!engagements.Allows(session, undertaking))
                {
                    return engagements.TellWhyNotAsync(session, undertaking);
                }

                free.Add(session);
                return Task.CompletedTask;
            });

            return free;
        }

        public static async Task TellWhyNotAsync(this IEngagementService engagements, ClientSession session, Undertaking undertaking)
        {
            if (!session.TryGetCharacter(out var player) || engagements.RefusalFor(player, undertaking)?.Line is not { } line)
            {
                return;
            }

            await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, line));
            await session.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, line));
        }
    }
}
