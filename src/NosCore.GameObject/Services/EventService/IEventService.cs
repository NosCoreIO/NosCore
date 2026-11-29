//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Event;
using NodaTime;

namespace NosCore.GameObject.Services.EventService
{
    public interface IEventService
    {
        Duration CountdownLength(EventType type);

        // False when that event is already running on this channel.
        bool TryStart(EventType type, bool withCountdown);

        // When the event's last run ended (the server start before its first), or null while one
        // is under way. Null for an event that does not report its end.
        Instant? FreeSince(EventType type);
    }
}
