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
    [CommandPacketHeader("$SpawnMonster", AuthorityType.GameMaster)]
    public class SpawnMonsterPacket : CommandPacket
    {
        [PacketIndex(0)]
        [Range(1, short.MaxValue)]
        public short VNum { get; set; }

        [PacketIndex(1)]
        [Range(1, 20)]
        public byte Count { get; set; }

        public override string Help()
        {
            return "$SpawnMonster VNum Count";
        }
    }
}