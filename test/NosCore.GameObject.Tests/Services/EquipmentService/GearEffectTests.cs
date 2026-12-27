//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.FairyUpgradeService;
using NosCore.Algorithm.RuneCarvingService;
using NosCore.Algorithm.SpecialistPointService;
using NosCore.Algorithm.SpPerfectionService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SpecialistCardService;
using NosCore.GameObject.Tests.Services.BattleService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using VerifyMSTest;

namespace NosCore.GameObject.Tests.Services.EquipmentService
{
    // Two players in the same gear and a monster fight with and without each option a piece can carry. What changes is
    // written into the documentation, and an option that changes nothing needs its reason here.
    [TestClass]
    public class GearEffectTests : VerifyBase
    {
        private const int OptionValue = 20;
        private const byte RuneLevel = 6;
        private const string Misses = "misses in 100";

        // Every roll of a hit gets the same number: a fighter's hit is critical under 0.3, and an option that adds to that
        // makes it critical at 0.35. A chance of 15 lands at 0.14, where a hit on a monster misses.
        private const int CriticalChance = 30;
        private static readonly (double Roll, string Luck)[] Rolls = [(0.999, ""), (0.35, ", nearly critical"), (0.29, ", critical"), (0.14, ", lucky")];

        private const string Introduction = """
            # What each gear option does in a fight

            Generated from the code by `GearEffectTests`. A level 50 player fights a monster and another player with and
            without each option, at a value of 20, or at the value of a level 6 rune. The hits show the damage before and
            after; of the elements, kinds of attack and monster races, the one the option changes most is shown. A chance
            is taken as landing where only then something changes. What shows in no hit is named in the last column.


            """;

        private static readonly Dictionary<ArmorShellOptionType, string> Reasons = new (string Why, ArmorShellOptionType[] Options)[]
        {
            ("No recording shows which cards it resists.",
            [
                ArmorShellOptionType.ReducedHandOfDeath, ArmorShellOptionType.ReducedBlind, ArmorShellOptionType.ReducedBind, ArmorShellOptionType.ReducedWeakenDefence,
                ArmorShellOptionType.ReducedShock, ArmorShellOptionType.ReducedParalysis, ArmorShellOptionType.ReducedAllNegativeEffects
            ]),
            ("No recording shows whether its value is a chance or a share of the damage.", [ArmorShellOptionType.RecoverDamageTakenAsHp]),
            ("No recording shows how a reward of one item is rounded.", [ArmorShellOptionType.IncreasedMinigameRewards]),
            ("No recording shows whether it stops the whole hit or its elemental share.",
            [
                ArmorShellOptionType.PvpImmuneToFire, ArmorShellOptionType.PvpImmuneToWater, ArmorShellOptionType.PvpImmuneToLight, ArmorShellOptionType.PvpImmuneToShadow
            ]),
        }.SelectMany(group => group.Options.Select(option => (Option: option, group.Why))).ToDictionary(entry => entry.Option, entry => entry.Why);

        private static readonly ElementType[] Elements = [ElementType.Fire, ElementType.Water, ElementType.Light, ElementType.Dark];

        private static readonly (MonsterRace Race, byte Type, string Name)[] Races =
        [
            (MonsterRace.People, 0, "human"), (MonsterRace.LowLevel, 0, "plant"), (MonsterRace.LowLevel, 1, "animal"), (MonsterRace.LowLevel, 2, "monster"),
            (MonsterRace.HighLevel, 0, "high-level plant"), (MonsterRace.HighLevel, 1, "high-level animal"), (MonsterRace.HighLevel, 2, "high-level monster"),
            (MonsterRace.HighLevel, 3, "high-level dragon"), (MonsterRace.Furry, 0, "Kovolt"), (MonsterRace.Undead, 0, "undead"),
        ];

