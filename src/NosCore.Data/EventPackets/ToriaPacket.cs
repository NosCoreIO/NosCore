//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets;
using NosCore.Packets.Attributes;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.Data.EventPackets
{
    // The attack button of the Bushi King Defence raid, pressed with a target selected.
    [PacketHeader("toria", Scope.InGame)]
    public class ToriaPacket : PacketBase
    {
        [PacketIndex(0)]
        public VisualType TargetVisualType { get; set; }

        [PacketIndex(1)]
        public long TargetId { get; set; }
    }
}
