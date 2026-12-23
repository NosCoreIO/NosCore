//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace NosCore.Parser.Parsers
{
    public sealed record MapSpawn(short MapId, short VNum, bool IsNpc, IReadOnlyList<(short X, short Y)> Cells);

    // Where the NPCs and monsters stand that no packet trace shows: all of Acts 8 to 10, and the people added to
    // older maps since.
    public static class MapSpawns
    {
        // Above the ids a trace gives what stands on a map.
        private const int FirstId = 100001;

        private static readonly Lazy<IReadOnlyList<MapSpawn>> Spawns = new(Load);

        public static IReadOnlyList<MapSpawn> All => Spawns.Value;

        // Every spot of a kind the trace never shows on that map. The id stays the same whatever the trace holds.
        public static IEnumerable<(int Id, short MapId, short VNum, short X, short Y)> Missing(bool npcs, IReadOnlySet<(short MapId, short VNum)> shown) =>
            All.Where(spawn => spawn.IsNpc == npcs)
                .SelectMany(spawn => spawn.Cells.Select(cell => (spawn.MapId, spawn.VNum, cell.X, cell.Y)))
                .Select((spot, index) => (FirstId + index, spot.MapId, spot.VNum, spot.X, spot.Y))
                .Where(spot => !shown.Contains((spot.MapId, spot.VNum)));

        private static List<MapSpawn> Load()
        {
            using var stream = typeof(MapSpawns).Assembly.GetManifestResourceStream(typeof(MapSpawns), "MapSpawns.csv")
                ?? throw new InvalidOperationException("MapSpawns.csv is not embedded.");
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Skip(1)
                .Select(line => line.Split(';'))
                .Select(columns => new MapSpawn(Number(columns[0]), Number(columns[1]), columns[2] == "npc",
                    columns[3].Split(' ').Select(cell => cell.Split(',')).Select(cell => (Number(cell[0]), Number(cell[1]))).ToList()))
                .ToList();
        }

        private static short Number(string text) => short.Parse(text, CultureInfo.InvariantCulture);
    }
}
