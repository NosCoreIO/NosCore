//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.SheepFarmService;

namespace NosCore.GameObject.Messaging.Handlers.PlayerFell
{
    [UsedImplicitly]
    [OnPlayerFellIn(MapInstanceType.SheepFarmInstance)]
    public sealed class SheepFarmFallHandler(ISheepFarmService sheepFarmService)
    {
        [UsedImplicitly]
        public Task Handle(PlayerFellEvent evt) => sheepFarmService.PlayerDownAsync(evt.Player);
    }
}
