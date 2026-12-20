//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Dialogs;

// The room's line in the mission panel, shown to whoever is in it until the room is cleared.
[UsedImplicitly]
public sealed class ObjectiveHandler : IScriptVerbHandler<ObjectiveVerb>
{
    public void Handle(ScriptedInstanceRun run, ObjectiveVerb verb)
    {
        if (verb.Objective is { } objective)
        {
            run.RoomObjectives[verb.Room] = objective;
            run.StartMission(verb.Room, session => run.ShowObjectiveAsync(session, objective));
            return;
        }

        run.RoomObjectives.Remove(verb.Room);
        run.StartMission(verb.Room, run.HideObjectiveAsync);
    }
}
