//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Login;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.LoginService
{
    public static class LoginRefusalExtensions
    {
        public static async Task RefuseLoginAsync(this ClientSession session, LoginFailType reason)
        {
            await session.SendPacketAsync(new FailcPacket { Type = reason });
            await session.DisconnectAsync();
        }
    }
}
