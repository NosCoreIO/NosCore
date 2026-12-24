//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MateService;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    [UsedImplicitly]
    public sealed class MateLoyaltyHandler(ISessionRegistry sessionRegistry, IMateLoyaltyService mateLoyaltyService)
    {
        [UsedImplicitly]
        public Task Handle(EntityDiedEvent evt) =>
            evt.Victim is MateComponentBundle mate && mate.Owner(sessionRegistry) is { } owner
                ? mateLoyaltyService.KnockedOutAsync(owner, mate.Mate)
                : Task.CompletedTask;
    }
}
