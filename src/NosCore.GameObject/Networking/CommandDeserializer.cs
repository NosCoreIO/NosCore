//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.CommandPackets;
using NosCore.Packets.Interfaces;

namespace NosCore.GameObject.Networking
{
    // Tells a command how many arguments its line held, so that one missing some is refused.
    public sealed class CommandDeserializer(IDeserializer inner) : IDeserializer
    {
        public IPacket Deserialize(string packet)
        {
            var read = inner.Deserialize(packet);
            if (read is CommandPacket command)
            {
                var beforeArguments = command.KeepAliveId == null ? 1 : 2;
                command.TypedArguments = packet.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length - beforeArguments;
            }

            return read;
        }
    }
}
