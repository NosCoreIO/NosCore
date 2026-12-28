//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Interfaces;
using System.Collections.Generic;

namespace NosCore.Parser
{
    public sealed record ImportInput(string Folder, IReadOnlyList<IPacket> Packets)
    {
        public bool IsIncomplete { get; private set; }

        public void MarkIncomplete() => IsIncomplete = true;
    }
}
