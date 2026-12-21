//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Enumerations.Event;
using NosCore.GameObject.Services.IceBreakerService;

namespace NosCore.GameObject.Services.EventService.ScheduledEvents
{
    public sealed class IceBreakerEvent(IIceBreakerService service) : IScheduledEvent
    {
        public EventType Type => EventType.IceBreaker;

        public Duration CountdownLength => Duration.FromTimeSpan(IceBreakerService.IceBreakerService.CountdownLength);

        public bool TryStart(bool withCountdown) => service.TryStart(withCountdown);

        public Instant? FreeSince => service.FreeSince is { } ended ? Instant.FromDateTimeOffset(ended) : null;
    }
}
