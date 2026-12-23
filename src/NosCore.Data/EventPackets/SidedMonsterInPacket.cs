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
    // A monster of the Bushi King Defence raid coming into view. It is the in line of any monster, except that
    // the field the packet library reads as a faction carries the side the monster fights for, 1 or 2, which
    // the library's faction has no name for.
    [PacketHeader("in", Scope.InGame)]
    public class SidedMonsterInPacket : PacketBase
    {
        [PacketIndex(0)]
        public VisualType VisualType { get; set; } = VisualType.Monster;

        [PacketIndex(1)]
        public short VNum { get; set; }

        [PacketIndex(2)]
        public long VisualId { get; set; }

        [PacketIndex(3)]
        public short PositionX { get; set; }

        [PacketIndex(4)]
        public short PositionY { get; set; }

        [PacketIndex(5)]
        public byte Direction { get; set; }

        [PacketIndex(6)]
        public byte HpPercentage { get; set; } = 100;

        [PacketIndex(7)]
        public byte MpPercentage { get; set; } = 100;

        [PacketIndex(8)]
        public short Dialog { get; set; }

        [PacketIndex(9)]
        public byte Side { get; set; }

        [PacketIndex(10)]
        public short GroupEffect { get; set; }

        [PacketIndex(11)]
        public long Owner { get; set; } = -1;

        [PacketIndex(12)]
        public SpawnEffectType SpawnEffect { get; set; }

        [PacketIndex(13)]
        public bool IsSitting { get; set; }

        [PacketIndex(14)]
        public short Morph { get; set; } = -1;

        [PacketIndex(15)]
        public string Name { get; set; } = "-";

        [PacketIndex(16)]
        public byte MateType { get; set; }

        [PacketIndex(17)]
        public short PartnerSlot { get; set; } = -1;

        // Thirteen fields no monster of the raid fills: whether it is morphed, three skills and their ranks,
        // whether it is invisible, its title and four more.
        [PacketIndex(18)]
        public string Rest { get; set; } = "0 0 0 0 0 0 0 0 0 0 0 0 0";
    }
}
