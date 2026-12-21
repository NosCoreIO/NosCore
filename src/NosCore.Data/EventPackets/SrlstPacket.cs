//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets;
using NosCore.Packets.Attributes;
using NosCore.Packets.Enumerations;

namespace NosCore.Data.EventPackets
{
    // The Sheep Farm raid's ranking. Only a Score line names a player.
    [PacketHeader("srlst", Scope.InGame)]
    public class SrlstPacket : PacketBase
    {
        [PacketIndex(0)]
        public SrlstPacketType Type { get; set; }

        [PacketIndex(1, IsOptional = true)]
        public long? CharacterId { get; set; }

        [PacketIndex(2, IsOptional = true)]
        public string? Name { get; set; }

        [PacketIndex(3, IsOptional = true)]
        public int? Score { get; set; }

        [PacketIndex(4, IsOptional = true)]
        public int? Sheep { get; set; }

        [PacketIndex(5, IsOptional = true)]
        public int? Kills { get; set; }
    }
}
