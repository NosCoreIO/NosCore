//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Attributes;
using NosCore.Shared.Enumerations;

namespace NosCore.Data.CommandPackets
{
    [CommandPacketHeader("$Unmute", AuthorityType.Moderator)]
    public partial class UnmutePacket : CommandPacket, ICharacterCommandPacket
    {
        [PacketIndex(0)]
        public string? Name { get; set; }
    }
}
