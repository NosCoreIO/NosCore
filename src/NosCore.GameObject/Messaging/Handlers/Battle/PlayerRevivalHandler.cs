//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Messaging.Events;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    // Clears a fallen player's health, then hands the death to the rules of the map they fell on
    // (PlayerFellEvent, one handler per kind of map).
    [UsedImplicitly]
    public sealed class PlayerRevivalHandler(IGameEventDispatcher gameEventDispatcher)
    {
        [UsedImplicitly]
        public async Task Handle(EntityDiedEvent evt)
        {
            if (evt.Victim.VisualType != VisualType.Player) return;
            if (evt.Victim is not PlayerComponentBundle player) return;

            player.Fall();
            player.Hp = 0;
            // The killing blow leaves a seated player sitting; whoever comes back gets up standing.
            await (player.IsSitting ? player.StandUpAsync() : player.ClearMealAsync());

            // Whoever only visits a run falls as on the open world, which costs its players nothing.
            await gameEventDispatcher.RaiseAsync(new PlayerFellEvent(player, evt.Killer,
                player.VisitedRun == null && player.MapInstance is { } map ? map.MapInstanceType : MapInstanceType.BaseMapInstance));
        }
    }
}
