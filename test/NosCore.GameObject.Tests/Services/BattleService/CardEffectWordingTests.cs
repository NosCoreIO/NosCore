//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // Puts one line of each card effect on the attacker, then on the target, and holds what the hit does against the
    // client's sentence for it in documentation/dat/BCard.dat.md: whose hits change, and by points or by a percentage.
    [TestClass]
    public partial class CardEffectWordingTests
    {
        // Card types whose sentences do not all say that they change the hits their bearer takes, and why they do.
        private static readonly Dictionary<byte, string> TakenWithoutSayingSo = new()
        {
            [12] = "Worn on armour: the attacks are those of others.",
            [15] = "The increases say 'damage taken'.",
            [35] = "The passives of the resistance runes, on armour.",
            [90] = "Carried only by a fire monster; its counterpart of water carries type 98.",
            [98] = "98/31 says 'damage sustained'; monsters carry the others against their own element.",
        };

        private static readonly PropertyInfo[] Stats = typeof(CombatStats).GetProperties().Where(stat => stat.PropertyType == typeof(int)).ToArray();

        private static readonly IReadOnlyList<(BCardEffect Effect, byte Type, string Text)> Sentences = BCardVocabulary.Read()
            .Where(row => row.Effect.Length > 0 && row.Text.Length > 0)
            .Select(row => (Enum.Parse<BCardEffect>(row.Effect), row.Type, row.Text)).ToList();

        private TestWorld World;
        private PlayerComponentBundle Player;
        private LastingEffects Worn;

        [GeneratedRegex("taken|received|receiving|sustained|incoming|defending|are attacked|resistance|defences? |dodg|morale|^damage from|damage from (all|melee|ranged|magic)", RegexOptions.IgnoreCase)]
        private static partial Regex HitsTaken();

        [GeneratedRegex("enemy's|target's|of magic defence", RegexOptions.IgnoreCase)]
        private static partial Regex OfTheOther();

        [GeneratedRegex(@"\bby %s(?<percent>%%)?(?!\w)")]
        private static partial Regex Amount();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.Random.Setup(r => r.NextDouble()).Returns(0.1);
            Player = (await World.CreateSessionAsync()).Character;
            Player.MaxHp = 1000;
            Player.Hp = 100;
            var lasting = new Mock<ILastingEffectService>();
            lasting.Setup(s => s.Of(Player)).Returns(() => Worn);
            World.Inject(lasting.Object);
        }

        [TestMethod]
        public void AnEffectChangesTheHitsItsSentenceSays()
        {
            var hits = World.Create<DamageCalculator>();
            var bare = Elements.Select(element => With(new BCardDto(), element)).ToList();
            var wrong = new List<string>();
            foreach (var (effect, type, text) in Sentences)
            {
                var held = Elements.Select(element => With(Line(effect), element)).ToList();
                var pairs = bare.Zip(held).SelectMany(pair => Skills.Select(skill => (Bare: pair.First, Held: pair.Second, Skill: Skill(skill, pair.First.Element)))).ToList();
                var dealt = pairs.Any(p => Hit(p.Held, p.Bare, p.Skill) != Hit(p.Bare, p.Bare, p.Skill));
                var taken = pairs.Any(p => Hit(p.Bare, p.Held, p.Skill) != Hit(p.Bare, p.Bare, p.Skill));
                var saysTaken = TakenWithoutSayingSo.ContainsKey(type) || (HitsTaken().IsMatch(text) && !OfTheOther().IsMatch(text));
                if ((dealt && !taken && saysTaken) || (taken && !saysTaken))
                {
                    wrong.Add($"{effect} changes the hits its bearer {(taken ? "takes" : "deals")}: \"{text}\"");
                }
            }

            Assert.IsTrue(Skills.All(skill => Hit(bare[0], bare[0], Skill(skill, 0)) > 0), "every kind of attack lands");
            Assert.AreEqual("", string.Join(Environment.NewLine, wrong));

            int Hit(CombatStats attacker, CombatStats target, SkillInfo skill) => hits.Calculate(attacker with { GuaranteedHitChance = 100 },
                target with { IsPlayer = false, IsMonster = true }, skill).Damage;
        }

        [TestMethod]
        public void AnEffectAddsPointsOrAPercentageAsItsSentenceSays()
        {
            var wrong = new List<string>();
            var (bare, doubled) = (With(new BCardDto(), ElementType.Fire), With(new BCardDto(), ElementType.Fire, 2));
            foreach (var (effect, _, text) in Sentences)
            {
                var amount = Amount().Match(text);
                if (!amount.Success)
                {
                    continue;
                }

                var percent = amount.Groups["percent"].Success;
                var (held, heldDoubled) = (With(Line(effect), ElementType.Fire), With(Line(effect), ElementType.Fire, 2));
                foreach (var stat in Stats)
                {
                    var (change, changeDoubled) = (Of(held) - Of(bare), Of(heldDoubled) - Of(doubled));
                    var isShare = Of(bare) != Of(doubled) ? change != changeDoubled : stat.Name.EndsWith("Percent", StringComparison.Ordinal);
                    // A stat the gear does not raise is only known to be a percentage by its name.
                    if (change != 0 && isShare != percent && (isShare || Of(bare) != Of(doubled)))
                    {
                        wrong.Add($"{effect} adds {(isShare ? "a percentage" : "points")} to {stat.Name}: \"{text}\"");
                    }

                    int Of(CombatStats stats) => stat.GetValue(stats) is int value ? value : 0;
                }
            }

            Assert.AreEqual("", string.Join(Environment.NewLine, wrong));
        }

        private static readonly ElementType[] Elements = [ElementType.Fire, ElementType.Water, ElementType.Light, ElementType.Dark];

        // Melee, ranged and magic.
        private static readonly byte[] Skills = [0, 1, 2];

        private static SkillInfo Skill(byte type, byte element) => new(1, 1, 0, 0, 0, 0, type, TargetHitType.SingleTargetHit, 0, 0, 0, element, 0, []);

        private static BCardDto Line(BCardEffect effect) => new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = 20, SecondData = 30 };

        private CombatStats With(BCardDto line, ElementType element, int gear = 1)
        {
            Worn = new LastingEffects(new EquipmentStats
            {
                Element = element, FairyWorn = true, ElementRate = 50 * gear, CriticalChance = 15, DistanceCriticalChance = 15,
                MinHit = 1000 * gear, MaxHit = 1000 * gear, MinDistance = 1000 * gear, MaxDistance = 1000 * gear,
                HitRate = 5000 * gear, DistanceRate = 5000 * gear, DefenceDodge = 100 * gear, DistanceDefenceDodge = 100 * gear,
                CloseDefence = 100 * gear, DistanceDefence = 100 * gear, MagicDefence = 100 * gear,
                FireResistance = 10 * gear, WaterResistance = 10 * gear, LightResistance = 10 * gear, DarkResistance = 10 * gear
            }, [line]);
            return World.Create<BattleStatsProvider>().GetStats(Player);
        }
    }
}
