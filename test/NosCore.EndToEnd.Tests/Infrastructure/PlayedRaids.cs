//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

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

namespace NosCore.EndToEnd.Tests.Infrastructure
{
    // Real raid scripts played on open stand-in maps: every room map, monster and item a script names is seeded,
    // with monsters that fall to one hit, stand still and never strike back. A raid whose gate the world already
    // has is opened there, the others from a gate of their own in one hall.
    public static class PlayedRaids
    {
        public const short Hall = 2191;
        public const short GateY = 20;
        private const short RoomSize = 300;

        public static readonly string[] Scripts =
        [
            "raid-mother-cuby", "raid-ginseng", "raid-castra", "raid-chicken-king", "raid-glacerus", "raid-grenigas",
            "raid-witch-laurena", "raid-zenas", "raid-erenia", "raid-draco"
        ];

        public static string Source(string script) =>
            File.ReadAllText(Path.Combine(ServerStack.RepositoryRoot(), "instances", script + ".csx"));

        public static short Seal(string script) => short.Parse(Regex.Match(Source(script), @"(?:Requiring|Requires)\((\d+),").Groups[1].Value);

        public static int TeamSize(string script) => int.Parse(Regex.Match(Source(script), @"(?:ForTeams|Teams)\((\d+),").Groups[1].Value);

        public static (byte Minimum, byte Maximum) Levels(string script)
        {
            var levels = Regex.Match(Source(script), @"(?:For)?Levels\((\d+),\s*(\d+)\)");
            return (byte.Parse(levels.Groups[1].Value), byte.Parse(levels.Groups[2].Value));
        }

        public static short Boss(string script) => Named(script, @"WithBoss\((\w+)\)") ?? Named(script, @"base\(\d+,\s*""[\w-]+"",\s*(\w+)\)") ?? 0;

        public static short? WornAmulet(string script) => Named(script, @"(?:RequiringWornAmulet|RequiresWornAmulet)\((\w+),");

        private static short? Named(string script, string pattern)
        {
            var source = Source(script);
            var name = Regex.Match(source, pattern).Groups[1].Value;
            return name.Length == 0 ? null
                : short.TryParse(name, out var vnum) ? vnum
                : short.Parse(Regex.Match(source, $@"const short {name} = (\d+);").Groups[1].Value);
        }

        // Monsters are named by number or by a constant, directly or through a helper that takes the number first.
        private static IEnumerable<short> Monsters(string source)
        {
            var constants = Regex.Matches(source, @"const short (\w+) = (\d+);")
                .ToDictionary(m => m.Groups[1].Value, m => short.Parse(m.Groups[2].Value));
            return Regex.Matches(source, @"(?:MonsterSpawn|NpcSpawn|Pack|WithBoss|Monster)\(\s*(\w+)|Hatching\([^,]+,\s*(\w+)\)|Hatches\(.+?,\s*(\w+)\)")
                .Select(m => m.Groups.Values.Skip(1).First(g => g.Success).Value)
                .Select(name => constants.TryGetValue(name, out var vnum) ? vnum : short.TryParse(name, out vnum) ? vnum : (short)0)
                .Where(vnum => vnum > 0);
        }

        private static IEnumerable<short> Items(string source) =>
            Regex.Matches(source, @"(?:Requiring|Requires|WithReward|Reward|Special|WithHelperReward|ItemPile)\((\d+),|new\((\d+), \d+, \d+\)")
                .Select(m => short.Parse(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value));

        private static IEnumerable<short> Rooms(string source) =>
            Regex.Matches(source, @"(?:WithRoom|Room)\((\d+),").Select(m => short.Parse(m.Groups[1].Value));

        public static async Task SeedAsync(NosCoreContext context)
        {
            await context.SaveChangesAsync();
            context.Add(WorldData.OpenMap(Hall, (short)(10 + 6 * Scripts.Length), 40));
            var maps = (await context.Set<Map>().Select(m => m.MapId).ToListAsync()).ToHashSet();
            var monsters = (await context.Set<NpcMonster>().Select(m => m.NpcMonsterVNum).ToListAsync()).ToHashSet();
            var items = (await context.Set<Item>().Select(i => i.VNum).ToListAsync()).ToHashSet();
            var gates = (await context.Set<ScriptedInstance>().Where(s => s.Type == ScriptedInstanceType.Raid)
                .Select(s => s.Script).ToListAsync()).ToHashSet();
            var newGates = new List<ScriptedInstance>();
            for (var i = 0; i < Scripts.Length; i++)
            {
                var source = Source(Scripts[i]);
                foreach (var map in Rooms(source).Where(maps.Add))
                {
                    context.Add(WorldData.OpenMap(map, RoomSize, RoomSize));
                }

                foreach (var vnum in Monsters(source).Where(monsters.Add))
                {
                    context.Add(new NpcMonster
                    {
                        NpcMonsterVNum = vnum, Name = "raided" + vnum, Level = 1, MaxHp = 1, Speed = 0, NoticeRange = 0
                    });
                }

                foreach (var vnum in Items(source).Where(items.Add))
                {
                    context.Add(vnum == Seal(Scripts[i])
                        ? new Item
                        {
                            VNum = vnum, Name = "raided" + vnum, Type = NoscorePocketType.Main, ItemType = ItemType.Special,
                            Effect = ItemEffectType.RaidSeal
                        }
                        : new Item { VNum = vnum, Name = "raided" + vnum, Type = NoscorePocketType.Etc, ItemType = ItemType.Main });
                }

                if (!gates.Contains(Scripts[i]))
                {
                    var (minimum, maximum) = Levels(Scripts[i]);
                    newGates.Add(new ScriptedInstance
                    {
                        MapId = Hall, PositionX = (short)(10 + 6 * i), PositionY = GateY, Type = ScriptedInstanceType.Raid,
                        Script = Scripts[i], LevelMinimum = minimum, LevelMaximum = maximum
                    });
                }
            }

            await context.SaveChangesAsync();
            context.AddRange(newGates);
            await context.SaveChangesAsync();
        }
    }
}
