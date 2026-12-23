//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.ElementService;
using System;
using System.Linq;
using NosCore.Algorithm.DodgeChanceService;
using NosCore.Algorithm.MonsterLevelDamageService;
using NosCore.Algorithm.MonsterMissChanceService;
using NosCore.Algorithm.UpgradeBonusService;
using NosCore.Data.Enumerations.Battle;
using NosCore.GameObject.Ecs;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Tests.Shared;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // BCard type 96, subtypes 0 and 1: "Increases the equipped fairy's element by %s" and its
    // decreasing half. Card 4408 (the Fairy Attack Potion's) carries +5, the Elemental Blessing
    // cards up to +40, and gloves, bracelets and titles carry it while worn.
    [TestClass]
    public class FairyElementCardTests
    {
        private const int FairyRate = 30;

        private EquipmentStats Gear = EquipmentStats.None;
        private readonly List<BuffInstance> Buffs = new();
        private bool Transformed;
        private CombatStats Stats;

        [TestMethod]
        public async Task ATransformedCharacterFightsAsOne()
        {
            await new Spec("A character with the specialist on is transformed in combat, so neutral skills leave the fairy out")
                .Given(TheSpecialistOn)
                .WhenAsync(ResolvingTheCharactersStatsAsync)
                .Then(TheyShouldFightTransformed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABuffRaisesTheWornFairysElement()
        {
            await new Spec("An effect on the equipped fairy's element raises the element rate a character fights with")
                .Given(AWornFairyOfRate_, FairyRate)
                .And(ABuffWith_Of_, BCardEffect.IncreaseFairyElement, (short)5)
                .WhenAsync(ResolvingTheCharactersStatsAsync)
                .Then(TheElementRateShouldBe_, FairyRate + 5)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(0, 0)]
        [DataRow(2, 20)]
        public async Task ACurseRaisesTheFairysElementForEachDebuff(int debuffs, int raise)
        {
            await new Spec("16/51 raises the fairy's element by its value once per debuff on the bearer")
                .Given(AWornFairyOfRate_, FairyRate)
                .And(ABuffWith_Of_, BCardEffect.GuarantedDodgeRangedAttackFairyDamagePerDebuff, (short)10)
                .And(_Debuffs, debuffs)
                .WhenAsync(ResolvingTheCharactersStatsAsync)
                .Then(TheElementRateShouldBe_, FairyRate + raise)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheDecreasingSubtypeLowersIt()
        {
            await new Spec("The decreasing subtype takes the value off the fairy's element")
                .Given(AWornFairyOfRate_, FairyRate)
                .And(ABuffWith_Of_, BCardEffect.DecreaseFairyElement, (short)10)
                .WhenAsync(ResolvingTheCharactersStatsAsync)
                .Then(TheElementRateShouldBe_, FairyRate - 10)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WornGearCarryingTheEffectCountsToo()
        {
            await new Spec("Gloves carrying the effect raise the fairy's element while worn")
                .Given(AWornFairyOfRate_, FairyRate)
                .And(WornGearWith_Of_, BCardEffect.IncreaseFairyElement, (short)10)
                .WhenAsync(ResolvingTheCharactersStatsAsync)
                .Then(TheElementRateShouldBe_, FairyRate + 10)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WithoutAFairyTheEffectHasNothingToRaise()
        {
            await new Spec("Without a fairy there is no fairy element to raise")
                .Given(NoFairy)
                .And(ABuffWith_Of_, BCardEffect.IncreaseFairyElement, (short)5)
                .WhenAsync(ResolvingTheCharactersStatsAsync)
                .Then(TheElementRateShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheFairyBoosterAddsThirtyToTheWornFairy()
        {
            await new Spec("The Fairy Booster's card has no BCards but raises a worn fairy's element by 30")
                .Given(AWornFairyOfRate_, FairyRate)
                .And(TheFairyBoosterIsActive)
                .WhenAsync(ResolvingTheCharactersStatsAsync)
                .Then(TheElementRateShouldBe_, FairyRate + 30)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheFairyBoosterNeedsAFairy()
        {
            await new Spec("Without a fairy the booster has nothing to raise")
                .Given(NoFairy)
                .And(TheFairyBoosterIsActive)
                .WhenAsync(ResolvingTheCharactersStatsAsync)
                .Then(TheElementRateShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GearRollingAFairySurgeCarriesItsChanceAndPoints()
        {
            await new Spec("Wings with a chance to raise the fairy's element on attack carry that chance into combat")
                .Given(AWornFairyOfRate_, FairyRate)
                .And(WornGearWith_Of_And_, BCardEffect.IncreaseFairyElementOnAttack, (short)10, 40)
                .WhenAsync(ResolvingTheCharactersStatsAsync)
                .Then(TheFairySurgeShouldBe_, new ChanceDamage(10, 40))
                .And(TheElementRateShouldBe_, FairyRate)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WithoutAFairyThereIsNoSurge()
        {
            await new Spec("Without a fairy the on-attack surge has nothing to raise")
                .Given(NoFairy)
                .And(WornGearWith_Of_And_, BCardEffect.IncreaseFairyElementOnAttack, (short)10, 40)
                .WhenAsync(ResolvingTheCharactersStatsAsync)
                .Then(ThereShouldBeNoFairySurge)
                .ExecuteAsync();
        }

        [TestMethod]
        public void ASurgeThatRollsAddsItsPointsToTheHit()
        {
            var skill = new SkillInfo(SkillVnum: 1, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
                Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0,
                TargetType: 0, Element: 1, MpCost: 0, BCards: Array.Empty<BCardDto>());
            int Hit(double roll, ChanceDamage[]? surge)
            {
                var random = new Mock<IRandomProvider>();
                random.Setup(r => r.NextDouble()).Returns(roll);
                random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns((int min, int _) => min);
                var attacker = new CombatStats
                {
                    Level = 1, Class = CharacterClassType.Mage, MinHit = 1000, MaxHit = 1000,
                    IsPlayer = true, Element = 1, ElementRate = 30, FairyElementChance = surge,
                };
                return new DamageCalculator(random.Object, new MonsterLevelDamageService(), new UpgradeBonusService(),
                    new DodgeChanceService(), new MonsterMissChanceService(), new ElementService()).Calculate(attacker, new CombatStats { Level = 1 }, skill).Damage;
            }

            Assert.IsTrue(Hit(0.05, [new ChanceDamage(10, 40)]) > Hit(0.05, null));
            Assert.AreEqual(Hit(0.5, null), Hit(0.5, [new ChanceDamage(10, 40)]));
        }

        private void WornGearWith_Of_And_(BCardEffect effect, short first, int second) =>
            Gear = Gear with { BCards = new[] { new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second } } };

        private void TheFairySurgeShouldBe_(ChanceDamage expected) =>
            CollectionAssert.AreEqual(new[] { expected }, Stats.FairyElementChance?.ToArray());

        private void ThereShouldBeNoFairySurge() => Assert.IsNull(Stats.FairyElementChance);

        private void TheFairyBoosterIsActive() =>
            Buffs.Add(new BuffInstance(CardId: 131, BuffType: BuffType.Good, Caster: null,
                StartedAt: Instant.MinValue, ExpiresAt: Instant.MaxValue,
                BCards: new[] { Card(BCardEffect.IncreaseFairyElement, 30) }, Static: true));

        private void AWornFairyOfRate_(int rate) =>
            Gear = EquipmentStats.None with { ElementRate = rate, Element = ElementType.Fire, FairyWorn = true };

        private void NoFairy() => Gear = EquipmentStats.None;

        private void ABuffWith_Of_(BCardEffect effect, short value) =>
            Buffs.Add(new BuffInstance(CardId: 4408, BuffType: BuffType.Good, Caster: null,
                StartedAt: Instant.MinValue, ExpiresAt: Instant.MaxValue, BCards: new[] { Card(effect, value) }));

        private void _Debuffs(int count) => Buffs.AddRange(Enumerable.Range(1, count).Select(id =>
            new BuffInstance((short)id, BuffType.Bad, null, Instant.MinValue, Instant.MaxValue, [])));

        private void WornGearWith_Of_(BCardEffect effect, short value) =>
            Gear = Gear with { BCards = new[] { Card(effect, value) } };

        private void TheSpecialistOn() => Transformed = true;

        private void TheyShouldFightTransformed() => Assert.IsTrue(Stats.IsTransformed);

        private async Task ResolvingTheCharactersStatsAsync()
        {
            var character = (await (await TestWorld.CreateAsync()).CreateSessionAsync()).Character;
            if (Transformed)
            {
                character.Transform();
            }

            character.Level = 50;
            character.Class = CharacterClassType.Swordsman;

            var buffs = new Mock<IBuffService>();
            buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(Buffs);
            var equipment = new Mock<IEquipmentStatsService>();
            equipment.Setup(e => e.Resolve(It.IsAny<IAliveEntity>())).Returns(Gear);

            Stats = BattleStats.Provider(buffs.Object, equipment.Object).GetStats(character);
        }

        private void TheElementRateShouldBe_(int expected) => Assert.AreEqual(expected, Stats.ElementRate);

        private static BCardDto Card(BCardEffect effect, short value) => new()
        {
            Type = effect.Type(),
            SubType = effect.SubType(),
            FirstData = value,
        };
    }
}
