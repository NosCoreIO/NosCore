//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Interfaces;
using System.Collections.Generic;

namespace NosCore.GameObject.Networking.ClientSession
{
    // The packets a client sends on reaching the world server before its first real one: the
    // account name and password lines that make up the entry point.
    public sealed class EntryPointSequence
    {
        private readonly List<IPacket> _received = [];

        public int? Expected { get; private set; }

        public IReadOnlyList<IPacket> Received => _received;

        public bool IsComplete => _received.Count == Expected;

        public void Begin(int expected) => Expected = expected;

        public void Add(IPacket packet) => _received.Add(packet);

        public void End()
        {
            Expected = null;
            _received.Clear();
        }
    }
}
