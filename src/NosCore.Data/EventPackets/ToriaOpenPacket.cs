//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets;
using NosCore.Packets.Attributes;
using NosCore.Packets.Enumerations;

namespace NosCore.Data.EventPackets
{
    // Opens the attack button of the Bushi King Defence raid. Every packet trace carries 1266.
    [PacketHeader("toria_o", Scope.InGame)]
    public class ToriaOpenPacket : PacketBase
    {
        [PacketIndex(0)]
        public short Icon { get; set; } = 1266;
    }
}
