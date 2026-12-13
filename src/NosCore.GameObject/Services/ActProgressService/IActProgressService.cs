//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.ServerPackets.Player;
using System.Collections.Generic;

namespace NosCore.GameObject.Services.ActProgressService
{
    public interface IActProgressService
    {
        RsfiPacket GenerateRsfi(IReadOnlySet<short>? completedTimeSpaces);
    }
}
