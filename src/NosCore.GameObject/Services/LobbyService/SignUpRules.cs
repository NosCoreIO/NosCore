//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.LobbyService
{
    public static class SignUpRules
    {
        public static bool CanJoin(this ClientSession session) =>
            session.PlayerIs(player => player.IsAlive && player.MapInstance?.Kind.IsOpenWorld == true);

        // True when the player is in a raid team, which they are then told keeps them out of the event.
        public static async Task<bool> RefusesRaidTeamAsync(this ClientSession session)
        {
            if (session.Character.Group.Raid == null)
            {
                return false;
            }

            await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.YouCantRegisterWhileYoureOnRaid));
            await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.YouCantRegisterWhileYoureOnRaid));
            return true;
        }
    }
}
