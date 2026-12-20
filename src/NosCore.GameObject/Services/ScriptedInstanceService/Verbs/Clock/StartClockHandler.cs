//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Clock;

// A run that waits for its start holds the clock until then.
[UsedImplicitly]
public sealed class StartClockHandler : IScriptVerbHandler<StartClockVerb>
{
    public void Handle(ScriptedInstanceRun run, StartClockVerb verb)
    {
        run.ClockLimit = Duration.FromTimeSpan(verb.Limit * run.ClockScale);
        if (run.AwaitsStart)
        {
            run.ClockPausedAt ??= run.Now;
        }

        run.ClockEndsAt = (run.ClockPausedAt ?? run.Now).Plus(run.ClockLimit);
        run.BroadcastClock();
    }
}
