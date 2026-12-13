//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService;
using NosCore.Packets.ClientPackets.UI;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Game
{
    public class GopPacketHandler(ICharacterOptionService characterOptionService)
        : PacketHandler<GopPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(GopPacket packet, ClientSession session) =>
            characterOptionService.SetAsync(session, packet.Option, packet.IsActive);
    }
}
