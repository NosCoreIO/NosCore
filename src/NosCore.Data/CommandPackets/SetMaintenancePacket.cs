//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Attributes;
using NosCore.Shared.Enumerations;

namespace NosCore.Data.CommandPackets
{
    [CommandPacketHeader("$SetMaintenance", AuthorityType.GameMaster)]
    public partial class SetMaintenancePacket : CommandPacket
    {
        [PacketIndex(0)]
        public bool IsGlobal { get; set; }

        [PacketIndex(1)]
        public bool MaintenanceMode { get; set; }

        [PacketIndex(2)]
        public int? DelayInSeconds { get; set; }
    }
}
