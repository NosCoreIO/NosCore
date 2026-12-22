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
    // Opens the skill button of the Bushi King Defence raid. Every packet trace carries 1267.
    [PacketHeader("toris_o", Scope.InGame)]
    public class TorisOpenPacket : PacketBase
    {
        [PacketIndex(0)]
        public short Icon { get; set; } = 1267;
    }
}
