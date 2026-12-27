//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.EngagementService;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.LobbyService
{
    public static class SignUpRules
    {
        // False when something stands in the way, which the player is told.
        public static async Task<bool> MaySignUpAsync(this IEngagementService engagements, ClientSession session, Undertaking undertaking)
        {
            if (engagements.RefusalFor(session.Character, undertaking) is not { } refusal)
            {
                return true;
            }

            if (refusal.Line is { } line)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, line));
                await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, line));
            }

            return false;
        }
    }
}
