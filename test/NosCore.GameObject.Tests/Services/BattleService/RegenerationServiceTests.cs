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
    }
}
