//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Algorithm.RecoveryRateService;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.Shared.Enumerations;
using Arch.Core;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Systems;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class RegenerationServiceTests
    {
        private TestWorld World;
        private ClientSession Session;
        private RegenerationService Regeneration;
        private Mock<IEquipmentStatsService> Equipment;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.Inject<IRecoveryRateService>(new RecoveryRateService());
            Equipment = World.Freeze<Mock<IEquipmentStatsService>>();
            Equipment.Setup(e => e.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            World.Freeze<Mock<IBuffService>>()
                .Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(new List<BuffInstance>());
            Regeneration = World.Create<RegenerationService>();
            Session = await World.CreateSessionAsync();
            Session.Character.Level = 50;
            Session.Character.Hp = 1;
            Session.Character.IsSitting = false;
        }

        private Task TickAsync() =>
            Session.Character.MapInstance.Executor.RunAsync(async () =>
            {
                var due = new List<Entity>();
                new RegenerationSystem().FindDue(Session.Character.MapInstance.EcsWorld, World.Clock.GetCurrentInstant(), due);
                foreach (var entity in due)
                {
                    await Regeneration.RegenerateAsync(new PlayerComponentBundle(entity, Session.Character.MapInstance.EcsWorld));
                }
            });

        private async Task TickAfterAsync(int seconds)
        {
            World.Clock.Advance(Duration.FromSeconds(seconds));
            await TickAsync();
        }

        [TestMethod]
        public async Task TheFirstTickOnlyStartsTheInterval()
        {
            await TickAsync();

            Assert.AreEqual(1, Session.Character.Hp);
        }

        [TestMethod]
        public async Task AStandingPlayerRegeneratesOnceTheIntervalHasPassed()
        {
            await TickAsync();
            await TickAfterAsync(2);

            Assert.IsTrue(Session.Character.Hp > 1);
        }

        [TestMethod]
        public async Task AHitHoldsStandingRegenerationForFourSeconds()
        {
            await TickAsync();
            Regeneration.NotifyDamaged(Session.Character);
            await TickAfterAsync(3);

            Assert.AreEqual(1, Session.Character.Hp);

            await TickAfterAsync(2);

            Assert.IsTrue(Session.Character.Hp > 1);
        }

        [TestMethod]
        public async Task ArmourShellsAddTheirRestingRecoveryOnlyWhileSitting()
        {
            var sittingWithout = await HpAfterOneTickAsync(sitting: true, resting: 0);
            var sittingWith = await HpAfterOneTickAsync(sitting: true, resting: 200);
            var standingWith = await HpAfterOneTickAsync(sitting: false, resting: 200);
            var standingWithout = await HpAfterOneTickAsync(sitting: false, resting: 0);

            Assert.AreEqual(200, sittingWith - sittingWithout);
            Assert.AreEqual(standingWithout, standingWith);
        }

        [TestMethod]
        [DataRow(true, false, 50)]
        [DataRow(false, false, 15)]
        [DataRow(false, true, 25)]
        public async Task ARecoverySkillCountsOnlyInPartWhileStanding(bool sitting, bool naturalHealing, int expected)
        {
            var recovery = new BCardDto
            {
                Type = BCardEffect.RecoveryHpRecoveryIncreased.Type(),
                SubType = BCardEffect.RecoveryHpRecoveryIncreased.SubType(),
                FirstData = 20,
            };
            World.Freeze<Mock<IBuffService>>().Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(new List<BuffInstance>
            {
                new(1, BuffType.Good, null, Instant.MinValue, Instant.MaxValue, [recovery]),
            });
            if (naturalHealing)
            {
                Session.Character.Skills[60] = new CharacterSkill
                {
                    SkillVNum = 60, Skill = new SkillDto { SkillVNum = 60, SkillType = 0, CastId = 10 },
                };
            }

            Assert.AreEqual(1 + expected, await HpAfterOneTickAsync(sitting, resting: 0));
        }

        private async Task<int> HpAfterOneTickAsync(bool sitting, int resting)
        {
            Equipment.Setup(e => e.Resolve(It.IsAny<IAliveEntity>()))
                .Returns(EquipmentStats.None with { RestingHpRecovery = resting });
            Session.Character.MaxHp = 100_000;
            Session.Character.Hp = 1;
            Session.Character.IsSitting = sitting;
            await Session.Character.MapInstance.Executor.RunAsync(() => Regeneration.RegenerateAsync(Session.Character));
            return Session.Character.Hp;
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task ManaComesBackOnEverySecondTick(bool sitting)
        {
            Session.Character.MaxMp = 100_000;
            Session.Character.Mp = 1;
            Session.Character.IsSitting = sitting;
            await TickAsync();
            await TickAfterAsync(2);
            var afterFirst = Session.Character.Mp;
            await TickAfterAsync(2);
            var afterSecond = Session.Character.Mp;
            await TickAfterAsync(2);

            Assert.IsTrue(afterFirst > 1);
            Assert.AreEqual(afterFirst, afterSecond);
            Assert.AreEqual(1 + 2 * (afterFirst - 1), Session.Character.Mp);
        }

        private MateComponentBundle SpawnMate()
        {
            var mate = TestMates.Pet(Session.Character.CharacterId);
            mate.LevelMaxHp = 100_000;
            mate.LevelMaxMp = 100_000;
            mate.Hp = 1;
            mate.Mp = 1;
            var map = Session.Character.MapInstance;
            var entity = map.EcsWorld.CreateMate((int)mate.MateTransportId, mate, map, 1, 1, 2);
            mate.Entity = new MateComponentBundle(entity, map.EcsWorld);
            Session.Character.Mates[mate.MateTransportId] = mate;
            return mate.Entity.Value;
        }

        [TestMethod]
        public async Task ATeamMateRegainsWhatItsStandingOwnerRegains()
        {
            Session.Character.MaxHp = 100_000;
            Session.Character.MaxMp = 100_000;
            Session.Character.Mp = 1;
            var mate = SpawnMate();
            World.Clock.Advance(Duration.FromSeconds(5));
            await TickAsync();
            await TickAfterAsync(2);
            await TickAfterAsync(2);

            Assert.IsTrue(mate.Hp > 1);
            Assert.AreEqual(Session.Character.Hp, mate.Hp);
            Assert.AreEqual(Session.Character.Mp, mate.Mp);
        }

        [TestMethod]
        public async Task AMateWhoseCardStopsRecoveryRegainsNothing()
        {
            Session.Character.MaxHp = 100_000;
            var mate = SpawnMate();
            World.Freeze<Mock<IBuffService>>().Setup(b => b.HasEffect(It.Is<IAliveEntity>(e => e is MateComponentBundle),
                BCardEffect.TimeCircleSkillsDisableHpRecovery)).Returns(true);
            World.Clock.Advance(Duration.FromSeconds(5));
            await TickAsync();
            await TickAfterAsync(2);

            Assert.IsTrue(Session.Character.Hp > 1);
            Assert.AreEqual(1, mate.Hp);
        }

        [TestMethod]
        public async Task ATeamMateRegainsAFlatAmountWhileItsOwnerRests()
        {
            Session.Character.IsSitting = true;
            Session.Character.MaxHp = 100_000;
            var mate = SpawnMate();
            World.Clock.Advance(Duration.FromSeconds(5));
            await TickAsync();
            await TickAfterAsync(2);

            Assert.AreEqual(21, mate.Hp);
        }

        [TestMethod]
        public async Task AMateThatFoughtInTheLastFourSecondsDoesNotRegenerate()
        {
            Session.Character.MaxHp = 100_000;
            var mate = SpawnMate();
            World.Clock.Advance(Duration.FromSeconds(5));
            await TickAsync();
            mate.LastAttack = World.Clock.GetCurrentInstant();
            await TickAfterAsync(2);

            Assert.AreEqual(1, mate.Hp);

            await TickAfterAsync(2);
            await TickAfterAsync(2);

            Assert.IsTrue(mate.Hp > 1);
        }

        [TestMethod]
        public async Task AnOwnerWhoAttackedHoldsItsMatesRegeneration()
        {
            Session.Character.MaxHp = 100_000;
            var mate = SpawnMate();
            World.Clock.Advance(Duration.FromSeconds(5));
            await TickAsync();
            Session.Character.LastAttack = World.Clock.GetCurrentInstant();
            await TickAfterAsync(2);

            Assert.IsTrue(Session.Character.Hp > 1);
            Assert.AreEqual(1, mate.Hp);
        }

        [TestMethod]
        public async Task AnMpRecoveryPercentScalesEachTick()
        {
            var without = await MpAfterOneTickAsync(0);
            var with = await MpAfterOneTickAsync(100);

            Assert.IsTrue(without > 1);
            Assert.AreEqual(1 + 2 * (without - 1), with);
        }

        private async Task<int> MpAfterOneTickAsync(int percent)
        {
            var cards = new[]
            {
                new BCardDto
                {
                    Type = BCardEffect.RecoveryMpRecoveryPercentIncreased.Type(),
                    SubType = BCardEffect.RecoveryMpRecoveryPercentIncreased.SubType(),
                    FirstData = percent
                }
            };
            World.Freeze<Mock<IBuffService>>().Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(new List<BuffInstance>
            {
                new(1, BuffType.Good, null, Instant.MinValue, Instant.MaxValue, cards)
            });
            Session.Character.MaxMp = 100_000;
            Session.Character.Mp = 1;
            World.Clock.Advance(Duration.FromSeconds(4));
            await Session.Character.MapInstance.Executor.RunAsync(() => Regeneration.RegenerateAsync(Session.Character));
            return Session.Character.Mp;
        }
    
        [TestMethod]
        public async Task AnHpRecoveryPercentCutScalesEachTick()
        {
            var without = await HpAfterOnePercentTickAsync(0);
            var with = await HpAfterOnePercentTickAsync(50);

            Assert.IsTrue(without > 1);
            Assert.AreEqual(1 + (without - 1) / 2, with);
        }

        private async Task<int> HpAfterOnePercentTickAsync(int percent)
        {
            var cards = new[]
            {
                new BCardDto
                {
                    Type = BCardEffect.DamageConvertingSkillHpRecoveryDecreased.Type(),
                    SubType = BCardEffect.DamageConvertingSkillHpRecoveryDecreased.SubType(),
                    FirstData = percent
                }
            };
            World.Freeze<Mock<IBuffService>>().Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(new List<BuffInstance>
            {
                new(1, BuffType.Bad, null, Instant.MinValue, Instant.MaxValue, cards)
            });
            Session.Character.MaxHp = 100_000;
            Session.Character.Hp = 1;
            await Session.Character.MapInstance.Executor.RunAsync(() => Regeneration.RegenerateAsync(Session.Character));
            return Session.Character.Hp;
        }
    }
}
