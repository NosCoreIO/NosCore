//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Interfaces;
using System.Linq;

namespace NosCore.Tests.Shared.BDD.Steps
{
    public static class PacketSteps
    {
        public static TPacket? GetLastPacket<TPacket>(this ClientSession session) where TPacket : class, IPacket
        {
            return (TPacket?)session.LastPackets.FirstOrDefault(s => s is TPacket);
        }
    }
}
