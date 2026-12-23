//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Enumerations.Event;
using NosCore.GameObject.Services.SheepFarmService;

namespace NosCore.GameObject.Services.EventService.ScheduledEvents
{
    public sealed class SheepFarmEvent(ISheepFarmService service) : IScheduledEvent
    {
        public EventType Type => EventType.SheepFarm;

        public Duration CountdownLength => Duration.FromTimeSpan(SheepFarmService.SheepFarmService.CountdownLength);

        public bool TryStart(bool withCountdown) => service.TryStart(withCountdown);
    }
}
