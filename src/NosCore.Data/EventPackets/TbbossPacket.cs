//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets;
using NosCore.Packets.Attributes;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.Data.EventPackets
{
    // The HP bar of the blue king in the Bushi King Defence raid.
    [PacketHeader("tbboss", Scope.InGame)]
    public class TbbossPacket : PacketBase
    {
        [PacketIndex(0)]
        public VisualType VisualType { get; set; } = VisualType.Monster;

        [PacketIndex(1)]
        public long VisualId { get; set; }

        [PacketIndex(2)]
        public int Hp { get; set; }

        [PacketIndex(3)]
        public int MaxHp { get; set; }
    }
}
