//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Packets.ClientPackets.Commands;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Miniland
{
    public class MinilandInvitePacketHandler(IMinilandVisitService minilandVisitService)
        : PacketHandler<MinilandInvitePacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(MinilandInvitePacket packet, ClientSession session) =>
            minilandVisitService.InviteAsync(session, packet.CharacterName ?? string.Empty);
    }
}
