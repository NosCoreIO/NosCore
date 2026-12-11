//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.DodgeChanceService;
using NosCore.Algorithm.MonsterLevelDamageService;
using NosCore.Algorithm.UpgradeBonusService;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class PvpArmourShellTests
    {
        private static DamageCalculator Calculator(double roll)
        {
            var random = new Mock<IRandomProvider>();
            random.Setup(r => r.NextDouble()).Returns(roll);
            random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns(0);
            return new DamageCalculator(random.Object, new MonsterLevelDamageService(), new UpgradeBonusService(), new DodgeChanceService());
        }

        private static CombatStats Attacker(CharacterClassType cls = CharacterClassType.Swordsman, PvpShellStats shell = default) => new()
        {
            Level = 50,
            Class = cls,
            MinHit = 400,
            MaxHit = 400,
            HitRate = 5000,
            Morale = 50,
            IsPlayer = true,
            PvpShell = shell,
        };

        private static CombatStats Defender(PvpShellStats shell, bool isPlayer = true) => new()
        {
            Level = 50,
            Defence = 200,
            MagicDefence = 200,
            IsPlayer = isPlayer,
            PvpShell = shell,
        };

        private static SkillInfo Skill(byte type) => new(
            SkillVnum: 1, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
            Type: type, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0,
            TargetType: 0, Element: 0, Duration: 0, MpCost: 0, BCards: Array.Empty<BCardDto>());

        private static DamageResult Hit(PvpShellStats defence, double roll, byte type = 0,
            CharacterClassType cls = CharacterClassType.Swordsman, PvpShellStats attack = default, bool isPlayer = true) =>
            Calculator(roll).Calculate(Attacker(cls, attack), Defender(defence, isPlayer), Skill(type));

        [TestMethod]
        public void RaisingTheOverallDefenceTakesLessDamage() =>
            Assert.IsTrue(Hit(new PvpShellStats(DefenceIncrease: 50), 0.99).Damage < Hit(default, 0.99).Damage);

        [TestMethod]
        public void TheMeleeDodgeWorksOnlyOnALuckyRoll()
        {
            var shell = new PvpShellStats(MeleeDodgeChance: 20);

            Assert.AreEqual(SuPacketHitMode.Miss, Hit(shell, 0.1).HitMode);
            Assert.AreNotEqual(SuPacketHitMode.Miss, Hit(shell, 0.5).HitMode);
        }

        [TestMethod]
        public void TheMagicDodgeLetsAMageMiss()
        {
            var shell = new PvpShellStats(MagicDodgeChance: 20);

            Assert.AreNotEqual(SuPacketHitMode.Miss, Hit(default, 0.1, type: 2, cls: CharacterClassType.Mage).HitMode);
            Assert.AreEqual(SuPacketHitMode.Miss, Hit(shell, 0.1, type: 2, cls: CharacterClassType.Mage).HitMode);
        }

        [TestMethod]
        public void ADodgeOfAnotherKindDoesNothing() =>
            Assert.AreNotEqual(SuPacketHitMode.Miss, Hit(new PvpShellStats(RangedDodgeChance: 100, MagicDodgeChance: 100), 0.99).HitMode);

        [TestMethod]
        public void TheAttackersAlwaysHitOptionBeatsTheDodge() =>
            Assert.AreNotEqual(SuPacketHitMode.Miss,
                Hit(new PvpShellStats(MeleeDodgeChance: 100), 0.99, attack: new PvpShellStats(AlwaysHits: true)).HitMode);

        [TestMethod]
        public void APvpDodgeBonusRaisesTheDodgeAgainstPlayersOnly()
        {
            var defender = Defender(default) with { DefenceDodge = 5000 };
            var dodging = defender with { PvpDodgePercent = 100 };

            Assert.AreNotEqual(SuPacketHitMode.Miss, Calculator(0.3).Calculate(Attacker(), defender, Skill(0)).HitMode);
            Assert.AreEqual(SuPacketHitMode.Miss, Calculator(0.3).Calculate(Attacker(), dodging, Skill(0)).HitMode);
            Assert.AreNotEqual(SuPacketHitMode.Miss,
                Calculator(0.3).Calculate(Attacker() with { IsPlayer = false }, dodging, Skill(0)).HitMode);
        }

        [TestMethod]
        public void TheOptionsDoNothingAgainstAMonster() =>
            Assert.AreEqual(Hit(default, 0.1, isPlayer: false),
                Hit(new PvpShellStats(DefenceIncrease: 50, MeleeDodgeChance: 100), 0.1, isPlayer: false));
    }
}
