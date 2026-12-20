//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Rooms;

[UsedImplicitly]
public sealed class PlayersInHandler : IScriptQueryHandler<PlayersInQuery, int>
{
    public int Handle(ScriptedInstanceRun run, PlayersInQuery query) => run.PlayersOf(run.Room(query.Room)).Count();
}