        private static readonly (EquipmentType Slot, ItemType Type)[] Pieces =
        [
            (EquipmentType.MainWeapon, ItemType.Weapon), (EquipmentType.SecondaryWeapon, ItemType.Weapon), (EquipmentType.Armor, ItemType.Armor), (EquipmentType.Boots, ItemType.Fashion),
            (EquipmentType.Fairy, ItemType.Jewelery), (EquipmentType.Necklace, ItemType.Jewelery), (EquipmentType.Sp, ItemType.Specialist),
        ];

        private static readonly PropertyInfo[] GearStats = typeof(EquipmentStats).GetProperties(BindingFlags.Public | BindingFlags.Instance);

        private TestWorld World;
        private ClientSession Wearer;
        private ClientSession Rival;
        private EquipmentStatsService Equipment;
        private BattleStatsProvider Provider;
        private VitalityService Vitality;

        private static short VNumOf(EquipmentType slot) => (short)(900 + (int)slot);

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Wearer = await World.CreateSessionAsync();
            Rival = await World.CreateSessionAsync();
            var catalog = Pieces.Select(piece => (ItemDto)new Item
            {
                VNum = VNumOf(piece.Slot), Type = NoscorePocketType.Equipment, ItemType = piece.Type, EquipmentSlot = piece.Slot
            }).ToList();
            Equipment = new EquipmentStatsService(new CardCatalog(ShellCards(), [], []), new EquipmentSetCatalog([], [], [], catalog),
                new SpecialistCardService(new SpecialistPointService()), new SpPerfectionService(), RuneMock.Effects(), ShellMock.Upgrades());
            World.Inject<IEquipmentStatsService>(Equipment);
            World.UseReal<IBuffService, BuffService>().UseReal<ILastingEffectService, LastingEffectService>();
            Provider = World.Create<BattleStatsProvider>();
            Vitality = World.Create<VitalityService>();

            var items = World.CreateItemGenerator(catalog);
            foreach (var session in new[] { Wearer, Rival })
            {
                session.Character.Level = 50;
                foreach (var (slot, _) in Pieces)
                {
                    var piece = items.Create(VNumOf(slot), 1);
                    if (piece is WearableInstance gear)
                    {
                        Forge(gear, slot);
                    }

                    World.InventoryService.AddItemToPocket(session.Character, InventoryItemInstance.Create(piece, session.Character.CharacterId),
                        NoscorePocketType.Wear, (short)slot);
                }

                session.Character.Transform();
            }
        }

        [TestMethod]
        public async Task TheDocumentationShowsWhatEachOptionDoes()
        {
            var page = new StringBuilder();
            var idle = new List<Enum>();
            Table("Weapon shells", EquipmentType.MainWeapon, Enum.GetValues<WeaponShellOptionType>(), Option);
            Table("Armour shells", EquipmentType.Armor, Enum.GetValues<ArmorShellOptionType>(), Option);
            Table("Cellons", EquipmentType.Necklace, Enum.GetValues<CellonType>(), Option);
            Table("Fairies", EquipmentType.Fairy, Enum.GetValues<FairyOptionType>(), Option);
            Table("Weapon runes", EquipmentType.MainWeapon, Enum.GetValues<RuneType>().Where(r => r < RuneType.ArmorSpecialistHpMpIncreased), Rune);
            Table("Armour runes", EquipmentType.Armor, Enum.GetValues<RuneType>().Where(r => r >= RuneType.ArmorSpecialistHpMpIncreased), Rune);

            await Verify($"{Introduction}{page}", "md").UseDirectory("../../../../documentation").UseFileName("gear-effects");
            Assert.AreEqual("", string.Join(", ", Reasons.Keys.Cast<Enum>().Except(idle)), "these do something now: take their reason out");
            Assert.AreEqual("", string.Join(", ", idle.Except(Reasons.Keys.Cast<Enum>())), "these do nothing: wire them or say why not");

            void Table<T>(string title, EquipmentType slot, IEnumerable<T> options, Action<WearableInstance, T> put) where T : struct, Enum
            {
                page.Append($"## {title}\n\n| Option | Hits a monster | Hits a player | Hit by a monster | Hit by a player | Maximum HP and MP | Else |\n|---|---|---|---|---|---|---|\n");
                foreach (var option in options)
                {
                    var cells = Compare(piece => put(piece, option), slot);
                    if (cells.All(c => c == ""))
                    {
                        idle.Add(option);
                        cells[^1] = option is ArmorShellOptionType shell && Reasons.TryGetValue(shell, out var why) ? why : "";
                    }

                    page.Append($"| {option} | {string.Join(" | ", cells)} |\n");
                }

                page.Append('\n');
            }
        }

