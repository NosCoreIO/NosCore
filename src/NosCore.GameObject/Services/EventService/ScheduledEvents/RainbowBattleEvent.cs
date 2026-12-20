//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Enumerations.Event;
using NosCore.GameObject.Services.RainbowBattleService;

namespace NosCore.GameObject.Services.EventService.ScheduledEvents
{
    public sealed class RainbowBattleEvent(IRainbowBattleService service) : IScheduledEvent
    {
        public EventType Type => EventType.RainbowBattle;

        public Duration CountdownLength => Duration.FromTimeSpan(RainbowBattleService.RainbowBattleService.CountdownLength);

        public bool TryStart(bool withCountdown) => service.TryStart(withCountdown);
    }
}
