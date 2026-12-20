//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.GameObject.Messaging.Handlers.Map;
using NosCore.GameObject.Messaging.Handlers.Mate;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MateService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Mates
{
    [TestClass]
    public class StandingBuffHandlerTests
    {
        private const short CardId = 4053;

        private TestWorld World;
        private ClientSession _session;
        private PlayerComponentBundle _character;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _character = _session.Character;
        }

        private MapInstanceEnteredEvent Entered() =>
            new(_session, _character.MapInstance, _character.MapInstance);

        [TestMethod]
        public async Task EnteringAMapBlessesTheMatesAgain()
        {
            var blessing = World.Freeze<Mock<IMateBlessingService>>();

            await World.Create<MateBlessingHandler>().Handle(Entered());

            blessing.Verify(b => b.BlessAsync(_character), Times.Once);
        }

        [TestMethod]
        public async Task AnExpiredBlessingIsRenewed()
        {
            var blessing = World.Freeze<Mock<IMateBlessingService>>();

            await World.Create<MateBlessingHandler>().Handle(new BuffExpiredEvent(_character, CardId));

            blessing.Verify(b => b.RenewAsync(_character, CardId), Times.Once);
        }

        [TestMethod]
        public async Task EnteringAMapRefreshesTheTeamBlessing()
        {
            var team = World.Freeze<Mock<ITeamBlessingService>>();

            await World.Create<TeamBlessingHandler>().Handle(Entered());

            team.Verify(t => t.RefreshAsync(_character), Times.Once);
        }

        [TestMethod]
        public async Task EnteringAMapRefreshesTheLowLevelBuff()
        {
            var lowLevel = World.Freeze<Mock<ILowLevelBuffService>>();

            await World.Create<LowLevelBuffHandler>().Handle(Entered());

            lowLevel.Verify(l => l.RefreshAsync(_character), Times.Once);
        }

        [TestMethod]
        public async Task AnExpiredLowLevelBuffIsRenewed()
        {
            var lowLevel = World.Freeze<Mock<ILowLevelBuffService>>();

            await World.Create<LowLevelBuffHandler>().Handle(new BuffExpiredEvent(_character, CardId));

            lowLevel.Verify(l => l.RenewAsync(_character, CardId), Times.Once);
        }

        [TestMethod]
        public async Task EnteringAMapRefreshesTheZoneHeat()
        {
            var heat = World.Freeze<Mock<IHeatService>>();

            await World.Create<HeatEntranceHandler>().Handle(Entered());

            heat.Verify(h => h.RefreshAsync(_character), Times.Once);
        }

        [TestMethod]
        public async Task APlayerWhoLeftGetsNoMapEntryBuffs()
        {
            var blessing = World.Freeze<Mock<IMateBlessingService>>();
            var team = World.Freeze<Mock<ITeamBlessingService>>();
            var lowLevel = World.Freeze<Mock<ILowLevelBuffService>>();
            var entered = Entered();
            _session.ClearPlayerEntity();

            await World.Create<MateBlessingHandler>().Handle(entered);
            await World.Create<TeamBlessingHandler>().Handle(entered);
            await World.Create<LowLevelBuffHandler>().Handle(entered);

            blessing.VerifyNoOtherCalls();
            team.VerifyNoOtherCalls();
            lowLevel.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task OnlyADamagingHitTrainsAMate()
        {
            var training = World.Freeze<Mock<IMateTrainingService>>();
            var trainer = new Mock<IAliveEntity>().Object;
            var handler = World.Create<MateTrainingHandler>();

            await handler.Handle(new EntityDamagedEvent(_character, trainer, 0, false, 100, 100));
            await handler.Handle(new EntityDamagedEvent(_character, trainer, 15, false, 85, 100));

            training.Verify(t => t.TrainAsync(_character, trainer), Times.Once);
            training.VerifyNoOtherCalls();
        }
    }
}
