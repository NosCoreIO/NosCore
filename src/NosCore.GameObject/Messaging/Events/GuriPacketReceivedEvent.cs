//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ClientPackets.UI;

namespace NosCore.GameObject.Messaging.Events
{
    // Raised by GuriPacketHandler when a guri packet arrives, and routed by its type (OnGuri).
    public sealed record GuriPacketReceivedEvent(ClientSession ClientSession, GuriPacket Packet) : IKeyedGameEvent, IPlayerRequestEvent
    {
        public IAliveEntity? Subject => ClientSession.HasPlayerEntity ? ClientSession.Character : null;

        // A two-factor code is given before there is a character.
        public bool PlayerHasLeft => !ClientSession.HasPlayerEntity && !ClientSession.AwaitsCode;

        public IEnumerable<GameEventKey> RouteKeys => [new(typeof(OnGuriAttribute), (long)Packet.Type)];
    }
}
