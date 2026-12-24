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
    // The raid brings its players down and up again itself. A fall to anything else costs nothing and the run goes on.
    [UsedImplicitly]
    [OnPlayerFellIn(MapInstanceType.BushiKingDefenceInstance)]
    public sealed class BushiKingDefenceFallHandler
    {
        [UsedImplicitly]
        public Task Handle(PlayerFellEvent evt) => Task.CompletedTask;
    }
}
