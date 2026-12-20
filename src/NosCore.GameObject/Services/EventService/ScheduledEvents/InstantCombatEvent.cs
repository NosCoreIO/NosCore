//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Enumerations.Event;
using NosCore.GameObject.Services.InstantCombatService;

namespace NosCore.GameObject.Services.EventService.ScheduledEvents
{
    public sealed class InstantCombatEvent(IInstantCombatService service) : IScheduledEvent
    {
        public EventType Type => EventType.InstantCombat;

        public Duration CountdownLength => Duration.FromTimeSpan(InstantCombatService.InstantCombatService.CountdownLength);

        public bool TryStart(bool withCountdown) => service.TryStart(withCountdown);
    }
}
