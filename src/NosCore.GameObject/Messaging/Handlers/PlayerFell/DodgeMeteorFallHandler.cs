//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.DodgeMeteorService;

namespace NosCore.GameObject.Messaging.Handlers.PlayerFell
{
    // Whatever takes a player's last HP in the raid, they are out of it.
    [UsedImplicitly]
    [OnPlayerFellIn(MapInstanceType.DodgeMeteorInstance)]
    public sealed class DodgeMeteorFallHandler(IDodgeMeteorService dodgeMeteorService)
    {
        [UsedImplicitly]
        public Task Handle(PlayerFellEvent evt) => dodgeMeteorService.PlayerDownAsync(evt.Player);
    }
}
