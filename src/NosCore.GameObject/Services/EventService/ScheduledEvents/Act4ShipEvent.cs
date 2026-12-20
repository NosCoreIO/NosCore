//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Enumerations.Event;
using NosCore.GameObject.Services.Act4ShipService;

namespace NosCore.GameObject.Services.EventService.ScheduledEvents
{
    public sealed class Act4ShipEvent(IAct4ShipService service) : IScheduledEvent
    {
        public EventType Type => EventType.Act4Ship;

        public Duration CountdownLength => Duration.FromTimeSpan(Act4ShipService.Act4ShipService.CountdownLength);

        public bool TryStart(bool withCountdown) => service.TryStart();
    }
}
