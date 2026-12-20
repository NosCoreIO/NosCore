//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Messaging.Handlers.PlayerFell
{
    // A fall in an Instant Combat is out of it: back where they came from with 1 HP.
    [UsedImplicitly]
    [OnPlayerFellIn(MapInstanceType.InstantCombatInstance)]
    public sealed class InstantCombatFallHandler(IPlayerRevivalService playerRevivalService)
    {
        [UsedImplicitly]
        public async Task Handle(PlayerFellEvent evt)
        {
            await evt.Player.SendPacketAsync(evt.Player.GenerateStat());
            playerRevivalService.ReturnFromInstantCombatSoon(evt.Player);
        }
    }
}
