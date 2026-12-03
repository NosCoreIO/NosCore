//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Character;
using NosCore.Packets.Attributes;
using NosCore.Shared.Enumerations;

namespace NosCore.Data.CommandPackets
{
    [CommandPacketHeader("$Mate", AuthorityType.GameMaster)]
    public class MateCommandPacket : CommandPacket
    {
        [PacketIndex(0)]
        public short VNum { get; set; }

        [PacketIndex(1)]
        public MateType MateType { get; set; }

        [PacketIndex(2, IsOptional = true)]
        public byte? Level { get; set; }

        public override string Help()
        {
            return "$Mate VNum Pet|Partner [Level]";
        }
    }
}
