//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.HiddenTimeSpaceService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Guri;

[UsedImplicitly]
[OnGuri(GuriPacketType.SearchHiddenTimeSpace)]
public sealed class HiddenTimeSpaceSearchHandler(IHiddenTimeSpaceService hiddenTimeSpaceService, IClock clock)
{
    [UsedImplicitly]
    public Task Handle(GuriPacketReceivedEvent evt)
    {
        var session = evt.ClientSession;
        return session.Character.TryCompleteDelay(DelayPacketType.Exploration, GuriPacketType.SearchHiddenTimeSpace, clock.GetCurrentInstant())
            ? hiddenTimeSpaceService.SearchAsync(session)
            : Task.CompletedTask;
    }
}
