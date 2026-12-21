//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Messaging.Events
{
    // Raised once a fallen player's health is cleared, and routed by the kind of map they fell on
    // (OnPlayerFellIn): each kind decides what a death there costs and how the player comes back.
    public sealed record PlayerFellEvent(PlayerComponentBundle Player, IAliveEntity? Killer, MapInstanceType FellIn)
        : IKeyedGameEvent
    {
        public IAliveEntity? Subject => Player;

        public IEnumerable<GameEventKey> RouteKeys => [new(typeof(OnPlayerFellInAttribute), (long)FellIn)];
    }
}
