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
    // The yes to the Dodge Meteor raid's question. It is a guri line whose type the packet library has
    // no name for, so it is read here as a packet of its own.
    [PacketHeader("guri", Scope.InGame)]
    public class DodgeMeteorJoinPacket : PacketBase
    {
        [PacketIndex(0)]
        public short Type { get; set; } = 516;
    }
}
