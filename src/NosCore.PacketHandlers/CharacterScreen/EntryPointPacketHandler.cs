//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.AuthService;
using NosCore.Data.CommandPackets;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.CharacterScreen
{
    public class EntryPointPacketHandler(IWorldEntryService worldEntry) : PacketHandler<EntryPointPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(EntryPointPacket packet, ClientSession clientSession) =>
            worldEntry.EnterAsync(clientSession, packet.Name, packet.Password);
    }
}
