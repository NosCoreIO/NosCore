//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Messaging.Events
{
    // Raised by BuffService for each line of a card or skill as it lands on Target, before the card
    // itself is stored, and routed by the line's effect (OnBCardEffect).
    public sealed record BCardLandedEvent(IAliveEntity Target, BCardDto BCard) : IKeyedGameEvent
    {
        public IAliveEntity? Subject => Target;

        public IEnumerable<GameEventKey> RouteKeys => [new(typeof(OnBCardEffectAttribute), (long)BCard.Effect())];
    }
}
