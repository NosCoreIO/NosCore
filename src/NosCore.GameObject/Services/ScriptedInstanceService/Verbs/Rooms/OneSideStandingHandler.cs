//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using NosCore.Shared.Enumerations;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Rooms;

// The players still in the fight are all on one side, a group counting as one side.
[UsedImplicitly]
public sealed class OneSideStandingHandler : IScriptQueryHandler<OneSideStandingQuery, bool>
{
    public bool Handle(ScriptedInstanceRun run, OneSideStandingQuery query)
    {
        var standing = run.PlayersOf(run.Room(query.Room)).Where(p => !run.IsDown(p.CharacterId)).ToList();
        return standing.All(p => standing.All(o => o.CharacterId == p.CharacterId
            || p.Group.ContainsKey(new Tuple<VisualType, long>(VisualType.Player, o.VisualId))));
    }
}
