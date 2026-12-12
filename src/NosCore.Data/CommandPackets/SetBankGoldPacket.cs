//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Attributes;
using NosCore.Shared.Enumerations;

namespace NosCore.Data.CommandPackets
{
    [CommandPacketHeader("$SetBankGold", AuthorityType.GameMaster)]
    public partial class SetBankGoldPacket : CommandPacket
    {
        [PacketIndex(0)]
        [HelpName("Amount")]
        public long BankGold { get; set; }
    }
}
