//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Items;
using NosCore.Database;
using NosCore.Database.Entities;
using NosCore.Packets.Enumerations;

namespace NosCore.EndToEnd.Tests.Infrastructure
{
    // Real time-space scripts played on open stand-in maps: every room map, monster, NPC and item a script
    // names is seeded, with monsters that fall to one hit, stand still and never strike back.
    public static class PlayedTimeSpaces
    {
        public const short Hall = 2190;
        public const short StoneY = 20;

        public static readonly string[] Scripts = Directory
            .GetFiles(Path.Combine(ServerStack.RepositoryRoot(), "instances"), "timespace-*.csx")
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()
            .Where(script => script != "timespace-sample")
            .Order(StringComparer.Ordinal)
            .ToArray();

        public static short StoneX(string script) => (short)(10 + 6 * System.Array.IndexOf(Scripts, script));

        public static string Source(string script) =>
            File.ReadAllText(Path.Combine(ServerStack.RepositoryRoot(), "instances", script + ".csx"));

        public static IEnumerable<(short VNum, short Amount)> Requirements(string script) =>
            Regex.Matches(Source(script), @"Requires\((\d+),\s*(\d+)\)")
                .Select(m => (short.Parse(m.Groups[1].Value), short.Parse(m.Groups[2].Value)));

        public static IEnumerable<short> RequiredClears(string script) =>
            Numbers(Source(script), @"RequiresCleared\((\d+)\)");

        // Rooms as small as the script's spots allow, so monsters spawned anywhere stay within a short walk.
        private static short RoomSize(string script) => (short)Math.Max(20, 2 + Regex
            .Matches(Source(script), @"(?:At|new|Spot|Start)\(\s*(\d+),\s*(\d+)\)")
            .SelectMany(m => new[] { int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value) })
            .DefaultIfEmpty(0).Max());

        private static IEnumerable<short> Numbers(string source, string pattern) =>
            Regex.Matches(source, pattern).Select(m => short.Parse(m.Groups[1].Value));

        public static async Task SeedAsync(NosCoreContext context)
        {
            await context.SaveChangesAsync();
            context.Add(WorldData.OpenMap(Hall, (short)(20 + 6 * Scripts.Length), 40));
            var maps = (await context.Set<Map>().Select(m => m.MapId).ToListAsync()).ToHashSet();
            var monsters = (await context.Set<NpcMonster>().Select(m => m.NpcMonsterVNum).ToListAsync()).ToHashSet();
            var items = (await context.Set<Item>().Select(i => i.VNum).ToListAsync()).ToHashSet();
            var rooms = Scripts
                .SelectMany(script => Numbers(Source(script), @"Room\((\d+),").Select(map => (Map: map, Size: RoomSize(script))))
                .Where(room => !maps.Contains(room.Map))
                .GroupBy(room => room.Map, room => room.Size);
            foreach (var room in rooms)
            {
                context.Add(WorldData.OpenMap(room.Key, room.Max(), room.Max()));
            }

            foreach (var script in Scripts)
            {
                var source = Source(script);
                foreach (var vnum in Numbers(source, @"(?:Monster|Npc)\((\d+)\)")
                    .Concat(Numbers(source, @"Reinforce\(\w+,\s*(\d+),")).Where(monsters.Add))
                {
                    context.Add(new NpcMonster
                    {
                        NpcMonsterVNum = vnum, Name = "played" + vnum, Level = 1, MaxHp = 1, Speed = 0, NoticeRange = 0
                    });
                }

                foreach (var vnum in Numbers(source, @"(?:Requires|Reward|Draw|Special)\((\d+),")
                    .Concat(Numbers(source, @"Item\((\d+)\)")).Where(items.Add))
                {
                    context.Add(new Item
                    {
                        VNum = vnum, Name = "played" + vnum, Type = NoscorePocketType.Etc, ItemType = ItemType.Main
                    });
                }
            }

            await context.SaveChangesAsync();
            foreach (var script in Scripts)
            {
                var levels = Regex.Match(Source(script), @"Levels\((\d+),\s*(\d+)\)");
                context.Add(new ScriptedInstance
                {
                    MapId = Hall, PositionX = StoneX(script), PositionY = StoneY, Type = ScriptedInstanceType.TimeSpace,
                    Script = script, LevelMinimum = byte.Parse(levels.Groups[1].Value),
                    LevelMaximum = byte.Parse(levels.Groups[2].Value)
                });
            }

            await context.SaveChangesAsync();
        }
    }
}
