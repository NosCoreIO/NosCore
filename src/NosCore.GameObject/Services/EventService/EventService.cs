//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using NodaTime;
using NosCore.Data.Enumerations.Event;

namespace NosCore.GameObject.Services.EventService
{
    public class EventService(IEnumerable<IScheduledEvent> scheduledEvents) : IEventService
    {
        private readonly FrozenDictionary<EventType, IScheduledEvent> _events =
            scheduledEvents.ToFrozenDictionary(scheduled => scheduled.Type);

        public Duration CountdownLength(EventType type) => Get(type).CountdownLength;

        public bool TryStart(EventType type, bool withCountdown) => Get(type).TryStart(withCountdown);

        public Instant? FreeSince(EventType type) => Get(type).FreeSince;

        private IScheduledEvent Get(EventType type) =>
            _events.TryGetValue(type, out var scheduled)
                ? scheduled
                : throw new ArgumentOutOfRangeException(nameof(type), type, null);
    }
}
