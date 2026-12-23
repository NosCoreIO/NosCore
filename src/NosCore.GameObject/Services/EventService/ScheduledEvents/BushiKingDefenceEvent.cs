//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Enumerations.Event;
using NosCore.GameObject.Services.BushiKingDefenceService;

namespace NosCore.GameObject.Services.EventService.ScheduledEvents
{
    public sealed class BushiKingDefenceEvent(IBushiKingDefenceService service) : IScheduledEvent
    {
        public EventType Type => EventType.BushiKingDefence;

        public Duration CountdownLength => Duration.FromTimeSpan(BushiKingDefenceService.BushiKingDefenceService.CountdownLength);

        public bool TryStart(bool withCountdown) => service.TryStart(withCountdown);
    }
}