        private static void Option<T>(WearableInstance piece, T option) where T : struct, Enum => piece.EquipmentOptions =
        [
            new EquipmentOptionDto { Id = Guid.NewGuid(), WearableInstanceId = piece.Id, Level = 1, Type = Convert.ToByte(option), Value = OptionValue }
        ];

        private static void Rune(WearableInstance piece, RuneType rune) => piece.Runes = [new CarvedRune(rune, RuneLevel, false)];

        private string[] Compare(Action<WearableInstance> put, EquipmentType slot)
        {
            var piece = Piece(Wearer, slot);
            piece.EquipmentOptions = [];
            piece.Runes = [];
            var bare = Measure();
            put(piece);
            var held = Measure();
            piece.EquipmentOptions = [];
            piece.Runes = [];

            var cells = Enumerable.Range(0, 4).Select(column => Largest(bare.Hits[column], held.Hits[column])).ToList();
            cells.Add(bare.Maximum == held.Maximum ? "" : $"{bare.Maximum} → {held.Maximum}");
            var shown = cells.Any(c => c != "");
            cells.Add(string.Join(", ", GearStats
                .Where(stat => stat.Name != nameof(EquipmentStats.BCards) && !shown)
                .SelectMany(stat => Changed(stat, bare.Gear, held.Gear))
                .Concat(shown ? [] : (held.Gear.BCards ?? []).Select(b => $"{b.Effect()} {b.FirstData}"))));
            return [.. cells];
        }

        private static IEnumerable<string> Changed(PropertyInfo stat, object before, object after)
        {
            var (old, now) = (stat.GetValue(before), stat.GetValue(after));
            return Equals(old, now) ? []
                : old is PvpShellStats or KillRecovery ? stat.PropertyType.GetProperties().Where(inner => inner.CanWrite).SelectMany(inner => Changed(inner, old, now.NotNull()))
                : [stat.Name];
        }

        private static string Largest(Dictionary<string, int> before, Dictionary<string, int> after)
        {
            var change = before.Where(hit => after[hit.Key] != hit.Value)
                .OrderBy(hit => hit.Key.Contains(Misses) ? Rolls.Length : Array.FindLastIndex(Rolls, r => hit.Key.Contains(r.Luck))).ThenByDescending(hit => Math.Abs(after[hit.Key] - hit.Value) / (double)Math.Max(1, hit.Value)).FirstOrDefault();
            return change.Key == null ? "" : $"{change.Value} → {after[change.Key]} ({change.Key})";
        }

        private (Dictionary<string, int>[] Hits, string Maximum, EquipmentStats Gear) Measure()
        {
            var hits = Enumerable.Range(0, 4).Select(_ => new Dictionary<string, int>()).ToArray();
            foreach (var element in Elements)
            {
                foreach (var session in new[] { Wearer, Rival })
                {
                    ((Item)Piece(session, EquipmentType.Fairy).Item).Element = element;
                }

                var wearer = Provider.GetStats(Wearer.Character);
                var rival = Provider.GetStats(Rival.Character);
                foreach (var kind in Enum.GetValues<AttackKind>())
                {
                    foreach (var (roll, luck) in Rolls)
                    {
                        var name = $"{element}, {kind}{luck}";
                        foreach (var (race, type, raceName) in Races)
                        {
                            hits[0][$"{name}, {raceName}"] = Hit(wearer, Monster(race, type, element), kind, roll);
                        }

                        hits[1][name] = Hit(wearer, rival, kind, roll);
                        hits[2][name] = Hit(Monster(MonsterRace.People, 0, element), wearer, kind, roll);
                        hits[3][name] = Hit(rival, wearer, kind, roll);
                    }

                    var monster = Monster(MonsterRace.People, 0, element);
                    hits[0][$"{Misses}, {kind}"] = CountMisses(wearer, monster, kind);
                    hits[1][$"{Misses}, {kind}"] = CountMisses(wearer, rival, kind);
                    hits[2][$"{Misses}, {kind}"] = CountMisses(monster, wearer, kind);
                    hits[3][$"{Misses}, {kind}"] = CountMisses(rival, wearer, kind);
                }
            }

            Vitality.Refresh(Wearer.Character);
            return (hits, $"{Wearer.Character.MaxHp}/{Wearer.Character.MaxMp}", Equipment.Resolve(Wearer.Character));
        }

