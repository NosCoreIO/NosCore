//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.Data.CommandPackets;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.PlayerRefreshService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;

namespace NosCore.PacketHandlers.Command
{
    public class ChangeGenderPacketHandler(IPlayerRefreshService playerRefresh) : PacketHandler<ChangeGenderPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(ChangeGenderPacket _, ClientSession session)
        {
            await session.Character.ChangeGenderAsync(playerRefresh);
        }
    }
}
