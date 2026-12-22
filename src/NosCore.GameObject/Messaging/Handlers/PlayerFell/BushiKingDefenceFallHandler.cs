//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Messaging.Events;

namespace NosCore.GameObject.Messaging.Handlers.PlayerFell
{
    // Nothing in the raid brings a player down: the soldiers only go for the kings and the raid's
    // skill leaves its target 1 HP. A fall there costs nothing and the run goes on.
    [UsedImplicitly]
    [OnPlayerFellIn(MapInstanceType.BushiKingDefenceInstance)]
    public sealed class BushiKingDefenceFallHandler
    {
        [UsedImplicitly]
        public Task Handle(PlayerFellEvent evt) => Task.CompletedTask;
    }
}
