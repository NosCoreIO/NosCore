//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // When the defender's armour upgrade is ahead of the attacker's weapon, the defence grows by
    // the same upgrade table the attacker gets when it is ahead: 10%, 15%, 22% for a lead of 1, 2, 3.
    // Measured hits put the lead closer to 7%, 11%, 16%, but those were taken against NosCore and
    // cannot tell the two apart; these tests pin the current values until hits against the game
    // itself settle it.
    [TestClass]
    public class DefenderUpgradeLeadTests
    {
        private const int DefenderDefence = 100;

        private static readonly SkillInfo Melee = new(
            SkillVnum: 1, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
            Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0, TargetType: 0,
            Element: 0, MpCost: 0, BCards: Array.Empty<BCardDto>());

        private TestWorld World;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.Random.Setup(r => r.NextDouble()).Returns(0.99);
        }

        [TestMethod]
        [DataRow(1, 10)]
        [DataRow(2, 15)]
        [DataRow(3, 22)]
        public void AMonsterAheadOnArmourRaisesItsDefenceAgainstAPlayer(int lead, int extraDefence)
        {
            var player = new CombatStats
            {
                IsPlayer = true, Class = CharacterClassType.Swordsman, Level = 30, Morale = 30, HitRate = 999,
                MinHit = 162, MaxHit = 162, WeaponMinHit = 100, WeaponMaxHit = 100,
            };

            Assert.AreEqual(106, Hit(player, Monster(0)));
            Assert.AreEqual(106 - extraDefence, Hit(player, Monster(lead)));
        }

        [TestMethod]
        [DataRow(1, 10)]
        [DataRow(2, 15)]
        [DataRow(3, 22)]
        public void APlayerAheadOnArmourRaisesTheirDefenceAgainstAMonster(int lead, int extraDefence)
        {
            var monster = new CombatStats { Level = 10, Morale = 10, HitRate = 999, MinHit = 500, MaxHit = 500 };

            Assert.AreEqual(Hit(monster, Player(0)) - extraDefence, Hit(monster, Player(lead)));
        }

        [TestMethod]
        public void AWeaponWeakenedPastItsUpgradesHitsLikeOneWithoutAny()
        {
            var player = new CombatStats { IsPlayer = true, Level = 30, Morale = 30, HitRate = 999, MinHit = 500, MaxHit = 500 };

            Assert.AreEqual(Hit(player, Monster(3)), Hit(player with { MeleeUpgrade = -2 }, Monster(3)));
        }

        private static CombatStats Monster(int defenceUpgrade) => new()
        {
            Level = 1, Morale = 1, Defence = DefenderDefence, DefenceUpgrade = defenceUpgrade,
        };

        private static CombatStats Player(int defenceUpgrade) => new()
        {
            IsPlayer = true, Class = CharacterClassType.Swordsman, Level = 10, Morale = 10,
            Defence = DefenderDefence, DefenceUpgrade = defenceUpgrade,
        };

        private int Hit(CombatStats attacker, CombatStats defender) =>
            World.Create<DamageCalculator>().Calculate(attacker, defender, Melee).Damage;
    }
}
