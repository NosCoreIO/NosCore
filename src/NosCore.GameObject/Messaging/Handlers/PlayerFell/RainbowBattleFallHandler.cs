//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.RainbowBattleService;

namespace NosCore.GameObject.Messaging.Handlers.PlayerFell
{
    // A fall in a Rainbow Battle freezes the player until a teammate frees them or the ice melts.
    [UsedImplicitly]
    [OnPlayerFellIn(MapInstanceType.RainbowBattleInstance)]
    public sealed class RainbowBattleFallHandler(IRainbowBattleFieldService rainbowBattleField)
    {
        [UsedImplicitly]
        public Task Handle(PlayerFellEvent evt) => rainbowBattleField.PlayerDownAsync(evt.Player, evt.Killer);
    }
}
