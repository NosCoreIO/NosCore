//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.AuthService;
using NosCore.Packets.ClientPackets.Infrastructure;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.CharacterScreen
{
    public class DacPacketHandler(IWorldEntryService worldEntry) : PacketHandler<DacPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(DacPacket packet, ClientSession clientSession) =>
            worldEntry.ChangeChannelAsync(clientSession, packet.AccountName, packet.Slot);
    }
}
