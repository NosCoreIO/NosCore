//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ArenaService;
using NosCore.Packets.ClientPackets.Event;

namespace NosCore.PacketHandlers.Game
{
    public sealed class ArenaPacketHandler(IArenaEntryService arenaEntry)
        : PacketHandler<ArenaPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(ArenaPacket packet, ClientSession session) =>
            packet.Confirmed ? arenaEntry.EnterAsync(session, packet.Type) : Task.CompletedTask;
    }
}
