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
    [CommandPacketHeader("$SetReputation", AuthorityType.GameMaster)]
    [PacketHeaderAlias("$Reputation")]
    public partial class SetReputationPacket : CommandPacket, ICharacterCommandPacket
    {
        [PacketIndex(0)]
        [Range(0, long.MaxValue)]
        public long Reputation { get; set; }

        [PacketIndex(1, IsOptional = true)]
        public string? Name { get; set; }
    }
}
