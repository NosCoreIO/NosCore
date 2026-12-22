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
    // Shuts the attack button of the Bushi King Defence raid.
    [PacketHeader("toria_c", Scope.InGame)]
    public class ToriaClosePacket : PacketBase
    {
    }
}
