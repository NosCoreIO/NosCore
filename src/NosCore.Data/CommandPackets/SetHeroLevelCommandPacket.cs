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
    [CommandPacketHeader("$SetHeroLevel", AuthorityType.GameMaster)]
    [PacketHeaderAlias("$HeroLvl")]
    public partial class SetHeroLevelCommandPacket : CommandPacket, ICharacterCommandPacket
    {
        [PacketIndex(0)]
        [Range(1, byte.MaxValue)]
        public byte Level { get; set; }

        [PacketIndex(1, IsOptional = true)]
        public string? Name { get; set; }
    }
}
