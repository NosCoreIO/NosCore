//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Attributes;
using NosCore.Shared.Enumerations;
using System.ComponentModel.DataAnnotations;

namespace NosCore.Data.CommandPackets
{
    [CommandPacketHeader("$Ban", AuthorityType.Moderator)]
    public partial class BanPacket : CommandPacket, ICharacterCommandPacket
    {
        [PacketIndex(0)]
        public string? Name { get; set; }

        [PacketIndex(1)]
        [HelpName("Days(0 = for good)")]
        [Range(0, 36500)]
        public int Days { get; set; }

        [PacketIndex(2, IsOptional = true)]
        [StringLength(255)]
        public string? Reason { get; set; }
    }
}
