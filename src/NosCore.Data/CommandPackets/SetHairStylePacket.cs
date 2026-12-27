//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.ComponentModel.DataAnnotations;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Attributes;
using NosCore.Shared.Enumerations;

namespace NosCore.Data.CommandPackets
{
    [CommandPacketHeader("$SetHairStyle", AuthorityType.GameMaster)]
    public partial class SetHairStylePacket : CommandPacket
    {
        [PacketIndex(0)]
        [Range((int)HairStyleType.HairStyleA, (int)HairStyleType.HairStyleB)]
        public byte Style { get; set; }
    }
}
