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
    // The skill button of the Bushi King Defence raid. With a target selected the client sends the target's
    // kind and id; with none it sends one number, 1520, and no id.
    [PacketHeader("toris", Scope.InGame)]
    public class TorisPacket : PacketBase
    {
        [PacketIndex(0)]
        public int TargetVisualType { get; set; }

        [PacketIndex(1, IsOptional = true)]
        public long? TargetId { get; set; }
    }
}
