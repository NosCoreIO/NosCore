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
using NosCore.GameObject.Services.LandOfDeathService;

namespace NosCore.GameObject.Messaging.Handlers.PlayerFell
{
    // A fall in the Land of Death offers to spend a Saver on the spot, or goes back to the entrance.
    [UsedImplicitly]
    [OnPlayerFellIn(MapInstanceType.LodInstance)]
    public sealed class LandOfDeathFallHandler(ILandOfDeathService landOfDeathService,
        IPlayerRevivalService playerRevivalService)
    {
        [UsedImplicitly]
        public async Task Handle(PlayerFellEvent evt)
        {
            await evt.Player.SendPacketAsync(evt.Player.GenerateStat());
            playerRevivalService.AskHowToRevive(evt.Player, landOfDeathService.RevivalQuestion());
        }
    }
}
