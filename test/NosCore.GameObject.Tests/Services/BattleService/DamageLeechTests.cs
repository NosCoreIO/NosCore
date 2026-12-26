//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class DamageLeechTests
    {
        private TestWorld World;
        private IAliveEntity Attacker;
        private IAliveEntity Target;
        private List<BuffInstance> Buffs;
        private Mock<IBuffService> BuffService;
        private int Roll;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Attacker = (await World.CreateSessionAsync()).Character;
            Target = (await World.CreateSessionAsync()).Character;
            Roll = 0;
            World.Freeze<Mock<IRandomProvider>>().Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns(() => Roll);
            Buffs = new List<BuffInstance>();
            BuffService = World.Freeze<Mock<IBuffService>>();
            BuffService.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(Buffs);
            World.Freeze<Mock<IEquipmentStatsService>>().Setup(g => g.Resolve(It.IsAny<IAliveEntity>()))
                .Returns(EquipmentStats.None);
        }

        private void Under(BCardEffect effect, int percent) =>
            Buffs.Add(new BuffInstance(1, BuffType.Good, null, Instant.MinValue, Instant.MaxValue,
                new[] { new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = percent } }));

        private Task HitFor(int damage) => World.Create<DamageLeechService>().ApplyAsync(Attacker, damage);

        private static BCardDto Card(BCardEffect effect, int first, int second = 0, bool levelScaled = false) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second, IsLevelScaled = levelScaled };

        private Task DrainWith(params BCardDto[] skillCards) =>
            World.Create<DamageLeechService>().DrainAsync(Attacker, Target, skillCards);

        [TestMethod]
        public async Task TheShareOfDamageHealedGrowsWithTheMissingHp()
        {
            Attacker.Hp = Attacker.MaxHp * 60 / 100;
            var before = Attacker.Hp;
            var missingPercent = (Attacker.MaxHp - before) * 100 / Attacker.MaxHp;
            Under(BCardEffect.SummonedMonsterAttackHpFromDamageByMissingHp, 4);

            await HitFor(100);

            Assert.AreEqual(before + 100 * missingPercent / 4 / 100, Attacker.Hp);
        }

        [TestMethod]
        public async Task ABearerWhoCannotRecoverHpHealsNothingFromItsHits()
        {
            Attacker.Hp = Attacker.MaxHp * 60 / 100;
            var before = Attacker.Hp;
            Under(BCardEffect.SummonedMonsterAttackHpFromDamageByMissingHp, 4);
            BuffService.Setup(b => b.HasEffect(Attacker, BCardEffect.TimeCircleSkillsDisableHpRecovery)).Returns(true);

            await HitFor(100);

            Assert.AreEqual(before, Attacker.Hp);
        }

        [TestMethod]
        [DataRow(29, 20)]
        [DataRow(30, 0)]
        public async Task ColossalGaleSometimesCostsItsBearerAShareOfTheDamageDealt(int roll, int lost)
        {
            Attacker.Hp = Attacker.MaxHp;
            Roll = roll;
            Buffs.Add(new BuffInstance(2130, BuffType.Bad, null, Instant.MinValue, Instant.MaxValue,
                new[] { Card(BCardEffect.AngerSkillReduceEnemyHpByDamageChance, 2, 30) }));

            await HitFor(1000);

            Assert.AreEqual(Attacker.MaxHp - lost, Attacker.Hp);
        }

        [TestMethod]
        public async Task EachHitTakenRestoresAShareOfTheMaximumUpToItsCount()
        {
            var recovery = new BuffInstance(1457, BuffType.Good, null, Instant.MinValue, Instant.MaxValue,
                new[] { Card(BCardEffect.DamageHpPerAttackReceived, 10, 2) });
            Target.BuffState().NotNull()[1457] = recovery;
            Buffs.Add(recovery);
            Target.Hp = 100;
            var share = Target.MaxHp / 10;
            var receive = World.Create<DamageLeechService>();

            await receive.ReceiveAsync(Target, 50);
            await receive.ReceiveAsync(Target, 50);
            await receive.ReceiveAsync(Target, 50);

            Assert.AreEqual(100 + 2 * share, Target.Hp);
        }

        [TestMethod]
        [DataRow(1, 9, 3)]
        [DataRow(1, 10, 0)]
        [DataRow(0, 0, 0)]
        public async Task ASetRestoresAShareOfTheMaximumOnAHitWorthEnough(int hitPercent, int roll, int restoredPercent)
        {
            World.Freeze<Mock<IEquipmentStatsService>>().Setup(g => g.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None with
            {
                Sets = [new EquipmentSetDto { RecoveryChance = 10, RecoveryPercent = 3, RecoveryMinDamagePercent = 1 }],
            });
            Roll = roll;
            Target.Hp = Target.MaxHp / 2;
            var before = Target.Hp;

            await World.Create<DamageLeechService>().ReceiveAsync(Target, hitPercent == 0 ? 1 : (Target.MaxHp * hitPercent + 99) / 100);

            Assert.AreEqual(before + Target.MaxHp * restoredPercent / 100, Target.Hp);
        }

        [TestMethod]
        public async Task ADodgeHealsBySharesOfTheMissingHpAndAFlatAmount()
        {
            Target.Hp = Target.MaxHp / 2;
            var before = Target.Hp;
            var missing = Target.MaxHp - before;
            Under(BCardEffect.HpFromMissingHpOnDodge, 10);
            Under(BCardEffect.RecoveryHpOnDodge, 15);

            await World.Create<DamageLeechService>().DodgedAsync(Target);

            Assert.AreEqual(before + missing * 10 / 100 + 15, Target.Hp);
        }

        [TestMethod]
        public async Task ADodgeHealsFromACardOnTheEquipment()
        {
            Target.Hp = Target.MaxHp / 2;
            var before = Target.Hp;
            World.Freeze<Mock<IEquipmentStatsService>>().Setup(g => g.Resolve(It.IsAny<IAliveEntity>()))
                .Returns(EquipmentStats.None with { BCards = new[] { Card(BCardEffect.RecoveryHpOnDodge, 15) } });

            await World.Create<DamageLeechService>().DodgedAsync(Target);

            Assert.AreEqual(before + 15, Target.Hp);
        }

        [TestMethod]
        public async Task ADodgeHealStopsAtMaximumHp()
        {
            Target.Hp = Target.MaxHp - 5;
            Under(BCardEffect.RecoveryHpOnDodge, 15);

            await World.Create<DamageLeechService>().DodgedAsync(Target);

            Assert.AreEqual(Target.MaxHp, Target.Hp);
        }

        [TestMethod]
        public async Task AGiantismHealsTheAttackerByAShareOfTheDamage()
        {
            Attacker.Hp = Attacker.MaxHp / 2;
            var before = Attacker.Hp;
            Under(BCardEffect.ReflectionHpIncreased, 20);

            await HitFor(100);

            Assert.AreEqual(before + 20, Attacker.Hp);
        }

        [TestMethod]
        public async Task TheHealStopsAtMaximumHp()
        {
            Attacker.Hp = Attacker.MaxHp - 1;
            Under(BCardEffect.ReflectionHpIncreased, 20);

            await HitFor(100);

            Assert.AreEqual(Attacker.MaxHp, Attacker.Hp);
        }

        [TestMethod]
        public async Task AHealIsCappedAtATenthOfMaximumHpPerHit()
        {
            Attacker.Hp = 1;
            Under(BCardEffect.ReflectionHpIncreased, 100);

            await HitFor(Attacker.MaxHp);

            Assert.AreEqual(1 + Attacker.MaxHp / 10, Attacker.Hp);
        }

        [TestMethod]
        public async Task ACurseCostsTheAttackerAShareOfTheDamage()
        {
            Attacker.Hp = Attacker.MaxHp;
            Under(BCardEffect.ReflectionHpDecreased, 10);

            await HitFor(100);

            Assert.AreEqual(Attacker.MaxHp - 10, Attacker.Hp);
        }

        [TestMethod]
        public async Task TheLossNeverExceedsHalfOfMaximumHpNorKills()
        {
            Attacker.Hp = Attacker.MaxHp;
            Under(BCardEffect.ReflectionHpDecreased, 100);

            await HitFor(Attacker.MaxHp * 10);

            Assert.AreEqual(Attacker.MaxHp - Attacker.MaxHp / 2, Attacker.Hp);

            await HitFor(Attacker.MaxHp * 10);

            Assert.AreEqual(1, Attacker.Hp);
        }

        [TestMethod]
        public async Task WithoutTheseCardsNothingChanges()
        {
            Attacker.Hp = Attacker.MaxHp / 2;
            var before = Attacker.Hp;

            await HitFor(100);

            Assert.AreEqual(before, Attacker.Hp);
        }

        [TestMethod]
        public async Task ALuckyLeechMovesHpFromTheTargetToTheAttacker()
        {
            Attacker.Hp = Attacker.MaxHp / 2;
            var attackerBefore = Attacker.Hp;
            var targetBefore = Target.Hp;

            await DrainWith(Card(BCardEffect.DrainAndStealLeechEnemyHp, 50, 30));

            Assert.AreEqual(targetBefore - 30, Target.Hp);
            Assert.AreEqual(attackerBefore + 30, Attacker.Hp);
        }

        [TestMethod]
        public async Task ALeechMarkedPerLevelGrowsWithTheAttacker()
        {
            Attacker.Hp = 1;
            Attacker.Level = 20;
            Target.Hp = 200;
            var card = Card(BCardEffect.DrainAndStealLeechEnemyHp, 50, 5);
            card.IsSecondLevelScaled = true;

            await DrainWith(card);

            Assert.AreEqual(100, Target.Hp);
            Assert.AreEqual(101, Attacker.Hp);
        }

        [TestMethod]
        public async Task AFailedLeechRollTakesNothing()
        {
            Attacker.Hp = Attacker.MaxHp / 2;
            var attackerBefore = Attacker.Hp;
            var targetBefore = Target.Hp;
            Roll = 50;

            await DrainWith(Card(BCardEffect.DrainAndStealLeechEnemyHp, 50, 30));

            Assert.AreEqual(targetBefore, Target.Hp);
            Assert.AreEqual(attackerBefore, Attacker.Hp);
        }

        [TestMethod]
        public async Task ALeechShowsItsNumberOverThePlayerAndGlowsOnTheThief()
        {
            var map = Target.MapInstance;
            map.LastPackets.Clear();

            await DrainWith(Card(BCardEffect.DrainAndStealLeechEnemyHp, 100, 30));

            PacketAssert.AreEqual(new DmPacket
            {
                VisualType = VisualType.Player,
                VisualId = Target.VisualId,
                Damages = 30,
                DamageType = DamagePacketType.Damage
            }, map.LastPackets.OfType<DmPacket>().Single());
            PacketAssert.AreEqual(new EffectPacket { EffectType = VisualType.Player, VisualEntityId = Attacker.VisualId, Id = 18 },
                map.LastPackets.OfType<EffectPacket>().Single());
        }

        [TestMethod]
        public async Task ALeechOfAMonstersHpShowsOnlyTheNumber()
        {
            var map = Attacker.MapInstance;
            Target = World.SpawnMonster(map: map);
            map.LastPackets.Clear();

            await DrainWith(Card(BCardEffect.DrainAndStealLeechEnemyHp, 100, 30));

            Assert.AreEqual(30, map.LastPackets.OfType<DmPacket>().Single().Damages);
            Assert.IsFalse(map.LastPackets.OfType<EffectPacket>().Any());
        }

        [TestMethod]
        public async Task ALeechNeverKillsTheTarget()
        {
            Target.Hp = 10;

            await DrainWith(Card(BCardEffect.DrainAndStealLeechEnemyHp, 100, 2500));

            Assert.AreEqual(1, Target.Hp);
        }

        [TestMethod]
        public async Task AnMpLeechTakesNoMoreThanTheTargetHas()
        {
            Attacker.Mp = 0;
            Target.Mp = 5;

            await DrainWith(Card(BCardEffect.DrainAndStealLeechEnemyMp, 100, 200));

            Assert.AreEqual(0, Target.Mp);
            Assert.AreEqual(5, Attacker.Mp);
        }

        [TestMethod]
        public async Task ATargetWhoseMpCannotBeLostKeepsIt()
        {
            Attacker.Mp = 0;
            Target.Mp = 100;
            BuffService.Setup(b => b.HasEffect(Target, BCardEffect.TimeCircleSkillsDisableMpConsumption)).Returns(true);

            await DrainWith(Card(BCardEffect.DrainAndStealLeechEnemyMp, 100, 20),
                Card(BCardEffect.ReflectionRemainingMpLostChance, 100, 50));

            Assert.AreEqual(100, Target.Mp);
            Assert.AreEqual(0, Attacker.Mp);
        }

        [TestMethod]
        public async Task ConvertingTakesHpFromTheTargetAsMpScaledByLevel()
        {
            Attacker.Mp = 0;
            var targetBefore = Target.Hp;

            await DrainWith(Card(BCardEffect.DrainAndStealConvertEnemyHptoMp, 8, levelScaled: true));

            var amount = 8 * Attacker.Level;
            Assert.AreEqual(targetBefore - amount, Target.Hp);
            Assert.AreEqual(amount, Attacker.Mp);
        }

        [TestMethod]
        public async Task ALeechOnAnActiveBuffAppliesToo()
        {
            Attacker.Hp = Attacker.MaxHp / 2;
            var attackerBefore = Attacker.Hp;
            Buffs.Add(new BuffInstance(1, BuffType.Good, null, Instant.MinValue, Instant.MaxValue,
                new[] { Card(BCardEffect.DrainAndStealLeechEnemyHp, 100, 40) }));

            await DrainWith();

            Assert.AreEqual(attackerBefore + 40, Attacker.Hp);
        }

        private void Holding(BCardDto card) =>
            Buffs.Add(new BuffInstance(1, BuffType.Good, null, Instant.MinValue, Instant.MaxValue, new[] { card }));

        [TestMethod]
        public async Task PowerOfHealingRestoresAShareOfTheDamageDealt()
        {
            Attacker.Hp = Attacker.MaxHp / 2;
            var before = Attacker.Hp;
            Holding(Card(BCardEffect.QuestRestoreHpFromDamage, 10, 1000));

            await HitFor(200);

            Assert.AreEqual(before + 20, Attacker.Hp);
        }

        [TestMethod]
        public async Task TheRestoredHpStopsAtTheCapPerAttack()
        {
            Attacker.Hp = 1;
            Holding(Card(BCardEffect.QuestRestoreHpFromDamage, 50, 30));

            await HitFor(1000);

            Assert.AreEqual(31, Attacker.Hp);
        }

        [TestMethod]
        public async Task AnMpShareOfTheDamageDealtRestoresMp()
        {
            Attacker.Mp = 0;
            Holding(Card(BCardEffect.QuestRestoreMpFromDamage, 4, 1000));

            await HitFor(500);

            Assert.AreEqual(20, Attacker.Mp);
        }

        [TestMethod]
        public async Task PowerOfConversionRestoresAShareOfTheDamageTaken()
        {
            Target.Hp = Target.MaxHp / 2;
            var before = Target.Hp;
            Holding(Card(BCardEffect.LordHatusRestoreHpFromDamageTaken, 20, 1000));

            await World.Create<DamageLeechService>().ReceiveAsync(Target, 300);

            Assert.AreEqual(before + 60, Target.Hp);
        }

        [TestMethod]
        public async Task DamageTakenRestoresMpUpToTheCap()
        {
            Target.Mp = 0;
            Holding(Card(BCardEffect.LordHatusRestoreMpFromDamageTaken, 50, 25));

            await World.Create<DamageLeechService>().ReceiveAsync(Target, 300);

            Assert.AreEqual(25, Target.Mp);
        }

        [TestMethod]
        public async Task AShareOfTheDamageDealtFillsTheAttackersMp()
        {
            Attacker.Mp = 0;
            Under(BCardEffect.ReflectionMpIncreased, 20);

            await HitFor(20);

            Assert.AreEqual(4, Attacker.Mp);
        }

        [TestMethod]
        public async Task AnMpGainIsCappedAtATenthOfMaximumMpPerHit()
        {
            Attacker.Mp = 0;
            Under(BCardEffect.ReflectionMpIncreased, 100);

            await HitFor(Attacker.MaxMp);

            Assert.AreEqual(Attacker.MaxMp / 10, Attacker.Mp);
        }

        [TestMethod]
        public async Task ADeadAttackerLeechesNothing()
        {
            Attacker.Hp = 10;
            ((NosCore.GameObject.Ecs.PlayerComponentBundle)Attacker).IsAlive = false;
            Under(BCardEffect.ReflectionHpIncreased, 50);

            await HitFor(100);

            Assert.AreEqual(10, Attacker.Hp);
        }

        [TestMethod]
        public async Task ABlowThatDealtNothingLeechesNothing()
        {
            Attacker.Hp = 10;
            Under(BCardEffect.ReflectionHpIncreased, 50);

            await HitFor(0);

            Assert.AreEqual(10, Attacker.Hp);
        }

        [TestMethod]
        public async Task AnMpCurseCostsTheAttackerAShareOfTheDamageDownToNothing()
        {
            Attacker.Mp = 30;
            Under(BCardEffect.ReflectionMpDecreased, 50);

            await HitFor(40);
            Assert.AreEqual(10, Attacker.Mp);

            await HitFor(40);
            Assert.AreEqual(0, Attacker.Mp);
        }

        [TestMethod]
        public async Task TakingNoDamageSpendsNoneOfTheHitsABuffRewards()
        {
            var recovery = new BuffInstance(1457, BuffType.Good, null, Instant.MinValue, Instant.MaxValue,
                new[] { Card(BCardEffect.DamageHpPerAttackReceived, 10, 1) });
            Target.BuffState().NotNull()[1457] = recovery;
            Buffs.Add(recovery);
            Target.Hp = 100;
            var receive = World.Create<DamageLeechService>();

            await receive.ReceiveAsync(Target, 0);
            Assert.AreEqual(100, Target.Hp);

            await receive.ReceiveAsync(Target, 50);
            Assert.AreEqual(100 + Target.MaxHp / 10, Target.Hp);
        }

        [TestMethod]
        public async Task ARecoveryBuffThatExpiredRestoresNothing()
        {
            var recovery = new BuffInstance(1457, BuffType.Good, null, Instant.MinValue, Instant.MaxValue,
                new[] { Card(BCardEffect.DamageHpPerAttackReceived, 10, 3) });
            Target.BuffState().NotNull()[1457] = recovery;
            Target.Hp = 100;

            await World.Create<DamageLeechService>().ReceiveAsync(Target, 50);

            Assert.AreEqual(100, Target.Hp);
        }

        [TestMethod]
        public async Task ADodgeAtFullHpHealsNothing()
        {
            Target.Hp = Target.MaxHp;
            Under(BCardEffect.RecoveryHpOnDodge, 50);

            await World.Create<DamageLeechService>().DodgedAsync(Target);

            Assert.AreEqual(Target.MaxHp, Target.Hp);
        }

        [TestMethod]
        public async Task NothingIsDrainedFromADeadTarget()
        {
            Attacker.Hp = 10;
            Target.Hp = 0;
            ((NosCore.GameObject.Ecs.PlayerComponentBundle)Target).IsAlive = false;
            Roll = 0;

            await DrainWith(Card(BCardEffect.DrainAndStealLeechEnemyHp, 100, 50));

            Assert.AreEqual(10, Attacker.Hp);
        }

        [TestMethod]
        public async Task EmptyingTheTargetsManaRaisesItsDepletion()
        {
            var events = World.Freeze<Mock<NosCore.GameObject.Messaging.IGameEventDispatcher>>();
            Target.Mp = 20;
            Roll = 0;

            await DrainWith(Card(BCardEffect.DrainAndStealLeechEnemyMp, 100, 50));

            Assert.AreEqual(0, Target.Mp);
            events.Verify(e => e.RaiseAsync(It.Is<NosCore.GameObject.Messaging.Events.MpDepletedEvent>(m => m.Target == Target)), Times.Once);
        }

        [TestMethod]
        public async Task ATargetAlreadyOutOfManaIsNotDepletedAgain()
        {
            var events = World.Freeze<Mock<NosCore.GameObject.Messaging.IGameEventDispatcher>>();
            Target.Mp = 0;
            Target.Hp = 100;
            Roll = 0;

            await DrainWith(Card(BCardEffect.DrainAndStealLeechEnemyHp, 100, 10), Card(BCardEffect.DrainAndStealLeechEnemyMp, 100, 50));

            Assert.AreEqual(90, Target.Hp);
            events.Verify(e => e.RaiseAsync(It.IsAny<NosCore.GameObject.Messaging.Events.MpDepletedEvent>()), Times.Never);
        }
    }
}
