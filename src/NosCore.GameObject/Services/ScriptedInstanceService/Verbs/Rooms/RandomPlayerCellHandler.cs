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
public sealed class RandomPlayerCellHandler : IScriptQueryHandler<RandomPlayerCellQuery, Spot?>
{
    public Spot? Handle(ScriptedInstanceRun run, RandomPlayerCellQuery query)
    {
        var standing = run.PlayersOf(run.Room(query.Room)).Where(p => p.IsAlive).ToList();
        if (standing.Count == 0)
        {
            return null;
        }

        var player = standing[run.Random.Next(0, standing.Count)];
        return new Spot(player.PositionX, player.PositionY);
    }
}
