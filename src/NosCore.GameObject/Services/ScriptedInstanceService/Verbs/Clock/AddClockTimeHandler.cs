//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Clock;

// Traces raise the limit only when the time left goes past it: 14 s left of 180 became 74 s left of 180,
// 95 s left of 180 became 195 s left of 195.
[UsedImplicitly]
public sealed class AddClockTimeHandler : IScriptVerbHandler<AddClockTimeVerb>
{
    public void Handle(ScriptedInstanceRun run, AddClockTimeVerb verb)
    {
        if (run.ClockEndsAt is not { } endsAt)
        {
            return;
        }

        var ends = endsAt.Plus(Duration.FromTimeSpan(verb.Extra * run.ClockScale));
        run.ClockEndsAt = ends;
        var left = ends - (run.ClockPausedAt ?? run.Now);
        if (left > run.ClockLimit)
        {
            run.ClockLimit = left;
        }

        run.BroadcastClock();
        if (run.HeldForTalk)
        {
            run.FreezeClock();
        }
    }
}
