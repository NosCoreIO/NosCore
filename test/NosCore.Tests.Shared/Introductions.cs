//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.ServerPackets.Visibility;

namespace NosCore.Tests.Shared
{
    // The `in` with which someone who starts seeing an entity is shown it.
    public static class Introductions
    {
        public static InPacket Drawn(this PlayerComponentBundle player) =>
            player.Look.Introduce(player.World.Now).OfType<InPacket>().Single();

        public static InPacket Drawn(this MateComponentBundle mate) => mate.Introduce([]).OfType<InPacket>().Single();
    }
}
