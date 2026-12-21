//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Enumerations.Event;
using NosCore.GameObject.Services.TalentArenaService;

namespace NosCore.GameObject.Services.EventService.ScheduledEvents
{
    public sealed class MasterArenaEvent(ITalentArenaService service) : IScheduledEvent
    {
        public EventType Type => EventType.MasterArena;

        public Duration CountdownLength => Duration.Zero;

        public bool TryStart(bool withCountdown) => service.TryStartMasters();
    }
}
