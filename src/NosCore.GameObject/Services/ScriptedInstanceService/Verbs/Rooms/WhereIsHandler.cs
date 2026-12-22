//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using JetBrains.Annotations;
using NosCore.Instances.Abstractions;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Rooms;

[UsedImplicitly]
public sealed class WhereIsHandler : IScriptQueryHandler<WhereIsQuery, Spot?>
{
    public Spot? Handle(ScriptedInstanceRun run, WhereIsQuery query) =>
        run.Room(query.Room).EnumerateMonsters().Where(m => m.VNum == query.VNum && m.IsAlive)
            .Select(m => (Spot?)new Spot(m.PositionX, m.PositionY))
            .FirstOrDefault();
}
