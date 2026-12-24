//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.ElementService;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.DodgeChanceService;
using NosCore.Algorithm.MonsterLevelDamageService;
using NosCore.Algorithm.MonsterMissChanceService;
using NosCore.Algorithm.UpgradeBonusService;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.BCardEffects;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.DamageSteps;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using VerifyMSTest;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // Writes documentation/damage-formula.verified.md: the steps come from DamageFormula, the stats each one
    // reads from its compiled code, and the effects from folding one card of each onto a fighter.
    [TestClass]
    public class DamageFormulaPageTests : VerifyBase
    {
        private const string Introduction = """
            # Damage formula

            Generated from the code by `DamageFormulaPageTests`. The steps run from top to bottom, each on what the one
            before it left. `skill.` marks what the skill brings; the rest are stats of either fighter. A hit that a step
            makes miss stops there. What happens to the damage afterwards (marks, PvP, caps, shields) is in `HitQueue`.
            """;

        private const BindingFlags Declared =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        private static readonly DamageFormula Formula = new(Mock.Of<IRandomProvider>(), new MonsterLevelDamageService(),
            new UpgradeBonusService(), new DodgeChanceService(), new MonsterMissChanceService(), new ElementService());

        private static readonly PropertyInfo[] Stats = typeof(CombatStats).GetProperties();

        private static readonly IEnumerable<BCardEffect> StatEffects = typeof(IBCardStatEffect).Assembly.GetTypes()
            .Where(type => type.IsAssignableTo(typeof(IBCardStatEffect)))
            .SelectMany(type => type.GetCustomAttributes<HandlesBCardAttribute>()).Select(handles => handles.Effect).Distinct().Order();

        [TestMethod]
        public async Task TheDocumentationShowsEveryStep()
        {
            var page = new StringBuilder(Introduction);
            WriteSteps(page, "A player's hit", Formula.PlayerHit);
            WriteSteps(page, "A monster's, NPC's or NosMate's hit", Formula.MonsterHit);

            var stepsReading = Formula.PlayerHit.Concat(Formula.MonsterHit).Select(step => step.GetType()).Distinct()
                .SelectMany(step => StatsReadBy(step).Select(stat => (stat, step.Name)))
                .ToLookup(read => read.stat, read => read.Name);
            var effects = await EffectsByStatAsync();

            page.Append("\n\n## Which step a card effect joins\n\n| Stat | Steps | Card effects |\n|---|---|---|");
            foreach (var row in Rows(stat => stepsReading.Contains(stat)))
            {
                page.Append($"\n| {string.Join(", ", row)} | {row.Key.Steps} | {row.Key.Effects} |");
            }

            page.Append("\n\n## Card effects used outside the formula\n\n| Stat | Card effects |\n|---|---|");
            foreach (var row in Rows(stat => !stepsReading.Contains(stat)))
            {
                page.Append($"\n| {string.Join(", ", row)} | {row.Key.Effects} |");
            }

            var shown = effects.SelectMany(effect => effect).ToHashSet();
            page.Append("\n\n## Card effects that need a situation this page does not set up\n\nA raid, PvP, a mage, a stack of hits, a summon at one's side or another effect to act on.\n");
            foreach (var effect in StatEffects.Where(effect => !shown.Contains(effect)))
            {
                page.Append($"\n- {effect}");
            }

            await Verify(page.Append('\n').ToString(), "md").UseDirectory("../../../../documentation").UseFileName("damage-formula");

            // Stats that the same effects raise for the same steps share a row.
            IEnumerable<IGrouping<(string Steps, string Effects), string>> Rows(Func<string, bool> listed) => Stats.Select(stat => stat.Name)
                .Where(stat => effects.Contains(stat) && listed(stat))
                .GroupBy(stat => (string.Join(", ", stepsReading[stat]), string.Join(", ", effects[stat])));
        }

        [TestMethod]
        public void EveryStatIsReadSomewhere()
        {
            var read = typeof(DamageCalculator).Assembly.GetTypes()
                .Where(type => type != typeof(CombatStats) && type != typeof(BattleStatsProvider))
                .SelectMany(type => type.GetMethods(Declared).SelectMany(MethodCalls.In))
                .Where(called => called.DeclaringType == typeof(CombatStats))
                .Select(called => called.Name)
                .Concat(Formula.PlayerHit.SelectMany(step => StatsReadBy(step.GetType())).Select(stat => $"get_{stat}"))
                .ToHashSet();

            Assert.AreEqual("", string.Join(", ", Stats.Select(stat => stat.Name).Where(stat => !read.Contains($"get_{stat}"))));
        }

        private static void WriteSteps(StringBuilder page, string title, IReadOnlyList<IDamageStep> steps)
        {
            page.Append($"\n\n## {title}\n\n| | Step | What it does | Reads |\n|---|---|---|---|");
            foreach (var (index, step) in steps.Index())
            {
                var type = step.GetType();
                var description = type.GetCustomAttribute<DescriptionAttribute>()?.Description;
                Assert.IsFalse(string.IsNullOrEmpty(description), $"{type.Name} says what it does");
                page.Append($"\n| {index + 1} | {type.Name} | {description} | {string.Join(", ", ReadBy(type))} |");
            }
        }

        private static IEnumerable<string> StatsReadBy(Type step) => ReadBy(step).Where(name => !name.StartsWith("skill."));

        private static List<string> ReadBy(Type step)
        {
            var calls = ReachedFrom(step);
            // The skill's own effects are added onto stats that later steps read.
            var added = step == typeof(SkillOwnEffects) ? Stats.Where(stat => calls.Contains(stat.SetMethod)).ToHashSet() : [];
            return Stats.Where(stat => calls.Contains(stat.GetMethod) && !added.Contains(stat)).Select(stat => stat.Name)
                .Concat(typeof(SkillInfo).GetProperties().Where(p => calls.Contains(p.GetMethod)).Select(p => $"skill.{p.Name}"))
                .ToList();
        }

        // Every method the step reaches within the battle code, lambdas included.
        private static HashSet<MethodBase?> ReachedFrom(Type step)
        {
            var reached = new HashSet<MethodBase?>();
            var waiting = new Queue<MethodBase>(step.GetNestedTypes(Declared).Append(step).SelectMany(type => type.GetMethods(Declared)));
            while (waiting.TryDequeue(out var method))
            {
                if (reached.Add(method) && method.DeclaringType != typeof(CombatStats) && method.DeclaringType != typeof(DamageRoll)
                    && method.DeclaringType?.Namespace?.StartsWith("NosCore.GameObject.Services.BattleService") == true)
                {
                    foreach (var called in MethodCalls.In(method))
                    {
                        waiting.Enqueue(called);
                    }
                }
                else if (method.DeclaringType == typeof(DamageRoll))
                {
                    foreach (var called in MethodCalls.In(method).Where(called => called.DeclaringType == typeof(CombatStats)))
                    {
                        reached.Add(called);
                    }
                }
            }

            return reached;
        }

        private static async Task<ILookup<string, BCardEffect>> EffectsByStatAsync()
        {
            var world = await TestWorld.CreateAsync();
            var player = (await world.CreateSessionAsync()).Character;
            player.MaxHp = 1000;
            // What the effects that only count under a condition ask for: heat points, tokens, and below a synchronisation
            // card, a debuff and the card a line names.
            player.GaugePoints = 20 * SpecialistGaugeComponent.PointsPerToken;

            var worn = default(LastingEffects);
            var lasting = new Mock<ILastingEffectService>();
            lasting.Setup(s => s.Of(player)).Returns(() => worn);
            world.Inject(lasting.Object);
            var synchronised = new BCardDto
            {
                Type = BCardEffect.HeroSummonAndSyncHeroSummonChanceOnAttackSkill.Type(),
                SubType = BCardEffect.HeroSummonAndSyncHeroSummonChanceOnAttackSkill.SubType()
            };
            var buffs = new Mock<IBuffService>();
            buffs.Setup(s => s.GetActiveBuffs(player)).Returns(new short[] { 20, 30 }
                .Select(card => new BuffInstance(card, BuffType.Bad, null, default, default, [synchronised])).ToList());
            world.Inject(buffs.Object);
            var stats = world.Create<BattleStatsProvider>();

            var changes = new HashSet<(string Stat, BCardEffect Effect)>();
            foreach (var element in new[] { ElementType.Fire, ElementType.Water, ElementType.Light, ElementType.Dark })
            {
                var gear = new EquipmentStats { Element = element, FairyWorn = true, HitRate = 100, CloseDefence = 100, DistanceDefence = 100,
                    MagicDefence = 100, DefenceDodge = 100, DistanceDefenceDodge = 100 };
                foreach (var (hp, act) in new (int, byte)[] { (1000, 8), (500, 9), (100, 10) })
                {
                    player.Hp = hp;
                    player.MapInstance.ExpansionAct = act;
                    // A line no effect claims, so that both sides are folded.
                    var bare = With(new BCardDto());
                    foreach (var effect in Enum.GetValues<BCardEffect>().Distinct())
                    {
                        var with = With(new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = 20, SecondData = 30 });
                        changes.UnionWith(Stats.Where(stat => stat.Name != nameof(CombatStats.Buffs) && !Equals(stat.GetValue(bare), stat.GetValue(with)))
                            .Select(stat => (stat.Name, effect)));
                    }
                }

                CombatStats With(BCardDto line)
                {
                    worn = new LastingEffects(gear, [line]);
                    return stats.GetStats(player);
                }
            }

            return changes.OrderBy(change => (int)change.Effect).ToLookup(change => change.Stat, change => change.Effect);
        }
    }
}
