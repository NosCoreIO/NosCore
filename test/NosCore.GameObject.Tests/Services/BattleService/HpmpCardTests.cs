//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // BCard types 22, 23 and 37: HP and MP changes, once when the card lands or at each interval when
    // ThirdData sets one.
    [TestClass]
    public class HpmpCardTests
    {
        private TestWorld World;
        private ClientSession Session;
        private BuffService Buffs;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.Freeze<Mock<IEquipmentStatsService>>()
                .Setup(e => e.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            Session = await World.CreateSessionAsync();
            Session.Character.Level = 50;
            Session.Character.MaxHp = 1000;
            Session.Character.MaxMp = 1000;
            Session.Character.Hp = 1000;
            Session.Character.Mp = 1000;
            Buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(Buffs);
        }

        private Task HoldAsync(BCardEffect effect, int first, int interval = 0) =>
            Buffs.ApplyAsync(Session.Character, new CardDto { CardId = 1, Duration = 600 },
                [new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = first, ThirdData = interval }], null);

        [TestMethod]
        public async Task ACardRestoresAShareOfTheHpLostWhenItLands()
        {
            Session.Character.Hp = 500;

            await HoldAsync(BCardEffect.HpmpRestoreDecreasedHp, 10);

            Assert.AreEqual(550, Session.Character.Hp);
        }

        [TestMethod]
        public async Task ACardTakesAShareOfTheMpLeftWhenItLands()
        {
            Session.Character.Mp = 800;

            await HoldAsync(BCardEffect.HpmpDecreaseRemainingMp, 50);

            Assert.AreEqual(400, Session.Character.Mp);
        }

        [TestMethod]
        public async Task AFlatHpAndMpRestoreLandsOnce()
        {
            Session.Character.Hp = 100;
            Session.Character.Mp = 100;
            await Buffs.ApplyAsync(Session.Character, new CardDto { CardId = 1, Duration = 600 },
                [
                    new BCardDto { Type = BCardEffect.HealingBurningAndCastingRestoreHp.Type(), SubType = BCardEffect.HealingBurningAndCastingRestoreHp.SubType(), FirstData = 300 },
                    new BCardDto { Type = BCardEffect.HealingBurningAndCastingRestoreMp.Type(), SubType = BCardEffect.HealingBurningAndCastingRestoreMp.SubType(), FirstData = 200 },
                ], null);

            Assert.AreEqual(400, Session.Character.Hp);
            Assert.AreEqual(300, Session.Character.Mp);

            World.Clock.Advance(Duration.FromSeconds(10));
            await Buffs.TickAsync(Session.Character);

            Assert.AreEqual(400, Session.Character.Hp);
            Assert.AreEqual(300, Session.Character.Mp);
        }

        [TestMethod]
        public async Task AFlatHpAndMpLossLandsOnce()
        {
            await Buffs.ApplyAsync(Session.Character, new CardDto { CardId = 1, Duration = 600 },
                [
                    new BCardDto { Type = BCardEffect.HealingBurningAndCastingDecreaseHp.Type(), SubType = BCardEffect.HealingBurningAndCastingDecreaseHp.SubType(), FirstData = 300 },
                    new BCardDto { Type = BCardEffect.HealingBurningAndCastingDecreaseMp.Type(), SubType = BCardEffect.HealingBurningAndCastingDecreaseMp.SubType(), FirstData = 200 },
                ], null);

            Assert.AreEqual(700, Session.Character.Hp);
            Assert.AreEqual(800, Session.Character.Mp);
        }

        [TestMethod]
        public async Task ASupportSkillsHealScalesWithItsCastersLevel()
        {
            var healer = (await World.CreateSessionAsync()).Character;
            healer.Level = 2;
            Session.Character.Hp = 100;

            await Buffs.ChangeBarsBySkillAsync(Session.Character, healer,
                [new BCardDto { Type = BCardEffect.HealingBurningAndCastingRestoreHp.Type(), SubType = BCardEffect.HealingBurningAndCastingRestoreHp.SubType(), FirstData = 20, IsLevelScaled = true }],
                onCaster: false);

            Assert.AreEqual(140, Session.Character.Hp);
        }

        [TestMethod]
        [DataRow(BCardEffect.SummonAndRecoverHpRegenerateFromCasterMaxHp, false, 300)]
        [DataRow(BCardEffect.SummonAndRecoverHpRegenerateFromCasterMaxHp, true, 200)]
        [DataRow(BCardEffect.SummonAndRecoverHpRegenerateFromCasterMaxHpNotCaster, false, 300)]
        [DataRow(BCardEffect.SummonAndRecoverHpRegenerateFromCasterMaxHpNotCaster, true, 100)]
        public async Task AHealByTheCastersMaxHpIgnoresTheRecipientsOwn(BCardEffect effect, bool onSelf, int hp)
        {
            var healer = (await World.CreateSessionAsync()).Character;
            healer.MaxHp = 2000;
            Session.Character.Hp = 100;

            await Buffs.ChangeBarsBySkillAsync(Session.Character, onSelf ? Session.Character : healer,
                [new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = 10 }], onCaster: false);

            Assert.AreEqual(hp, Session.Character.Hp);
        }

        [TestMethod]
        public async Task ASupportSkillsLineForItsCasterLeavesItsRecipientAlone()
        {
            Session.Character.Hp = 100;

            await Buffs.ChangeBarsBySkillAsync(Session.Character, Session.Character,
                [new BCardDto { Type = BCardEffect.HealingBurningAndCastingRestoreHp.Type(), SubType = BCardEffect.HealingBurningAndCastingRestoreHp.SubType(), FirstData = 300, AppliesToCaster = true }],
                onCaster: false);

            Assert.AreEqual(100, Session.Character.Hp);
        }

        [TestMethod]
        public async Task AShareOfMaxHpRecoveredLandsOnce()
        {
            Session.Character.Hp = 100;

            await HoldAsync(BCardEffect.RecoveryAndDamagePercentHpRecovered, 7);

            Assert.AreEqual(170, Session.Character.Hp);
        }

        [TestMethod]
        [DataRow(76)]
        [DataRow(97)]
        public async Task ADividedShareOfMaxHpIsTheSameAtEveryLevel(int level)
        {
            Session.Character.Level = (byte)level;
            Session.Character.Hp = 100;

            await Buffs.ApplyAsync(Session.Character, new CardDto { CardId = 1, Duration = 600 },
                [new BCardDto
                {
                    Type = BCardEffect.RecoveryAndDamagePercentHpRecovered.Type(),
                    SubType = BCardEffect.RecoveryAndDamagePercentHpRecovered.SubType(),
                    FirstData = 5, IsLevelScaled = true, IsLevelDivided = true,
                }], null);

            Assert.AreEqual(300, Session.Character.Hp);
        }

        [TestMethod]
        public async Task AShareOfMaxMpReducedLandsOnce()
        {
            await HoldAsync(BCardEffect.RecoveryAndDamagePercentMpReduced, 10);

            Assert.AreEqual(900, Session.Character.Mp);
        }

        [TestMethod]
        public async Task AShareOfMaxHpReducedLandsOnce()
        {
            await HoldAsync(BCardEffect.RecoveryAndDamagePercentHpReduced, 10);

            Assert.AreEqual(900, Session.Character.Hp);
        }

        [TestMethod]
        public async Task AShareOfMaxMpRecoveredLandsOnce()
        {
            Session.Character.Mp = 100;

            await HoldAsync(BCardEffect.RecoveryAndDamagePercentMpRecovered, 7);

            Assert.AreEqual(170, Session.Character.Mp);
        }

        [TestMethod]
        public async Task ACardTakesAShareOfTheHpLeftWhenItLands()
        {
            Session.Character.Hp = 800;

            await HoldAsync(BCardEffect.HpmpDecreaseRemainingHp, 25);

            Assert.AreEqual(600, Session.Character.Hp);
        }

        [TestMethod]
        public async Task ACardRestoresAShareOfTheMpLostWhenItLands()
        {
            Session.Character.Mp = 500;

            await HoldAsync(BCardEffect.HpmpRestoreDecreasedMp, 10);

            Assert.AreEqual(550, Session.Character.Mp);
        }

        [TestMethod]
        public async Task EmptyingTheMpIsAnnouncedOnce()
        {
            var events = World.Freeze<Mock<IGameEventDispatcher>>();
            Buffs = World.Create<BuffService>();
            Session.Character.Mp = 100;

            await HoldAsync(BCardEffect.HpmpMpReduced, 500);

            Assert.AreEqual(0, Session.Character.Mp);
            events.Verify(e => e.RaiseAsync(It.IsAny<MpDepletedEvent>()), Times.Once);
        }

        [TestMethod]
        public async Task AFlatHpLossNeverTakesTheLastPoint()
        {
            Session.Character.Hp = 5;

            await HoldAsync(BCardEffect.HpmpHpReduced, 100);

            Assert.AreEqual(1, Session.Character.Hp);
        }

        [TestMethod]
        public async Task ALineWithAnIntervalActsAtEachIntervalAndNotWhenItLands()
        {
            await HoldAsync(BCardEffect.HpmpDecreaseRemainingHp, 10, 2);

            Assert.AreEqual(1000, Session.Character.Hp);

            World.Clock.Advance(Duration.FromSeconds(4));
            await Buffs.TickAsync(Session.Character);

            Assert.IsTrue(Session.Character.Hp < 1000);
        }

        [TestMethod]
        public async Task ABlockedGainDoesNotHideALossOnTheSameCard()
        {
            Session.Character.Hp = 500;
            await Buffs.ApplyAsync(Session.Character, new CardDto { CardId = 2, Duration = 600 },
                [new BCardDto
                {
                    Type = BCardEffect.TimeCircleSkillsDisableHpRecovery.Type(),
                    SubType = BCardEffect.TimeCircleSkillsDisableHpRecovery.SubType(),
                }], null);

            await Buffs.ApplyAsync(Session.Character, new CardDto { CardId = 1, Duration = 600 },
                [
                    new BCardDto { Type = BCardEffect.HpmpHpRestored.Type(), SubType = BCardEffect.HpmpHpRestored.SubType(), FirstData = 100 },
                    new BCardDto { Type = BCardEffect.HpmpHpReduced.Type(), SubType = BCardEffect.HpmpHpReduced.SubType(), FirstData = 50 },
                ], null);

            Assert.AreEqual(450, Session.Character.Hp);
        }

        [TestMethod]
        public async Task OverdueIntervalsOfAShareLeftCompound()
        {
            await HoldAsync(BCardEffect.HpmpDecreaseRemainingHp, 10, 2);

            World.Clock.Advance(Duration.FromSeconds(12));
            await Buffs.TickAsync(Session.Character);

            Assert.AreEqual(729, Session.Character.Hp);
        }
    
        [TestMethod]
        public async Task ARegenerationCardRestoresAShareOfMaxHpWithAFloorAtEachInterval()
        {
            Session.Character.Hp = 100;
            Session.Character.Mp = 100;
            await Buffs.ApplyAsync(Session.Character, new CardDto { CardId = 1, Duration = 600 },
                [
                    new BCardDto { Type = BCardEffect.TeamArenaBuffRestoreHpPercent.Type(), SubType = BCardEffect.TeamArenaBuffRestoreHpPercent.SubType(), FirstData = 3, SecondData = 10, ThirdData = 3 },
                    new BCardDto { Type = BCardEffect.TeamArenaBuffRestoreMpPercent.Type(), SubType = BCardEffect.TeamArenaBuffRestoreMpPercent.SubType(), FirstData = 3, SecondData = 100, ThirdData = 3 },
                ], null);

            World.Clock.Advance(Duration.FromSeconds(6));
            await Buffs.TickAsync(Session.Character);

            Assert.AreEqual(130, Session.Character.Hp);
            Assert.AreEqual(200, Session.Character.Mp);
        }

        [TestMethod]
        public async Task ABloodDrainTakesItsLevelScaledAmountAndTheCasterGainsItsShare()
        {
            var caster = (await World.CreateSessionAsync()).Character;
            caster.Level = 50;
            caster.MaxHp = 1000;
            caster.Hp = 500;
            var drain = BCardEffect.RecoveryAndDamagePercentEnemyHpDrained;

            await Buffs.ApplyAsync(Session.Character, new CardDto { CardId = 1, Duration = 20 },
                [new BCardDto { Type = drain.Type(), SubType = drain.SubType(), FirstData = 2, SecondData = 50, IsLevelScaled = true }], caster);

            Assert.AreEqual(900, Session.Character.Hp);
            Assert.AreEqual(550, caster.Hp);
        }

        [TestMethod]
        public async Task PurityHealsAShareOfTheMaxHpPerDebuffUpToItsCap()
        {
            Session.Character.Hp = 500;
            foreach (short card in new short[] { 2, 3, 4 })
            {
                await Buffs.ApplyAsync(Session.Character, new CardDto { CardId = card, Duration = 600, BuffType = BuffType.Bad }, [], null);
            }

            var purity = BCardEffect.RecoveryAndDamagePercentHpPerDebuffStackIncreased;
            await Buffs.ApplyAsync(Session.Character, new CardDto { CardId = 1, Duration = 600 },
                [new BCardDto { Type = purity.Type(), SubType = purity.SubType(), FirstData = 1, SecondData = 2, ThirdData = 2 }], null);
            World.Clock.Advance(Duration.FromSeconds(4));
            await Buffs.TickAsync(Session.Character);

            Assert.AreEqual(520, Session.Character.Hp);
        }

        [TestMethod]
        [DataRow(2, 3400)]
        [DataRow(10, 1600)]
        public async Task ThirdDegreeBurnsTakeHpForEachBuffUpToTheirCap(int buffs, int expected)
        {
            Session.Character.MaxHp = 4000;
            Session.Character.Hp = 4000;
            for (short card = 2; card < buffs + 2; card++)
            {
                await Buffs.ApplyAsync(Session.Character, new CardDto { CardId = card, Duration = 600, BuffType = BuffType.Good }, [], null);
            }

            var burns = BCardEffect.HideBarrelSkillHpPerBuffStackReduced;
            await Buffs.ApplyAsync(Session.Character, new CardDto { CardId = 1, Duration = 600, BuffType = BuffType.Bad },
                [new BCardDto { Type = burns.Type(), SubType = burns.SubType(), FirstData = 300, SecondData = 2400, ThirdData = 1 }], null);
            World.Clock.Advance(Duration.FromSeconds(2));
            await Buffs.TickAsync(Session.Character);

            Assert.AreEqual(expected, Session.Character.Hp);
        }

        [TestMethod]
        [DataRow(100, 1000, 990)]
        [DataRow(5000, 1000, 950)]
        [DataRow(5000, 20, 1)]
        public async Task ACardThatStoresDamageTakesItsShareAsItRunsOut(int damage, int hp, int expected)
        {
            Session.Character.MaxHp = 1000;
            Session.Character.Hp = hp;
            var stored = BCardEffect.StoredDamageTakenAppliedOnExpiry;
            await Buffs.ApplyAsync(Session.Character, new CardDto { CardId = 1, Duration = 100, BuffType = BuffType.Bad },
                [new BCardDto { Type = stored.Type(), SubType = stored.SubType(), FirstData = 10, SecondData = 5 }], null);

            await Buffs.CountHitTakenAsync(Session.Character, damage);
            Assert.AreEqual(hp, Session.Character.Hp);
            World.Clock.Advance(Duration.FromSeconds(10));
            await Buffs.TickAsync(Session.Character);

            Assert.AreEqual(expected, Session.Character.Hp);
        }
    }
}
