//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Instances.Abstractions;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Rooms;

// Around a spot: a walkable cell within the radius, or the spot itself when there is none.
[UsedImplicitly]
public sealed class RandomCellHandler : IScriptQueryHandler<RandomCellQuery, Spot>
{
    private const short DoorMargin = 3;

    public Spot Handle(ScriptedInstanceRun run, RandomCellQuery query)
    {
        var map = run.Room(query.Room).Map;
        if (query.Around is { } around)
        {
            var side = (short)(2 * query.Radius + 1);
            return map.RandomWalkableCell(run.Random, (short)(around.X - query.Radius), (short)(around.Y - query.Radius), side, side) is { } cell
                ? new Spot(cell.X, cell.Y)
                : around;
        }

        var cells = WalkableCells(map, DoorMargin);
        if (cells.Count == 0)
        {
            cells = WalkableCells(map, 0);
        }

        var (x, y) = cells.Count == 0 ? ((short)0, (short)0) : cells[run.Random.Next(0, cells.Count)];
        return new Spot(x, y);
    }

    private static List<(short X, short Y)> WalkableCells(Map.Map map, short margin)
    {
        var cells = new List<(short X, short Y)>();
        for (var y = margin; y < map.Height - margin; y++)
        {
            for (var x = margin; x < map.Width - margin; x++)
            {
                if (map.IsWalkable(x, y))
                {
                    cells.Add((x, y));
                }
            }
        }

        return cells;
    }
}
