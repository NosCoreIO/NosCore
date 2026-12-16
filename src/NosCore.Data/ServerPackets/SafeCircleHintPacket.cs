//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets;
using NosCore.Packets.Attributes;
using NosCore.Packets.Enumerations;

namespace NosCore.Data.ServerPackets
{
    // hidn 0 <angle> <x> <y>: a dowsing rod that found nothing points from where it was used to the hidden safe circle,
    // the angle in radians, atan2(circle y - y, circle x - x), y pointing down, written with at most two decimals
    // (official, 2026-12-17: "hidn 0 0.98 84 70", "hidn 0 -1.4 79 82"). NosCore.Packets' own HidnPacket is a client
    // packet with a whole-number angle and no kind, so this one stands in for it.
    [PacketHeader("hidn", Scope.InGame)]
    public class SafeCircleHintPacket : PacketBase
    {
        [PacketIndex(0)]
        public byte Kind { get; set; }

        [PacketIndex(1)]
        public required string Angle { get; set; }

        [PacketIndex(2)]
        public short PositionX { get; set; }

        [PacketIndex(3)]
        public short PositionY { get; set; }

        public static SafeCircleHintPacket Towards(short fromX, short fromY, short toX, short toY) => new()
        {
            Angle = System.Math.Atan2(toY - fromY, toX - fromX).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
            PositionX = fromX,
            PositionY = fromY
        };
    }
}
