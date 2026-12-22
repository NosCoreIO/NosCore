//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets;
using NosCore.Packets.Attributes;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;

namespace NosCore.Data.EventPackets
{
    // The question that opens the Dodge Meteor raid's sign-up. It is a qnamli line whose type the packet
    // library has no name for.
    [PacketHeader("qnamli", Scope.InGame)]
    public class DodgeMeteorQuestionPacket : PacketBase
    {
        [PacketIndex(0)]
        public byte Type { get; set; } = 6;

        [PacketIndex(1)]
        public IPacket? YesPacket { get; set; } = new DodgeMeteorJoinPacket();

        [PacketIndex(2)]
        public Game18NConstString Question { get; set; } = Game18NConstString.WantToJoinTheDodgeMeteorRaid;

        [PacketIndex(3)]
        public byte ArgumentType { get; set; }

        [PacketIndex(4)]
        public Game18NArguments Game18NArguments { get; set; } = new(2);
    }
}