        private static int CountMisses(CombatStats attacker, CombatStats defender, AttackKind kind) =>
            Enumerable.Range(0, 100).Count(roll => Hit(attacker, defender, kind, (roll + 0.5) / 100) == 0);

        private static int Hit(CombatStats attacker, CombatStats defender, AttackKind kind, double roll)
        {
            var skill = new SkillInfo(1, 1, 0, 0, 0, 0, (byte)kind, TargetHitType.SingleTargetHit, 0, 0, 0, attacker.Element, 0, []);
            var damage = TestDamageCalculator.With(new FixedRandom(roll)).Calculate(attacker, defender, skill).Damage;
            return attacker.IsPlayer && defender.IsPlayer ? DamageModifiers.PvpDamage(damage, attacker, defender) : damage;
        }

        private sealed class FixedRandom(double roll) : IRandomProvider
        {
            public int Next(int minValue, int maxValue) => minValue;
            public double NextDouble() => roll;
        }

        private static CombatStats Monster(MonsterRace race, byte type, ElementType element) => new()
        {
            Level = 50, Morale = 50, IsMonster = true, Race = race, RaceType = type, IsMapBoss = race == MonsterRace.People,
            MinHit = 2000, MaxHit = 2000, MinDistance = 2000, MaxDistance = 2000, HitRate = 300, DistanceRate = 300,
            CriticalChance = CriticalChance, CriticalRate = 100, DistanceCriticalChance = CriticalChance, DistanceCriticalRate = 100,
            Element = (byte)element, ElementRate = 50, Defence = 300, DistanceDefence = 300, MagicDefence = 300,
            DefenceDodge = 1000, DistanceDefenceDodge = 1000, FireResistance = 40, WaterResistance = 40, LightResistance = 40, DarkResistance = 40,
        };

        private static WearableInstance Piece(ClientSession session, EquipmentType slot) =>
            (WearableInstance)session.Character.Inventory.Values
                .Single(i => i.Type == NoscorePocketType.Wear && i.Slot == (short)slot).ItemInstance;

        private static void Forge(WearableInstance piece, EquipmentType slot)
        {
            switch (slot)
            {
                case EquipmentType.MainWeapon or EquipmentType.SecondaryWeapon:
                    piece.DamageMinimum = piece.DamageMaximum = 2000;
                    piece.HitRate = 500;
                    piece.CriticalLuckRate = CriticalChance;
                    piece.CriticalRate = 100;
                    break;
                case EquipmentType.Armor:
                    piece.CloseDefence = piece.DistanceDefence = piece.MagicDefence = 500;
                    piece.DefenceDodge = piece.DistanceDefenceDodge = 100;
                    break;
                case EquipmentType.Boots:
                    piece.FireResistance = piece.WaterResistance = piece.LightResistance = piece.DarkResistance = 40;
                    break;
                case EquipmentType.Fairy:
                    piece.ElementRate = 50;
                    break;
            }
        }

        private static List<CardDto> ShellCards() => Enum.GetValues<WeaponShellOptionType>()
            .Where(o => o is >= WeaponShellOptionType.MinorBleeding and <= WeaponShellOptionType.DeadlyBlackout)
            .Select(o => new CardDto { CardId = (short)o, WeaponShellOption = o }).ToList();
    }
}
