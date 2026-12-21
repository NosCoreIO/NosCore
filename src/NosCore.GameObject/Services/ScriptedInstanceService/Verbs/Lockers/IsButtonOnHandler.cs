//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Lockers;

[UsedImplicitly]
public sealed class IsButtonOnHandler : IScriptQueryHandler<IsButtonOnQuery, bool>
{
    public bool Handle(ScriptedInstanceRun run, IsButtonOnQuery query) =>
        run.Room(query.Room).Buttons.TryGetValue(query.Button, out var placed) && placed.IsOn;
}
