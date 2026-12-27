//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.ComponentModel.DataAnnotations;
using NosCore.Packets.Attributes;
using NosCore.Shared.Enumerations;

namespace NosCore.Data.CommandPackets
{
    [CommandPacketHeader("$Gift", AuthorityType.GameMaster)]
    public partial class GiftPacket : CommandPacket
    {
        [PacketIndex(0)]
        public short VNum { get; set; }

        [PacketIndex(1)]
        [Range(1, byte.MaxValue)]
        public byte Amount { get; set; }

        [PacketIndex(2)]
        public sbyte Rare { get; set; }

        [PacketIndex(3)]
        public byte Upgrade { get; set; }

        [PacketIndex(4, IsOptional = true)]
        public string? CharacterName { get; set; }
    }
}
