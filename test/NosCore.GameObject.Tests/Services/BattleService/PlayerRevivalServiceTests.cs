//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class PlayerRevivalServiceTests
    {
        private TestWorld World;
        private ClientSession _session;
        private Mock<IMapChangeService> _mapChange;
        private PlayerRevivalService _service;
        private int _armedBeforeQuestion;
        private bool _answered;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(1);
            _mapChange = World.Freeze<Mock<IMapChangeService>>();
            var respawn = World.Freeze<Mock<IRespawnService>>();
            respawn.Setup(r => r.GetRespawnLocation(It.IsAny<PlayerComponentBundle>(), It.IsAny<RespawnType?>()))
                .Returns(((short)1, (short)50, (short)60));
            _service = World.Create<PlayerRevivalService>();
        }

        [TestMethod]
        public async Task AnUnansweredReviveSendsThePlayerToTheSavePoint()
        {
            await new Spec("A fallen player who does not answer the revive question is sent to the save point")
                .Given(ThePlayerIsDead)
                .And(TheReviveQuestionIsAsked)
                .WhenAsync(TheQuestionTimesOut)
                .Then(ThePlayerShouldBeAlive)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAnsweredReviveIsNotOverriddenByTheTimeout()
        {
            await new Spec("A player who answered the revive question stays where their answer put them")
                .Given(ThePlayerIsDead)
                .And(TheReviveQuestionIsAsked)
                .And(ThePlayerAnswers)
                .WhenAsync(TheQuestionTimesOut)
                .Then(ThePlayerShouldNotBeSentToTheSavePoint)
                .ExecuteAsync();
        }

        private void ThePlayerIsDead()
        {
            _session.Character.IsAlive = false;
            _session.Character.Hp = 0;
        }

        private void TheReviveQuestionIsAsked()
        {
            _armedBeforeQuestion = World.Clock.ArmedTimers;
            _service.ReviveAtSavePointUnlessAnswered(_session.Character);
        }

        private void ThePlayerAnswers()
        {
            _session.Character.ReviveAskedAt = default;
            _answered = true;
        }

        private async Task TheQuestionTimesOut()
        {
            // The timeout is armed from a background task, so it may not exist yet when the clock moves.
            var watch = Stopwatch.StartNew();
            while (World.Clock.ArmedTimers <= _armedBeforeQuestion && watch.Elapsed < TimeSpan.FromSeconds(10))
            {
                await Task.Delay(10);
            }

            World.Clock.AdvanceSeconds((long)PlayerRevivalService.AnswerTimeout.TotalSeconds);
            while (!_answered && _mapChange.Invocations.Count == 0 && watch.Elapsed < TimeSpan.FromSeconds(10))
            {
                await Task.Delay(10);
            }
        }

        private void ThePlayerShouldBeAlive()
        {
            Assert.IsTrue(_session.Character.IsAlive);
            _mapChange.Verify(m => m.ChangeMapAsync(_session, (short)1, (short)50, (short)60), Times.Once);
        }

        private void ThePlayerShouldNotBeSentToTheSavePoint() =>
            _mapChange.Verify(m => m.ChangeMapAsync(It.IsAny<ClientSession>(), It.IsAny<short?>(), It.IsAny<short?>(), It.IsAny<short?>()), Times.Never);
    }
}
