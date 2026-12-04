using NosCore.Packets.Attributes;
using NosCore.Shared.Enumerations;

namespace NosCore.Data.CommandPackets
{
    [CommandPacketHeader("$KillMonsters", AuthorityType.GameMaster)]
    public class KillMonstersPacket : CommandPacket
    {
        [PacketIndex(0)]
        public byte? Radius { get; set; }

        public override string Help()
        {
            return "$KillMonsters [Radius]";
        }
    }
}