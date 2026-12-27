//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ClientPackets.Families;
using NosCore.Packets.ServerPackets.Families;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Family
{
    public class TodayPacketHandler : FamilyRequestHandler<TodayPacket>, IWorldPacketHandler
    {
        protected override Task ExecuteInFamilyAsync(TodayPacket packet, ClientSession session) =>
            session.SendPacketAsync(new TodayStcPacket());
    }
}
