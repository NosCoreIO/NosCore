//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Enumerations.Event;

namespace NosCore.GameObject.Services.EventService
{
    // One event the schedule can start. Each EventType has exactly one.
    public interface IScheduledEvent
    {
        EventType Type { get; }

        Duration CountdownLength { get; }

        bool TryStart(bool withCountdown);

        // When the last run ended, for an event that must not start again too soon.
        Instant? FreeSince => null;
    }
}
