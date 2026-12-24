//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Data.Enumerations.Battle;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using NodaTime;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class WeaponKindBonusTests
    {
        private const int Bonus = 100;

        private static readonly SkillInfo Skill = new(
            SkillVnum: 1, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
            Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0, TargetType: 0,
            Element: 0, MpCost: 0, BCards: []);

        private TestWorld World;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Session.Character.Level = 50;
        }

        [TestMethod]
        [DataRow(CharacterClassType.Swordsman, BCardEffect.AttackPowerMeleeAttacksIncreased, true)]
        [DataRow(CharacterClassType.Swordsman, BCardEffect.AttackPowerRangedAttacksIncreased, false)]
        [DataRow(CharacterClassType.Archer, BCardEffect.AttackPowerRangedAttacksIncreased, true)]
        [DataRow(CharacterClassType.Archer, BCardEffect.AttackPowerMeleeAttacksIncreased, false)]
        [DataRow(CharacterClassType.Mage, BCardEffect.AttackPowerMagicalAttacksIncreased, true)]
        [DataRow(CharacterClassType.Mage, BCardEffect.AttackPowerRangedAttacksIncreased, false)]
        public void AnAttackBonusRaisesTheWeaponOfItsKind(CharacterClassType cls, BCardEffect effect, bool main)
        {
            Session.Character.Class = cls;
            var before = StatsWith();

            var after = StatsWith(Card(effect));

            Assert.AreEqual(before.MinHit + (main ? Bonus : 0), after.MinHit);
            Assert.AreEqual(before.MaxHit + (main ? Bonus : 0), after.MaxHit);
            Assert.AreEqual(before.MinDistance + (main ? 0 : Bonus), after.MinDistance);
            Assert.AreEqual(before.MaxDistance + (main ? 0 : Bonus), after.MaxDistance);
        }

        [TestMethod]
        [DataRow(CharacterClassType.Swordsman, BCardEffect.TargetMeleeHitRateIncreased, true)]
        [DataRow(CharacterClassType.Archer, BCardEffect.TargetRangedHitRateIncreased, true)]
        [DataRow(CharacterClassType.Archer, BCardEffect.TargetMeleeHitRateIncreased, false)]
        [DataRow(CharacterClassType.Mage, BCardEffect.TargetMagicalConcentrationIncreased, true)]
        [DataRow(CharacterClassType.Mage, BCardEffect.TargetRangedHitRateIncreased, false)]
        public void AHitRateBonusRaisesTheWeaponOfItsKind(CharacterClassType cls, BCardEffect effect, bool main)
        {
            Session.Character.Class = cls;
            var before = StatsWith();

            var after = StatsWith(Card(effect));

            Assert.AreEqual(before.HitRate + (main ? Bonus : 0), after.HitRate);
            Assert.AreEqual(before.DistanceRate + (main ? 0 : Bonus), after.DistanceRate);
        }

        [TestMethod]
        [DataRow(CharacterClassType.Swordsman, 1)]
        [DataRow(CharacterClassType.Archer, 1)]
        [DataRow(CharacterClassType.Mage, 2)]
        public void AConcentrationPercentOnlyRaisesAMagicWeapon(CharacterClassType cls, int factor)
        {
            Session.Character.Class = cls;
            var before = StatsWith();

            var after = StatsWith(Card(BCardEffect.IncreaseConcentration));

            Assert.AreEqual(before.HitRate * factor, after.HitRate);
            Assert.AreEqual(before.DistanceRate, after.DistanceRate);
        }

        [TestMethod]
        [DataRow((byte)0, 100)]
        [DataRow((byte)1, 200)]
        public void AMonstersAttackTakesTheBonusOfItsSkillsKind(byte skillType, int expected)
        {
            var monster = MonsterUnderBuff.Stats(new NpcMonsterDto { DamageMinimum = 100, DamageMaximum = 100 },
                [Card(BCardEffect.AttackPowerRangedAttacksIncreased)]);

            Assert.AreEqual(expected, AttackProfile.For(monster, monster, Skill with { Type = skillType }).MainMinDmg);
        }

        private CombatStats StatsWith(params BCardDto[] bCards)
        {
            var buffs = new Mock<IBuffService>();
            buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(new List<BuffInstance>
            {
                new(CardId: 1, BuffType: BuffType.Good, Caster: null, StartedAt: Instant.MinValue, ExpiresAt: Instant.MaxValue, BCards: bCards)
            });
            var equipment = new Mock<IEquipmentStatsService>();
            equipment.Setup(e => e.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            return BattleStats.Provider(buffs.Object, equipment.Object).GetStats(Session.Character);
        }

        private static BCardDto Card(BCardEffect effect) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = Bonus };
    }
}
