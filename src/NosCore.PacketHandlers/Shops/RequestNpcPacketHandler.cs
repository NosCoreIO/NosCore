//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Packets.ClientPackets.Npcs;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Shops
{
    public class RequestNpcPacketHandler(INpcRequestService npcRequestService) : PacketHandler<RequestNpcPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(RequestNpcPacket packet, ClientSession clientSession) =>
            npcRequestService.RequestAsync(clientSession, packet);
    }
}
