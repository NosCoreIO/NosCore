//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.MateService;

namespace NosCore.GameObject.Messaging.Handlers.Mate
{
    [UsedImplicitly]
    public sealed class TeamBlessingHandler(ITeamBlessingService teamBlessingService)
    {
        [UsedImplicitly]
        public Task Handle(MapInstanceEnteredEvent evt) =>
            evt.PlayerHasLeft ? Task.CompletedTask : teamBlessingService.RefreshAsync(evt.ClientSession.Character);
    }
}
