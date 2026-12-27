//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Microsoft.EntityFrameworkCore;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.ServerPackets.Player;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.GameObject.Messaging.Handlers.TimeSpace;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.ServerPackets.TimeSpaces;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Map;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ScriptedInstanceService
{
    [TestClass]
    public class TimeSpaceLivesTests
    {
        private TestWorld World;
        private ClientSession _session;
        private ScriptedInstanceRun _run;
        private Mock<IScriptedInstanceService> _instances;
        private Mock<ICardCatalog> _cards;
        private Mock<IBuffService> _buffs;
        private Mock<IMapChangeService> _mapChange;
        private Mock<IGameEventDispatcher> _bus;
        private readonly Mock<ISessionGroup> _roomSessions = new();

        private sealed class Script : InstanceScript
        {
            public Script(byte lives) =>
                Definition = InstanceDefinitionBuilder.Named(1, "timespace", "timespace").WithLives(lives).Build();

            public override void OnFirstEnter(IInstanceRun run) => run.StartClock(TimeSpan.FromSeconds(60));
        }

        private const short SeedOfPower = 1012;
        private const short EnteredFromX = 3;
        private const short EnteredFromY = 4;

        private sealed class RoomScript : InstanceScript
        {
            public RoomScript() =>
                Definition = InstanceDefinitionBuilder.Named(1, "timespace", "timespace").WithRoom(2004, out _).WithLives(2).Requiring(SeedOfPower, 2).Build();
        }

        private sealed class KeyScript : TimeSpaceScript
        {
            public KeyScript() : base(1, LanguageKey.TIMESPACE_1_TITLE)
            {
                Lives(1);
                Room(2004, 0, 0).KeyAnywhere(1057);
            }
        }

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            (_session.Character.PositionX, _session.Character.PositionY) = (EnteredFromX, EnteredFromY);
            _instances = World.Freeze<Mock<IScriptedInstanceService>>();
            World.UseReal<IItemDeliveryService, ItemDeliveryService>();
            _cards = World.Freeze<Mock<ICardCatalog>>();
            _buffs = World.Freeze<Mock<IBuffService>>();
            World.UseReal<ITimeSpaceGiveUpService, TimeSpaceGiveUpService>();
            _mapChange = new Mock<IMapChangeService>();
            _bus = new Mock<IGameEventDispatcher>();
            World.Inject(new Lazy<IMapChangeService>(_mapChange.Object));
            World.Inject(_bus.Object);
        }

        [TestMethod]
        public async Task ADeathWithALifeLeftRevivesThePlayer()
        {
            await new Spec("A death while the party has another life uses one, costs no dignity, and the player stands up in the run")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)2)
                .WhenAsync(ThePlayerDies)
                .Then(ThePlayerShouldBeTold_RevivesAreLeft, 1)
                .And(TheRunShouldStillBeGoing)
                .And(ThePlayerShouldHave_Dignity, (short)0)
                .AndAsync(ThePlayerAnswersTheRevival)
                .Then(ThePlayerShouldBeAlive)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AVisitorIsNotOneOfTheRunsPlayers()
        {
            await ATimeSpaceWithRooms();
            var visitor = await VisitorAsync();

            Assert.AreSame(_session, _run.Players().Single());
            Assert.AreEqual(1, _run.PlayersIn(1));

            await _run.EnteredAsync(visitor, visitor.Character.MapInstance.MapInstanceId);
            Assert.AreEqual(0, _run.RoomsVisited);
            await _run.ConfirmStartAsync(visitor, () => Task.CompletedTask);
            Assert.IsFalse(_run.IsUnderWay);
        }

        [TestMethod]
        public async Task AVisitorFallsAsOnTheOpenWorld()
        {
            await ATimeSpaceWith_Lives(1);
            var visitor = await VisitorAsync();

            await new PlayerRevivalHandler(_bus.Object).Handle(new EntityDiedEvent(visitor.Character, null));

            _bus.Verify(b => b.RaiseAsync(It.Is<PlayerFellEvent>(e => e.FellIn == MapInstanceType.BaseMapInstance)), Times.Once);
        }

        [TestMethod]
        public async Task AVisitorLeavesWithoutGivingTheRunUp()
        {
            await ATimeSpaceWith_Lives(1);
            await TheRunHasStarted();
            var visitor = await VisitorAsync();

            await World.Create<InstanceExitService>().LeaveAsync(visitor);

            Assert.IsNull(_run.EndState);
            Assert.AreEqual((short)0, visitor.Character.Dignity);
        }

        [TestMethod]
        public async Task AFallenVisitorStandsUpWhenEveryoneIsSentBack()
        {
            await ATimeSpaceWith_Lives(1);
            var visitor = await VisitorAsync();
            visitor.Character.IsAlive = false;
            var sentBack = new List<ClientSession>();

            await _run.ReturnEveryoneAsync(session =>
            {
                sentBack.Add(session);
                return Task.CompletedTask;
            });

            Assert.IsTrue(visitor.Character.IsAlive);
            CollectionAssert.AreEquivalent(new[] { _session, visitor }, sentBack);
        }

        private async Task<ClientSession> VisitorAsync()
        {
            var visitor = await World.CreateSessionAsync();
            var room = _session.Character.MapInstance;
            GameObject.Services.MapChangeService.MapChangeService.MovePlayer(visitor, visitor.Character.MapInstance, room, null, null);
            World.SessionRegistry.UpdateCharacter(visitor.Channel?.Id ?? string.Empty, visitor.Character.CharacterId, room.MapInstanceId);
            visitor.Character.VisitedRun = _run;
            return visitor;
        }

        [TestMethod]
        public async Task AFallenPlayerIsAskedToContinueTheMission()
        {
            await new Spec("A player who falls with a life left is shown their empty bars and asked to continue the mission")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)2)
                .And(ThePlayerIsLevel_, (byte)15)
                .WhenAsync(ThePlayerDies)
                .AndAsync(_SecondsPass, 2)
                .Then(ThePlayerShouldBeAskedToContinueWith_, Game18NConstString.MissionContinueLessThanLevel10)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHigherLevelPlayerIsWarnedOfTheHalfHpAndMp()
        {
            await new Spec("Above level 20 the question says the mission continues with half the HP and MP")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)2)
                .And(ThePlayerIsLevel_, (byte)76)
                .WhenAsync(ThePlayerDies)
                .AndAsync(_SecondsPass, 2)
                .Then(ThePlayerShouldBeAskedToContinueWith_, Game18NConstString.MissionContinueHalfHpMp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallIsShownInOrder()
        {
            await new Spec("A fall resets the running score for the room, tells the player the revivals left, shows the death effect and waits before asking")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)3)
                .WhenAsync(ThePlayerDies)
                .Then(ThePlayerShouldBeShownTheBarsTheRevivalsLeftAndTheDeathEffectInOrder)
                .And(ThePlayerShouldBeTold_RevivesAreLeft, 2)
                .And(TheRoomShouldSeeTheRunningScoreReset)
                .And(ThePlayerShouldNotYetBeAsked)
                .AndAsync(_SecondsPass, 1)
                .Then(ThePlayerShouldNotYetBeAsked)
                .AndAsync(_SecondsPass, 1)
                .Then(ThePlayerShouldBeAskedToContinueWith_, Game18NConstString.MissionContinueLessThanLevel10)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TimeAloneDoesNotBringAFallenPlayerBack()
        {
            await new Spec("A fallen player stays down until they answer the question")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)2)
                .AndAsync(ThePlayerDies)
                .WhenAsync(TenSecondsPass)
                .Then(ThePlayerShouldStillBeDown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnsweringBringsThePlayerBackWithHalfTheirHpAndMp()
        {
            await new Spec("Answering the question brings the player back where they fell, with half their HP and MP")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)2)
                .AndAsync(ThePlayerDies)
                .WhenAsync(ThePlayerAnswersTheRevival)
                .Then(ThePlayerShouldBeAlive)
                .And(ThePlayerShouldHaveHalfTheirHpAndMp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheRevivalMovesTheMissionWindowsLifeMarker()
        {
            await new Spec("The revival carries the lives left, which the mission window marks as the current life")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)3)
                .AndAsync(ThePlayerDies)
                .WhenAsync(ThePlayerAnswersTheRevival)
                .Then(TheRoomShouldSeeTheRevivalWith_LivesLeft, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADeathWithNoLifeLeftFailsTheRun()
        {
            await new Spec("The death that uses the party's last life fails the run")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)2)
                .AndAsync(ThePlayerDies)
                .AndAsync(ThePlayerAnswersTheRevival)
                .WhenAsync(ThePlayerDies)
                .Then(TheRunShouldHaveRunOutOfLives)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATimeSpaceWithOneLifeFailsOnTheFirstDeath()
        {
            await new Spec("A time-space with a single life has nothing to revive with, so the first death fails it")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)1)
                .WhenAsync(ThePlayerDies)
                .Then(TheRunShouldHaveRunOutOfLives)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePartySharesItsLives()
        {
            await new Spec("Lives belong to the party, so a second player's death after the first used the spare life fails the run")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)2)
                .AndAsync(ThePlayerDies)
                .AndAsync(ThePlayerAnswersTheRevival)
                .WhenAsync(AnotherPlayerInTheRunDies)
                .Then(TheRunShouldHaveRunOutOfLives)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeavingAStartedRunCostsDignityAndALife()
        {
            await new Spec("Giving up a started time-space costs 20 dignity and one of the party's lives")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)2)
                .And(ThePlayerIsLevel_, (byte)12)
                .AndAsync(TheRunHasStarted)
                .WhenAsync(ThePlayerLeaves)
                .Then(ThePlayerShouldHave_Dignity, (short)-20)
                .And(ThePlayerShouldBeToldTheDignityChangedBy_, -20)
                .And(TheRunShouldStillBeGoing)
                .And(ThePlayerShouldBeBackWhereTheyEnteredFrom)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GivingUpPutsTheWaitingTimeOnTheQuitter()
        {
            await new Spec("Whoever gives up a started time-space waits before another mission")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)2)
                .And(ThePlayerIsLevel_, (byte)12)
                .And(TheMissionWaitingTimeIsACard)
                .AndAsync(TheRunHasStarted)
                .WhenAsync(ThePlayerLeaves)
                .Then(TheWaitingTimeShouldBeOnThePlayer)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GivingUpTakesSeedsFromLevelTwentyOn()
        {
            await new Spec("Giving up a started time-space takes 5 Seeds of Power from level 20 on")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)2)
                .And(ThePlayerIsLevel_, (byte)20)
                .And(ThePlayerCarries_Seeds, (short)7)
                .AndAsync(TheRunHasStarted)
                .WhenAsync(ThePlayerLeaves)
                .Then(ThePlayerShouldCarry_Seeds, 2)
                .And(ThePlayerShouldBeToldTheSeedsWereUsed)
                .And(ThePlayerShouldBeBackWhereTheyEnteredFrom)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GivingUpIsFreeOfSeedsBelowLevelTwenty()
        {
            await new Spec("Giving up a started time-space takes no Seeds of Power up to level 19")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)2)
                .And(ThePlayerIsLevel_, (byte)19)
                .And(ThePlayerCarries_Seeds, (short)7)
                .AndAsync(TheRunHasStarted)
                .WhenAsync(ThePlayerLeaves)
                .Then(ThePlayerShouldCarry_Seeds, 7)
                .And(ThePlayerShouldHave_Dignity, (short)-20)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GivingUpWithoutTheSeedsIsRefused()
        {
            await new Spec("A player short of Seeds of Power cannot give up a started time-space")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)2)
                .And(ThePlayerIsLevel_, (byte)20)
                .And(ThePlayerCarries_Seeds, (short)4)
                .AndAsync(TheRunHasStarted)
                .WhenAsync(ThePlayerLeaves)
                .Then(ThePlayerShouldBeToldSeedsAreMissing)
                .And(ThePlayerShouldCarry_Seeds, 4)
                .And(ThePlayerShouldHave_Dignity, (short)0)
                .And(ThePlayerShouldNotBeSentBack)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GivingUpCostsTheSameWhileTheRunIsBusyWithThePlayer()
        {
            await new Spec("Giving up while the run waits for the player's own packet still takes the seeds and the dignity")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)2)
                .And(ThePlayerIsLevel_, (byte)20)
                .And(ThePlayerCarries_Seeds, (short)7)
                .AndAsync(TheRunHasStarted)
                .WhenAsync(ThePlayerLeavesWhileTheRunWaitsForTheirPacket)
                .Then(ThePlayerShouldCarry_Seeds, 2)
                .And(ThePlayerShouldHave_Dignity, (short)-20)
                .And(ThePlayerShouldBeBackWhereTheyEnteredFrom)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GivingUpWithoutTheSeedsIsRefusedWhileTheRunIsBusyWithThePlayer()
        {
            await new Spec("A player short of Seeds of Power cannot slip out while the run waits for their own packet")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)2)
                .And(ThePlayerIsLevel_, (byte)20)
                .And(ThePlayerCarries_Seeds, (short)4)
                .AndAsync(TheRunHasStarted)
                .WhenAsync(ThePlayerLeavesWhileTheRunWaitsForTheirPacket)
                .Then(ThePlayerShouldBeToldSeedsAreMissing)
                .And(ThePlayerShouldCarry_Seeds, 4)
                .And(ThePlayerShouldNotBeSentBack)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeavingWithNoLifeLeftFailsTheRun()
        {
            await new Spec("Giving up a started time-space with no life left ends it without counting as the quitter's failure")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)0)
                .AndAsync(TheRunHasStarted)
                .WhenAsync(ThePlayerLeaves)
                .Then(TheRunShouldHaveBeenGivenUp)
                .And(EachPlayerShouldHave_FailedAttempt, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeavingClosesTheRunsWindowsBeforeTheMapChanges()
        {
            await new Spec("A player leaving a time-space has its clock and mission window closed before being sent back")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)2)
                .AndAsync(TheRunHasStarted)
                .WhenAsync(ThePlayerLeaves)
                .Then(TheRunsWindowsShouldBeClosedBeforeTheMapChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeavingBeforeTheRunStartsCostsNothing()
        {
            await new Spec("Leaving a time-space that has not started costs nothing")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)0)
                .WhenAsync(ThePlayerLeaves)
                .Then(ThePlayerShouldHave_Dignity, (short)0)
                .And(TheRunShouldStillBeGoing)
                .And(ThePlayerShouldBeBackWhereTheyEnteredFrom)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeavingBeforeAnsweringTheStartQuestionCostsNothing()
        {
            await new Spec("Leaving a time-space whose start question was never answered costs nothing")
                .GivenAsync(ATimeSpaceWithRooms)
                .And(ThePlayerIsLevel_, (byte)12)
                .AndAsync(TheRunHasStarted)
                .WhenAsync(ThePlayerLeaves)
                .Then(ThePlayerShouldHave_Dignity, (short)0)
                .And(TheRunShouldStillBeGoing)
                .And(ThePlayerShouldBeBackWhereTheyEnteredFrom)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeavingAfterAnsweringTheStartQuestionCostsDignity()
        {
            await new Spec("Leaving a time-space once its start was confirmed costs 20 dignity")
                .GivenAsync(ATimeSpaceWithRooms)
                .And(ThePlayerIsLevel_, (byte)12)
                .AndAsync(TheRunHasStarted)
                .AndAsync(ThePlayerConfirmsTheStart)
                .WhenAsync(ThePlayerLeaves)
                .Then(ThePlayerShouldHave_Dignity, (short)-20)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeavingAtTheStartingPointGivesTheEntryItemsBack()
        {
            await new Spec("Leaving before the start question is answered gives back the Seeds of Power the entry took")
                .GivenAsync(ATimeSpaceWithRooms)
                .AndAsync(TheRunHasStarted)
                .WhenAsync(ThePlayerLeaves)
                .Then(ThePlayerShouldCarry_Seeds, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EntryItemsThatFitNowhereAreGivenBackByParcel()
        {
            await new Spec("Entry items given back to a full bag and a full parcel box still come by parcel")
                .GivenAsync(ATimeSpaceWithRooms)
                .AndAsync(TheRunHasStarted)
                .And(TheBagAndTheParcelBoxAreFull)
                .WhenAsync(ThePlayerLeaves)
                .ThenAsync(_SeedsShouldComeByParcelAsync, (short)2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeavingAfterTheStartKeepsTheEntryItems()
        {
            await new Spec("Leaving once the start was confirmed gives nothing back")
                .GivenAsync(ATimeSpaceWithRooms)
                .AndAsync(TheRunHasStarted)
                .AndAsync(ThePlayerConfirmsTheStart)
                .WhenAsync(ThePlayerLeaves)
                .Then(ThePlayerShouldCarry_Seeds, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALostConnectionAtTheStartingPointGivesTheEntryItemsBack()
        {
            await new Spec("A connection lost before the start question is answered sends the Seeds of Power back by parcel")
                .GivenAsync(ATimeSpaceWithRooms)
                .AndAsync(TheRunHasStarted)
                .WhenAsync(ThePlayerLosesTheConnectionAsync)
                .ThenAsync(_SeedsShouldComeByParcelAsync, (short)2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALostConnectionAfterTheStartKeepsTheEntryItems()
        {
            await new Spec("A connection lost once the start was confirmed gives nothing back")
                .GivenAsync(ATimeSpaceWithRooms)
                .AndAsync(TheRunHasStarted)
                .AndAsync(ThePlayerConfirmsTheStart)
                .WhenAsync(ThePlayerLosesTheConnectionAsync)
                .ThenAsync(NothingShouldComeByParcelAsync)
                .And(ThePlayerShouldCarry_Seeds, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeavingAnEndedRunCostsNothing()
        {
            await new Spec("Leaving a time-space that is already over costs nothing")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)0)
                .AndAsync(TheRunHasStarted)
                .And(TheRunIsWon)
                .WhenAsync(ThePlayerLeaves)
                .Then(ThePlayerShouldHave_Dignity, (short)0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DignityStopsAtTheFloor()
        {
            await new Spec("Giving up never takes dignity below the lowest band's floor")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)2)
                .And(ThePlayerHas_Dignity, (short)-995)
                .And(ThePlayerIsLevel_, (byte)19)
                .AndAsync(TheRunHasStarted)
                .WhenAsync(ThePlayerLeaves)
                .Then(ThePlayerShouldHave_Dignity, (short)-1000)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AtTheFloorThePlayerIsToldDignityIsAtItsMinimum()
        {
            await new Spec("Giving up with no dignity left to lose says it is at its minimum")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)2)
                .And(ThePlayerHas_Dignity, (short)-1000)
                .And(ThePlayerIsLevel_, (byte)19)
                .AndAsync(TheRunHasStarted)
                .WhenAsync(ThePlayerLeaves)
                .Then(ThePlayerShouldHave_Dignity, (short)-1000)
                .And(ThePlayerShouldBeToldDignityIsAtItsMinimum)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARunOutOfTimeScoresNothingAndFails()
        {
            await new Spec("When the clock runs out the score is all zeros and the run fails for each player inside")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)1)
                .AndAsync(TheRunHasStarted)
                .WhenAsync(TheClockRunsOut)
                .Then(TheFailedScoreShouldShow_, EndStateType.Timeout)
                .And(EachPlayerShouldHave_FailedAttempt, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARunOutOfLivesScoresNothingAndShowsTheLivesAreSpent()
        {
            await new Spec("When the last life is used the score is all zeros and names the lives as spent")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)1)
                .AndAsync(TheRunHasStarted)
                .WhenAsync(ThePlayerDies)
                .Then(TheFailedScoreShouldShow_, EndStateType.LivesExhausted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADoubledClockLastsTwiceAsLong()
        {
            await new Spec("A run on a doubled clock is still going when the normal time is up, and fails once the doubled time is")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)1)
                .And(TheRunIsOnADoubledClock)
                .AndAsync(TheRunHasStarted)
                .WhenAsync(TheClockRunsOut)
                .Then(TheRunShouldStillBeGoing)
                .AndAsync(TheClockRunsOut)
                .Then(EachPlayerShouldHave_FailedAttempt, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADoubledClockDoublesTimeTaken()
        {
            await new Spec("Thirty seconds taken from a doubled clock costs a minute, so the run fails when the normal time is up")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)1)
                .And(TheRunIsOnADoubledClock)
                .AndAsync(TheRunHasStarted)
                .And(TheRunLoses_Seconds, 30)
                .WhenAsync(TheClockRunsOut)
                .Then(EachPlayerShouldHave_FailedAttempt, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RunningOutOfTimeCountsAFailedAttempt()
        {
            await new Spec("A run that ran out of time counts as a failed attempt for each player inside")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)1)
                .AndAsync(TheRunHasStarted)
                .WhenAsync(TheClockRunsOut)
                .Then(EachPlayerShouldHave_FailedAttempt, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RunningOutOfLivesCountsAFailedAttempt()
        {
            await new Spec("A run that ran out of lives counts as a failed attempt for each player inside")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)0)
                .WhenAsync(ThePlayerDies)
                .Then(TheRunShouldHaveRunOutOfLives)
                .And(EachPlayerShouldHave_FailedAttempt, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWonRunIsNotAFailedAttempt()
        {
            await new Spec("A run that was won counts no failed attempt")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)1)
                .AndAsync(TheRunHasStarted)
                .When(TheRunIsWon)
                .AndAsync(TenSecondsPass)
                .Then(EachPlayerShouldHave_FailedAttempt, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PlayersStayTwoMinutesAfterRunningOutOfTime()
        {
            await new Spec("A run that ran out of time keeps its players for two minutes before sending them back")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)1)
                .AndAsync(TheRunHasStarted)
                .AndAsync(TheClockRunsOut)
                .WhenAsync(TenSecondsPass)
                .Then(ThePlayerShouldNotBeSentBack)
                .AndAsync(TwoMinutesPass)
                .Then(ThePlayerShouldBeBackWhereTheyEnteredFrom)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerOutOfLivesStandsUpAndWaitsForTheWayHome()
        {
            await new Spec("After the last life the player stands up with 1 HP and 1 MP at thirty seconds, unasked, and goes home at two minutes")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)1)
                .AndAsync(TheRunHasStarted)
                .AndAsync(ThePlayerDies)
                .WhenAsync(_SecondsPass, 29)
                .Then(ThePlayerShouldBeDead)
                .And(TheDeathEffectShouldShow)
                .And(TheMonstersShouldStandStill)
                .AndAsync(_SecondsPass, 1)
                .Then(ThePlayerShouldHaveOneHpAndOneMp)
                .And(ThePlayerShouldNotYetBeAsked)
                .And(ThePlayerShouldNotBeSentBack)
                .AndAsync(_SecondsPass, 90)
                .Then(ThePlayerShouldBeBackWhereTheyEnteredFrom)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallenPlayerStandsUpInARunTheOthersWon()
        {
            await new Spec("A player lying dead when the run is won stands up thirty seconds later instead of lying there until the way home")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)3)
                .AndAsync(ThePlayerDies)
                .And(TheRunIsWon)
                .AndAsync(_SecondsPass, 0)
                .WhenAsync(_SecondsPass, 29)
                .Then(ThePlayerShouldBeDead)
                .AndAsync(_SecondsPass, 1)
                .Then(ThePlayerShouldHaveOneHpAndOneMp)
                .And(ThePlayerShouldNotBeSentBack)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallenPlayerStandsUpInARunThatRanOutOfTime()
        {
            await new Spec("A player lying dead when the clock runs out stands up thirty seconds later")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)3)
                .AndAsync(ThePlayerDies)
                .AndAsync(TheClockRunsOut)
                .WhenAsync(_SecondsPass, 30)
                .Then(ThePlayerShouldHaveOneHpAndOneMp)
                .And(ThePlayerShouldNotBeSentBack)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedRunCostsTheLevelInDignity()
        {
            await new Spec("A player whose time-space failed, by time or by lives, loses their level in dignity and is told so")
                .Given(ThePlayerHas_Dignity, (short)100)
                .And(ThePlayerIsLevel_, (byte)12)
                .WhenAsync(TheFailureIsCharged)
                .Then(ThePlayerShouldHave_Dignity, (short)88)
                .And(ThePlayerShouldBeToldTheDignityChangedBy_, -12)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedRunCostsANewCharacterNoDignity()
        {
            await new Spec("A player below level 10 whose time-space failed keeps their dignity")
                .Given(ThePlayerHas_Dignity, (short)0)
                .And(ThePlayerIsLevel_, (byte)9)
                .WhenAsync(TheFailureIsCharged)
                .Then(ThePlayerShouldHave_Dignity, (short)0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedRunCostsAtMostFiftyDignity()
        {
            await new Spec("A player above level 50 whose time-space failed loses 50 dignity")
                .Given(ThePlayerHas_Dignity, (short)100)
                .And(ThePlayerIsLevel_, (byte)70)
                .WhenAsync(TheFailureIsCharged)
                .Then(ThePlayerShouldHave_Dignity, (short)50)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARandomCellIsAWalkableCellOfTheRoom()
        {
            await new Spec("A room too small to keep clear of its doors still gives a walkable cell")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)1)
                .Then(ARandomCellShouldBeWalkable)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARandomCellFindsTheOnlyWalkableCell()
        {
            await new Spec("A room whose only walkable cell is off the corner still gives that cell")
                .GivenAsync(ATimeSpaceWith_Lives, (byte)1)
                .And(OnlyCell_2_3IsWalkable)
                .Then(ARandomCellShouldBe_, 2, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AKeyPlacedAnywhereLiesOnAWalkableCellOfTheRoom()
        {
            await new Spec("A key placed anywhere in a room whose only walkable cell is (2, 3) lies on that cell")
                .GivenAsync(ATimeSpaceRunOf_, (IInstanceScript)new KeyScript())
                .And(OnlyCell_2_3IsWalkable)
                .WhenAsync(TheRunHasStarted)
                .Then(TheKeyShouldLieAt_, 2, 3)
                .ExecuteAsync();
        }

        private void TheKeyShouldLieAt_(int x, int y)
        {
            var key = _session.Character.MapInstance.Buttons[1];
            Assert.AreEqual(ButtonKind.Key, key.Kind);
            Assert.AreEqual((short)x, key.PositionX);
            Assert.AreEqual((short)y, key.PositionY);
            Assert.IsTrue(_session.Character.MapInstance.Map.IsWalkable(key.PositionX, key.PositionY));
        }

        private void OnlyCell_2_3IsWalkable()
        {
            var data = _session.Character.MapInstance.Map.Data;
            for (var i = 4; i < data.Length; i++)
            {
                data[i] = 1;
            }

            data[4 + 3 * 4 + 2] = 0;
        }

        private void ARandomCellShouldBe_(int x, int y) => Assert.AreEqual(new Spot((short)x, (short)y), _run.RandomCell(1));

        private void ARandomCellShouldBeWalkable()
        {
            var cell = _run.RandomCell(1);
            Assert.IsTrue(_session.Character.MapInstance.Map.IsWalkable(cell.X, cell.Y));
        }

        private Task ATimeSpaceWith_Lives(byte lives) => ATimeSpaceRunOf_(new Script(lives));

        private Task ATimeSpaceRunOf_(IInstanceScript script)
        {
            var room = World.CreateTimeSpaceRoom();
            room.Sessions = _roomSessions.Object;
            _run = World.CreateInstanceRun(
                World.CreateTimeSpaceRunHost(new GameObject.Services.ScriptedInstanceService.ScriptedInstance { ScriptedInstanceId = 1, MapId = 1, Logic = script }),
                script,
                new Dictionary<int, MapInstance> { [1] = room });
            GameObject.Services.MapChangeService.MapChangeService.MovePlayer(_session, _session.Character.MapInstance, room, null, null);
            World.SessionRegistry.UpdateCharacter(_session.Channel?.Id ?? string.Empty, _session.Character.CharacterId, room.MapInstanceId);
            _instances.Setup(s => s.GetRun(room.MapInstanceId)).Returns(_run);
            return Task.CompletedTask;
        }

        private Task TheRunHasStarted() => _run.StartAsync();

        private Task ATimeSpaceWithRooms() => ATimeSpaceRunOf_(new RoomScript());

        private void ThePlayerCarries_Seeds(short amount) =>
            _session.Character.Hold(new ItemInstance(new Item { VNum = SeedOfPower, Type = NoscorePocketType.Main, Material = MaterialType.SeedOfPower }) { Amount = amount },
                NoscorePocketType.Main, 0);

        private void ThePlayerShouldBeToldTheSeedsWereUsed()
        {
            var say = _session.LastPackets.OfType<SayiPacket>().Single(packet => packet.Message == Game18NConstString.YouHaveUsed);
            CollectionAssert.AreEqual(new long[] { SeedOfPower, 5 }, say.Game18NArguments.Select(Convert.ToInt64).ToArray());
        }

        private static readonly CardDto WaitingTime = new() { CardId = 61, Duration = 10, Trigger = CardTrigger.MissionEnded };

        private void TheMissionWaitingTimeIsACard() =>
            _cards.Setup(c => c.GetTriggeredCard(CardTrigger.MissionEnded)).Returns(WaitingTime);

        private void TheWaitingTimeShouldBeOnThePlayer()
        {
            var characterId = _session.Character.CharacterId;
            _buffs.Verify(b => b.ApplyAsync(
                It.Is<IAliveEntity>(e => e.VisualId == characterId), WaitingTime, It.IsAny<IReadOnlyList<BCardDto>>(),
                It.IsAny<IAliveEntity?>(), It.IsAny<int>()), Times.Once);
        }

        private void ThePlayerShouldBeToldSeedsAreMissing()
        {
            Assert.AreEqual(Game18NConstString.NotEnoughSeedOfPower, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
            Assert.AreEqual(Game18NConstString.NeedFivePowerSeed, _session.LastPackets.OfType<InfoiPacket>().Single().Message);
        }

        private void ThePlayerShouldCarry_Seeds(int amount) =>
            Assert.AreEqual(amount, _session.Character.Inventory.CountItem(SeedOfPower));

        private void TheBagAndTheParcelBoxAreFull()
        {
            World.WorldConfiguration.Value.BackpackSize = 0;
            World.WorldConfiguration.Value.EtcAdditionalSlots = 0;
            World.WorldConfiguration.Value.ParcelBoxSize = 0;
        }

        private async Task _SeedsShouldComeByParcelAsync(short amount)
        {
            var mail = (await World.MailDao.LoadAllAsync()).Single(m => m.ReceiverId == _session.Character.CharacterId);
            var item = (await World.ItemInstanceDao.Where(i => i.Id == mail.ItemInstanceId).ToListAsync()).Single().NotNull();
            Assert.AreEqual((SeedOfPower, amount), (item.ItemVNum, item.Amount));
        }

        private async Task NothingShouldComeByParcelAsync() => Assert.IsFalse((await World.MailDao.LoadAllAsync()).Any());

        private async Task ThePlayerConfirmsTheStart() => Assert.IsTrue(await _run.ConfirmStartAsync(_session, () => Task.CompletedTask));

        private void TheRunIsOnADoubledClock() => _run.ClockScale = 2;

        private void TheRunLoses_Seconds(int seconds) => _run.AddClockTime(TimeSpan.FromSeconds(-seconds));

        private void TheRunIsWon() => _run.Succeed();

        private void ThePlayerHas_Dignity(short dignity)
        {
            _session.Character.Dignity = dignity;
        }

        private void ThePlayerIsLevel_(byte level)
        {
            _session.Character.Level = level;
        }

        private async Task ThePlayerDies()
        {
            await TheRunHasStarted();
            _session.LastPackets.Clear();
            _session.Character.IsAlive = false;
            _session.Character.Hp = 0;
            await _run.PlayerDownAsync(_session.Character);
        }

        private async Task AnotherPlayerInTheRunDies()
        {
            var other = await World.CreateSessionAsync();
            other.Character.MapInstance = _session.Character.MapInstance;
            other.Character.IsAlive = false;
            other.Character.Hp = 0;
            await _run.PlayerDownAsync(other.Character);
        }

        private Task ThePlayerAnswersTheRevival()
        {
            _session.LastPackets.Clear();
            return _run.RevivalAnsweredAsync(_session.Character, RevivalType.InPlace);
        }

        private void ThePlayerShouldBeAskedToContinueWith_(Game18NConstString question)
        {
            PacketAssert.AreEqual(_session.Character.GenerateStat(), _session.LastPackets.OfType<StatPacket>().Last());
            PacketAssert.AreEqual(new DlgiPacket
            {
                YesPacket = new RevivalPacket { Type = RevivalType.AtSavePoint },
                NoPacket = new RevivalPacket { Type = RevivalType.AtSavePoint },
                Question = question,
            }, _session.LastPackets.OfType<DlgiPacket>().Single());
        }

        private async Task _SecondsPass(int seconds)
        {
            World.Clock.Advance(Duration.FromSeconds(seconds));
            await _run.TickAsync();
        }

        private void ThePlayerShouldBeShownTheBarsTheRevivalsLeftAndTheDeathEffectInOrder()
        {
            var sent = _session.LastPackets.ToList();
            var stat = sent.FindIndex(p => p is StatPacket);
            var revivals = sent.FindIndex(p => p is MsgiPacket { Message: Game18NConstString.YouCanBeRevivedMoreTime });
            var effect = sent.FindIndex(p => p is EffObPacket);
            Assert.IsTrue(stat >= 0 && stat < revivals && revivals < effect, string.Join(", ", sent.Select(p => p?.GetType().Name)));
            PacketAssert.AreEqual(new EffObPacket { IsVisible = false, EffectId = 4269 }, sent.OfType<EffObPacket>().Single());
        }

        private void TheRoomShouldSeeTheRevivalWith_LivesLeft(int livesLeft)
        {
            var broadcast = _roomSessions.Invocations.SelectMany(call => call.Arguments.OfType<IPacket[]>()).SelectMany(packets => packets);
            PacketAssert.AreEqual(new RevivePacket
            {
                VisualType = VisualType.Player,
                VisualId = _session.Character.VisualId,
                Data = livesLeft,
            }, broadcast.OfType<RevivePacket>().Single());
        }

        private void TheRoomShouldSeeTheRunningScoreReset()
        {
            var broadcast = _roomSessions.Invocations.SelectMany(call => call.Arguments.OfType<IPacket[]>()).SelectMany(packets => packets);
            Assert.AreEqual(0, broadcast.OfType<RnscPacket>().Single().Score);
        }

        private void ThePlayerShouldNotYetBeAsked() => Assert.IsFalse(_session.LastPackets.OfType<DlgiPacket>().Any());

        private void TheMonstersShouldStandStill() => Assert.IsTrue(_session.Character.MapInstance.MonstersStandStill);

        private void TheDeathEffectShouldShow() =>
            PacketAssert.AreEqual(new EffObPacket { IsVisible = false, EffectId = 4269 }, _session.LastPackets.OfType<EffObPacket>().Single());

        private void ThePlayerShouldHaveOneHpAndOneMp()
        {
            Assert.AreEqual(1, _session.Character.Hp);
            Assert.AreEqual(1, _session.Character.Mp);
        }

        private void ThePlayerShouldBeDead() => Assert.IsFalse(_session.Character.IsAlive);

        private void ThePlayerShouldStillBeDown()
        {
            Assert.IsFalse(_session.Character.IsAlive);
            Assert.IsTrue(_run.IsDown(_session.Character.CharacterId));
        }

        private void ThePlayerShouldHaveHalfTheirHpAndMp()
        {
            Assert.AreEqual(Math.Max(1, _session.Character.MaxHp / 2), _session.Character.Hp);
            Assert.AreEqual(Math.Max(1, _session.Character.MaxMp / 2), _session.Character.Mp);
        }

        private async Task TenSecondsPass()
        {
            World.Clock.Advance(Duration.FromSeconds(10));
            await _run.TickAsync();
        }

        private async Task TheClockRunsOut()
        {
            _session.LastPackets.Clear();
            World.Clock.Advance(Duration.FromSeconds(60));
            await _run.TickAsync();
        }

        private async Task TwoMinutesPass()
        {
            World.Clock.Advance(Duration.FromSeconds(110));
            await _run.TickAsync();
        }

        private Task TheFailureIsCharged()
        {
            _session.LastPackets.Clear();
            return World.Create<TimeSpaceFailedHandler>().Handle(new TimeSpaceFailedEvent(_session.Character, 1));
        }

        private void TheFailedScoreShouldShow_(EndStateType state)
        {
            PacketAssert.AreEqual(new ScoreFailedPacket { EndState = state }, _session.LastPackets.OfType<ScoreFailedPacket>().Single());
        }

        private void EachPlayerShouldHave_FailedAttempt(int count)
        {
            var characterId = _session.Character.CharacterId;
            _bus.Verify(b => b.RaiseAsync(It.Is<TimeSpaceFailedEvent>(e => e.Character.CharacterId == characterId && e.TimeSpaceId == 1)),
                Times.Exactly(count));
        }

        private void TheRunsWindowsShouldBeClosedBeforeTheMapChange()
        {
            PacketAssert.AreEqual(new EventPacket { Type = EventPacketType.ClearTimeSpaceUI },
                _session.LastPackets.OfType<EventPacket>().Single());
            _mapChange.Verify(m => m.ChangeMapAsync(_session, It.IsAny<short?>(), It.IsAny<short?>(), It.IsAny<short?>()), Times.Once);
        }

        private void ThePlayerShouldNotBeSentBack()
        {
            _mapChange.Verify(m => m.ChangeMapAsync(_session, It.IsAny<short?>(), It.IsAny<short?>(), It.IsAny<short?>()), Times.Never);
        }

        private async Task ThePlayerLeaves()
        {
            _session.LastPackets.Clear();
            await World.Create<InstanceExitService>().LeaveAsync(_session);
        }

        private async Task ThePlayerLeavesWhileTheRunWaitsForTheirPacket()
        {
            var leaving = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var busy = _run.RunHostAsync(async () =>
            {
                await leaving.Task;
                using (await _session.PacketLock.AcquireAsync())
                {
                }
            });

            using (await _session.PacketLock.AcquireAsync())
            {
                leaving.SetResult();
                await ThePlayerLeaves().WaitAsync(TimeSpan.FromSeconds(10));
            }

            await busy.WaitAsync(TimeSpan.FromSeconds(10));
            await _run.TickAsync();
        }

        private Task ThePlayerLosesTheConnectionAsync()
        {
            _session.Character.IsDisconnecting = true;
            return new TimeSpaceEntryDisconnectHandler(World.Create<InstanceExitService>()).HandleDisconnectAsync(_session);
        }

        private void ThePlayerShouldBeTold_RevivesAreLeft(int lives)
        {
            var told = _session.LastPackets.OfType<MsgiPacket>()
                .Single(packet => packet.Message == Game18NConstString.YouCanBeRevivedMoreTime);
            Assert.AreEqual(lives, Convert.ToInt32(told.Game18NArguments.Single()));
        }

        private void TheRunShouldStillBeGoing()
        {
            Assert.IsNull(_run.EndState);
        }

        private void TheRunShouldHaveBeenGivenUp() => Assert.AreEqual(EndStateType.PartyMemberFailed, _run.EndState);

        private void TheRunShouldHaveRunOutOfLives()
        {
            Assert.AreEqual(EndStateType.LivesExhausted, _run.EndState);
        }

        private void ThePlayerShouldBeAlive()
        {
            Assert.IsTrue(_session.Character.IsAlive);
            Assert.IsFalse(_run.IsDown(_session.Character.CharacterId));
        }

        private void ThePlayerShouldHave_Dignity(short dignity)
        {
            Assert.AreEqual(dignity, _session.Character.Dignity);
        }

        private void ThePlayerShouldBeToldDignityIsAtItsMinimum() =>
            PacketAssert.AreEqual(_session.Character.GenerateSayi(SayColorType.Red, Game18NConstString.DignityMinimum),
                _session.LastPackets.OfType<SayiPacket>().Single(s => s.Message == Game18NConstString.DignityMinimum));

        private void ThePlayerShouldBeToldTheDignityChangedBy_(int change)
        {
            var say = _session.LastPackets.OfType<SayiPacket>().Single(packet => packet.Message == Game18NConstString.DignityReduced);
            Assert.AreEqual(change, Convert.ToInt32(say.Game18NArguments.Single()));
        }

        private void ThePlayerShouldBeBackWhereTheyEnteredFrom()
        {
            var enteredFromMap = _session.Character.MapId;
            _mapChange.Verify(m => m.ChangeMapAsync(_session, enteredFromMap, EnteredFromX, EnteredFromY), Times.Once);
        }
    }
}
