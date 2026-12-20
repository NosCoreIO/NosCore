//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class RaceAndLowHpTargetCardTests
    {
        private TestWorld World;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
        }

        private static BCardDto Card(BCardEffect effect, int first, int second = 0) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second };

        private static CombatStats StatsWith(int hp, params BCardDto[] bCards)
        {
            var entity = new Mock<INonPlayableEntity>();
            entity.SetupGet(e => e.NpcMonster).Returns(new NpcMonsterDto { DamageMinimum = 100, DamageMaximum = 100 });
            entity.SetupGet(e => e.Level).Returns((byte)1);
            entity.SetupGet(e => e.Hp).Returns(hp);
            entity.SetupGet(e => e.MaxHp).Returns(1000);

            var buff = new BuffInstance(CardId: 1, BuffType: BuffType.Good, Caster: null, StartedAt: Instant.MinValue,
                ExpiresAt: Instant.MaxValue, BCards: bCards);
            var buffService = new Mock<IBuffService>();
            buffService.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns([buff]);
            var equipment = new Mock<IEquipmentStatsService>();
            equipment.Setup(s => s.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            return BattleStats.Provider(buffService.Object, equipment.Object).GetStats(entity.Object);
        }

        private static SkillInfo SkillWith(params BCardDto[] bCards) => new(SkillVnum: 1, CastId: 1, Cooldown: 0,
            AttackAnimation: 0, CastEffect: 0, Effect: 0, Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0,
            TargetRange: 0, TargetType: 0, Element: 0, MpCost: 0, BCards: bCards);

        private DamageCalculator Calculator(double roll = 0.99)
        {
            World.Random.Setup(r => r.NextDouble()).Returns(roll);
            World.Random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns(0);
            return World.Create<DamageCalculator>();
        }

        private static readonly CombatStats Attacker = new() { Level = 50, MinHit = 1000, MaxHit = 1000, HitRate = 5000, Morale = 50, IsPlayer = true };

        private static readonly CombatStats Kovolt = new() { Level = 50, Race = MonsterRace.Furry, RaceType = (byte)FurryRaceType.Kovolt };

        [TestMethod]
        public void ARaceDamageCardNamesTheRaceAsRaceTimesTenPlusType()
        {
            var stats = StatsWith(1000, Card(BCardEffect.LeonaPassiveSkillIncreaseDamageAgainst, 2, 15));

            CollectionAssert.AreEqual(new[] { new RaceDamage(MonsterRace.LowLevel, (byte)MonsterRaceType.Monster, 15) },
                stats.RaceDamage?.ToArray());
        }

        [TestMethod]
        public void TheDragonHunterCardRaisesHitsOnHighLevelDragons()
        {
            var stats = StatsWith(1000, Card(BCardEffect.HugeSnowmanHighLevelDragonDamageIncreased, 3));

            CollectionAssert.AreEqual(new[] { new RaceDamage(MonsterRace.HighLevel, (byte)MonsterRaceType.Dragon, 3) },
                stats.RaceDamage?.ToArray());
        }

        [TestMethod]
        public void StatsCarryTheShareOfHpLeftAndTheLowHpTargetCard()
        {
            var stats = StatsWith(150, Card(BCardEffect.DamageIncreasedOnLowHpTarget, 20, 5));

            Assert.AreEqual(15, stats.HpPercent);
            CollectionAssert.AreEqual(new[] { new LowHpTargetDamage(20, 5) }, stats.LowHpTargetDamage?.ToArray());
        }

        [TestMethod]
        public void TheLowHpTargetCardOnlyCountsBelowItsThreshold()
        {
            var calculator = Calculator();
            var attacker = Attacker with { LowHpTargetDamage = [new LowHpTargetDamage(20, 5)] };
            var target = new CombatStats { Level = 50, HpPercent = 19 };

            var plain = calculator.Calculate(Attacker, target, SkillWith()).Damage;

            Assert.AreEqual(plain * 105 / 100, calculator.Calculate(attacker, target, SkillWith()).Damage);
            Assert.AreEqual(plain, calculator.Calculate(attacker, target with { HpPercent = 20 }, SkillWith()).Damage);
        }

        [TestMethod]
        public void ASkillsRaceCriticalCardOnlyCountsAgainstThatRace()
        {
            var calculator = Calculator(roll: 0.3);
            var skill = SkillWith(Card(BCardEffect.SpecialisationBuffResistanceIncreaseCriticalAgainst, 20, 50));

            Assert.AreEqual(SuPacketHitMode.SuccessAttack, calculator.Calculate(Attacker, Kovolt, SkillWith()).HitMode);
            Assert.AreEqual(SuPacketHitMode.CriticalAttack, calculator.Calculate(Attacker, Kovolt, skill).HitMode);
            Assert.AreEqual(SuPacketHitMode.SuccessAttack,
                calculator.Calculate(Attacker, Kovolt with { RaceType = (byte)FurryRaceType.Catsy }, skill).HitMode);
        }
    }
}
