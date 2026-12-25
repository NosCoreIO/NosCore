//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Extensions.Logging;
using Moq;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.LandOfDeathService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.Data.Enumerations.Map;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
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
        private Mock<ILandOfDeathService> _landOfDeath;
        private PlayerRevivalService _service;
        private Mock<ILogger<PlayerRevivalService>> _logger;
        private int _armedBeforeQuestion;
        private readonly DlgiPacket _question = new() { Question = Game18NConstString.ContinueHereFree };
        private bool _answered;

        private const short SealVNum = 1564;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(TestWorld.TestMapId);
            _mapChange = World.Freeze<Mock<IMapChangeService>>();
            var respawn = World.Freeze<Mock<IRespawnService>>();
            respawn.Setup(r => r.GetRespawnLocation(It.IsAny<PlayerComponentBundle>(), It.IsAny<RespawnType?>()))
                .Returns(((short)1, (short)50, (short)60));
            World.Freeze<Mock<INpcMonsterCatalog>>().Setup(c => c.GetNpcMonster(MonsterRole.GlacernonSeal))
                .Returns(new NpcMonsterDto { NpcMonsterVNum = SealVNum });
            _landOfDeath = World.Freeze<Mock<ILandOfDeathService>>();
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
        public async Task TheQuestionComesOnceTheBodyHasLainForAMoment()
        {
            await new Spec("A fallen player is asked how to revive a moment after the fall")
                .Given(ThePlayerIsDead)
                .And(TheReviveQuestionIsAsked)
                .And(NoQuestionShouldHaveCome)
                .WhenAsync(TheBodyLies)
                .Then(TheQuestionShouldHaveCome)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWhoLoggedBackInIsNotSentToTheSavePointByTheirEarlierFall()
        {
            await new Spec("A player who falls, leaves and is back within thirty seconds is left alone by the first question")
                .Given(ThePlayerIsDead)
                .And(ThePlayerIsFoundOnlineAgainLater)
                .And(TheReviveQuestionIsAsked)
                .AndAsync(TheBodyLies)
                .AndAsync(ThePlayerLeavesTheWorld)
                .WhenAsync(TheWaitForAnAnswerPasses)
                .Then(NothingShouldHaveFailed)
                .And(ThePlayerShouldNotBeSentToTheSavePoint)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWhoLeavesOnTheWayToTheSavePointIsNotAFailure()
        {
            await new Spec("A player who logs out while being sent to the save point is not reported as a failed revive")
                .Given(ThePlayerIsDead)
                .And(ThePlayerIsFoundOnlineAgainLater)
                .And(ThePlayerLeavesDuringTheMapChange)
                .And(TheReviveQuestionIsAsked)
                .WhenAsync(TheQuestionTimesOut)
                .AndAsync(TheWaitForAnAnswerPasses)
                .Then(NothingShouldHaveFailed)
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

        [TestMethod]
        public async Task AnUnansweredReviveInTheLandOfDeathGoesBackToTheEntrance()
        {
            await new Spec("In the Land of Death an unanswered revive question sends the player back to its entrance, not to the save point")
                .Given(ThePlayerIsDead)
                .And(ThePlayerIsInTheLandOfDeath)
                .And(TheReviveQuestionIsAsked)
                .WhenAsync(TheQuestionTimesOut)
                .Then(ThePlayerShouldBeSentToTheEntrance)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheTimeoutOfAnEarlierFallLeavesTheNextQuestionOpen()
        {
            await new Spec("A player who was revived and fell again keeps the new question for its own thirty seconds")
                .Given(ThePlayerIsDead)
                .And(TheReviveQuestionIsAsked)
                .AndAsync(TheBodyLies)
                .And(ThePlayerStandsUpAndFallsAgainLater)
                .WhenAsync(TheFirstTimeoutPasses)
                .Then(ThePlayerShouldStillBeAwaitingAnswer)
                .ExecuteAsync();
        }

        private void ThePlayerIsFoundOnlineAgainLater()
        {
            World.Freeze<Mock<ISessionRegistry>>().Setup(r => r.GetSessionByCharacterId(It.IsAny<long>())).Returns(_session);
            _logger = World.Freeze<Mock<ILogger<PlayerRevivalService>>>();
            _logger.Setup(l => l.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
            _service = World.Create<PlayerRevivalService>();
        }

        private void ThePlayerLeavesDuringTheMapChange() =>
            _mapChange.Setup(m => m.ChangeMapAsync(_session, It.IsAny<short?>(), It.IsAny<short?>(), It.IsAny<short?>()))
                .Returns(() => _session.ClearPlayerEntityAsync());

        private Task ThePlayerLeavesTheWorld() => _session.ClearPlayerEntityAsync();

        private async Task TheWaitForAnAnswerPasses()
        {
            World.Clock.AdvanceSeconds((long)PlayerRevivalService.AnswerTimeout.TotalSeconds);
            await Task.Delay(100);
        }

        private void NothingShouldHaveFailed() => Assert.AreEqual(0, _logger.Invocations.Count);

        private void ThePlayerStandsUpAndFallsAgainLater()
        {
            World.Clock.AdvanceSeconds(10);
            _session.Character.StandUp(1, 1);
            _session.Character.Fall();
            Assert.IsTrue(_session.Character.TryAskToRevive(World.Clock.GetCurrentInstant()));
        }

        private async Task TheFirstTimeoutPasses()
        {
            World.Clock.AdvanceSeconds(25);
            await Task.Delay(100);
        }

        private void ThePlayerShouldStillBeAwaitingAnswer()
        {
            Assert.AreEqual(LifeState.AwaitingAnswer, _session.Character.Life);
            Assert.AreEqual(0, _mapChange.Invocations.Count);
        }

        private void ThePlayerIsInTheLandOfDeath()
        {
            var land = World.GetBaseMap(TestWorld.TestMapId);
            land.MapInstanceType = MapInstanceType.LodInstance;
            _session.Character.MapInstance = land;
        }

        private void ThePlayerShouldBeSentToTheEntrance()
        {
            _landOfDeath.Verify(l => l.ReturnToEntranceAsync(_session), Times.Once);
            Assert.AreEqual(0, _mapChange.Invocations.Count);
        }

        [TestMethod]
        public async Task AFallInAnInstantCombatReturnsThePlayerAMomentLater()
        {
            await new Spec("A player who falls in an Instant Combat is told and taken back with 1 HP a moment later")
                .Given(ThePlayerIsDead)
                .And(TheInstantCombatReturnIsScheduled)
                .WhenAsync(TheReturnDelayPasses)
                .Then(TheReturnToVillageLineShouldBeShown)
                .And(ThePlayerShouldBeBackWith1Hp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnInstantCombatFallIsNotReturnedStraightAway()
        {
            await new Spec("A player who falls in an Instant Combat stays down until the delay passes")
                .Given(ThePlayerIsDead)
                .WhenAsync(TheInstantCombatReturnIsScheduledAsync)
                .Then(ThePlayerShouldNotBeSentToTheSavePoint)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerDefeatedInGlacernonGetsUpSealed()
        {
            await new Spec("A player an enemy brought down in Glacernon gets up as a seal with half their HP and MP")
                .Given(ThePlayerIsDead)
                .AndAsync(ThePlayerIsSealed)
                .Then(ThePlayerShouldLookLikeASealWithHalfTheirHp)
                .And(ThePlayerShouldNotBeSentToTheSavePoint)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASealedPlayerCannotBuyTheirWayOut()
        {
            await new Spec("Nothing a sealed player answers brings them back early")
                .Given(ThePlayerIsDead)
                .AndAsync(ThePlayerIsSealed)
                .WhenAsync(ThePlayerAsksForARevival)
                .Then(ThePlayerShouldLookLikeASealWithHalfTheirHp)
                .And(ThePlayerShouldNotBeSentToTheSavePoint)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASealedPlayerGoesBackToTheirCitadelWithHalfTheirHp()
        {
            await new Spec("Once the seal breaks the player is back in their citadel, in their own look and with half their HP")
                .Given(ThePlayerIsDead)
                .AndAsync(ThePlayerIsSealed)
                .WhenAsync(TheSealBreaks)
                .Then(ThePlayerShouldBeAlive)
                .And(ThePlayerShouldBeThemselvesAtTheSavePointWithHalfTheirHp)
                .ExecuteAsync();
        }

        private async Task ThePlayerIsSealed()
        {
            var armed = World.Clock.ArmedTimers;
            _service.SealUntilReturn(_session.Character);
            await World.Clock.WhenArmedAsync(armed);
            World.Clock.AdvanceSeconds((long)PlayerRevivalService.SealDelay.TotalSeconds);
            await World.Clock.WhenArmedAsync(armed);
        }

        private Task ThePlayerAsksForARevival() => _service.AnswerAsync(_session, RevivalType.InPlace);

        private async Task TheSealBreaks()
        {
            var watch = Stopwatch.StartNew();
            World.Clock.AdvanceSeconds((long)PlayerRevivalService.SealTime.TotalSeconds);
            while (!_session.Character.IsAlive && watch.Elapsed < TimeSpan.FromSeconds(10))
            {
                await Task.Delay(10);
            }
        }

        private void ThePlayerShouldLookLikeASealWithHalfTheirHp()
        {
            var player = _session.Character;
            Assert.IsTrue(player.IsSealed);
            Assert.AreEqual((int)SealVNum, player.Look.Morph);
            Assert.AreEqual(player.MaxHp / 2, player.Hp);
            Assert.AreEqual((int)SealVNum, player.MapInstance.LastPackets.OfType<CModePacket>().Single().Morph);
            Assert.AreEqual(Game18NConstString.EnemyStolePowerOfProtection, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
        }

        private void ThePlayerShouldBeThemselvesAtTheSavePointWithHalfTheirHp()
        {
            var player = _session.Character;
            Assert.AreEqual(0, player.Look.Morph);
            Assert.AreEqual(player.MaxHp / 2, player.Hp);
            _mapChange.Verify(m => m.ChangeMapAsync(_session, 1, 50, 60), Times.Once);
        }

        private void TheInstantCombatReturnIsScheduled()
        {
            _session.Character.MapInstance = World.GetBaseMap(TestWorld.TestMapId);
            _armedBeforeQuestion = World.Clock.ArmedTimers;
            _service.ReturnFromInstantCombatSoon(_session.Character);
        }

        private async Task TheInstantCombatReturnIsScheduledAsync()
        {
            TheInstantCombatReturnIsScheduled();
            await World.Clock.WhenArmedAsync(_armedBeforeQuestion);
        }

        private async Task TheReturnDelayPasses()
        {
            await World.Clock.WhenArmedAsync(_armedBeforeQuestion);
            var watch = Stopwatch.StartNew();
            World.Clock.AdvanceMilliseconds((long)PlayerRevivalService.InstantCombatNoticeDelay.TotalMilliseconds);
            while (!_session.LastPackets.OfType<MsgiPacket>().Any() && watch.Elapsed < TimeSpan.FromSeconds(10))
            {
                await Task.Delay(10);
            }

            Assert.AreEqual(0, _mapChange.Invocations.Count);
            await World.Clock.WhenArmedAsync(_armedBeforeQuestion);
            World.Clock.AdvanceMilliseconds((long)PlayerRevivalService.InstantCombatReturnDelay.TotalMilliseconds);
            while (_mapChange.Invocations.Count == 0 && watch.Elapsed < TimeSpan.FromSeconds(10))
            {
                await Task.Delay(10);
            }
        }

        private void TheReturnToVillageLineShouldBeShown()
        {
            var line = _session.LastPackets.OfType<MsgiPacket>().Single();
            Assert.AreEqual(Game18NConstString.ReturningToVillageDiedDuringQuickMission, line.Message);
            Assert.AreEqual(EventPacketType.ClearTimeSpaceUI, _session.LastPackets.OfType<EventPacket>().Single().Type);
        }

        private void ThePlayerShouldBeBackWith1Hp()
        {
            var player = _session.Character;
            Assert.AreEqual(1, player.Hp);
            var (mapId, x, y) = (player.MapId, player.MapX, player.MapY);
            _mapChange.Verify(m => m.ChangeMapAsync(_session, mapId, x, y), Times.Once);
        }

        private void ThePlayerIsDead()
        {
            _session.Character.IsAlive = false;
            _session.Character.Hp = 0;
        }

        private void TheReviveQuestionIsAsked()
        {
            _armedBeforeQuestion = World.Clock.ArmedTimers;
            _service.AskHowToRevive(_session.Character, _question);
        }

        private void ThePlayerAnswers()
        {
            _session.Character.TryStartReviving();
            _answered = true;
        }

        private void NoQuestionShouldHaveCome() => Assert.IsFalse(_session.LastPackets.OfType<DlgiPacket>().Any());

        private void TheQuestionShouldHaveCome() => Assert.AreSame(_question, _session.LastPackets.OfType<DlgiPacket>().Single());

        private async Task TheBodyLies()
        {
            await World.Clock.WhenArmedAsync(_armedBeforeQuestion);
            World.Clock.AdvanceMilliseconds((long)PlayerRevivalService.QuestionDelay.TotalMilliseconds);
            var watch = Stopwatch.StartNew();
            while (!_session.LastPackets.OfType<DlgiPacket>().Any() && !_answered && watch.Elapsed < TimeSpan.FromSeconds(10))
            {
                await Task.Delay(10);
            }

            if (!_answered)
            {
                await World.Clock.WhenArmedAsync(_armedBeforeQuestion);
            }
        }

        private async Task TheQuestionTimesOut()
        {
            await World.Clock.WhenArmedAsync(_armedBeforeQuestion);
            var watch = Stopwatch.StartNew();

            await TheBodyLies();
            World.Clock.AdvanceSeconds((long)PlayerRevivalService.AnswerTimeout.TotalSeconds);
            while (!_answered && _mapChange.Invocations.Count == 0 && _landOfDeath.Invocations.Count == 0 && watch.Elapsed < TimeSpan.FromSeconds(10))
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
