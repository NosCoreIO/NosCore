//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Messaging;
using NodaTime;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.GroupService;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MapChangeService.Arrival;

// The party panel, the player's own effects, and reminders of items about to run out.
public sealed class PanelArrivalStep(IClock clock, IGameEventDispatcher gameEvents) : IMapArrivalStep
{
    public int Order => 200;

    public async Task SendAsync(MapArrival arrival)
    {
        var (session, character) = (arrival.Session, arrival.Character);
        // On entering the game the panel is rebuilt after its p_clear by the world entry steps.
        if (arrival.WasOnMap)
        {
            await session.SendPacketAsync(character.GeneratePinit());
        }

        await session.SendPacketsAsync(character.GenerateLastingEffects(arrival.ArrivedAt));
        await session.SendPacketsAsync(character.GenerateShadows(arrival.ArrivedAt));
        if (arrival.Group is { IsEmpty: false } group)
        {
            await session.SendPacketsAsync(group.GeneratePst());
        }

        foreach (var mate in arrival.TeamMates)
        {
            await mate.RefreshMovementAsync(gameEvents);
        }

        await session.SendPacketsAsync(arrival.TeamMates.Select(s => s.GeneratePst()));
        await session.SendPacketsAsync(character.GenerateTimedItemReminders(clock.GetCurrentInstant()));
    }
}
