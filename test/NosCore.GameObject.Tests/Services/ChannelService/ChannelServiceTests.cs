//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NodaTime.Testing;
using NosCore.Core;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;
using NosCore.GameObject.Services.AuthService;
using NosCore.GameObject.Services.ChannelService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.MailService;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets.ClientPackets.Movement;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Login;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ChannelService
{
    [TestClass]
    public class ChannelServiceTests
    {
        private TestWorld World;
        private IChannelService Service;
        private Mock<IAuthHub> AuthHub;
        private Mock<IChannelHub> ChannelHub;
        private Mock<ISaveService> SaveService;
        private const int Room = 50;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Session.Character.MapInstance = World.GetBaseMap(1);

            AuthHub = World.Freeze<Mock<IAuthHub>>();
            ChannelHub = World.Freeze<Mock<IChannelHub>>();
            SaveService = World.Freeze<Mock<ISaveService>>();

            SaveService.Setup(s => s.SaveAsync(It.IsAny<ClientSession>()))
                .ReturnsAsync(true);
            AuthHub.Setup(s => s.ReserveChannelChangeAsync(It.IsAny<string>(), It.IsAny<List<long>>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<Guid>()))
                .ReturnsAsync((string _, List<long> channels, int _, bool _, bool _, Guid id) =>
                {
                    ReservationId = id;
                    return channels[0];
                });

            World.Inject(new Channel { ClientName = "world", Host = "127.0.0.1", Port = 1337 });
            Service = World.Create<GameObject.Services.ChannelService.ChannelService>();
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task ASlowDepartureLeavesTheShipItsReconnectWindowEvenIfTheSourceHasGone(bool timedOut)
        {
            var clock = new FakeClock(Instant.FromUnixTimeSeconds(0));
            var places = new AuthCodeService(clock);
            var step = new Mock<ISessionDisconnectHandler>();
            step.SetupGet(h => h.BeforeHandOver).Returns(true);
            step.Setup(h => h.HandleDisconnectAsync(It.IsAny<ClientSession>()))
                .Callback(() => clock.Advance(Duration.FromSeconds(16))).Returns(Task.CompletedTask);
            Session = await World.CreateSessionAsync(disconnectHandlers: [step.Object]);
            await TheSessionClaimedItsAccount();
            BothKindsOfChannelRun();
            Release = () => timedOut
                ? Task.FromException<bool>(new MasterUnavailableException("Unsubscribe", new TimeoutException()))
                : Task.FromResult(false);
            TheReservationTheSaveAndTheReleaseAreRecorded();
            var account = Session.Account.Name;
            var id = Session.SessionId;
            AuthHub.Setup(h => h.ReserveChannelChangeAsync(account, new List<long> { 51 }, id, It.IsAny<bool>(), false, It.IsAny<Guid>()))
                .ReturnsAsync((string _, List<long> _, int _, bool _, bool _, Guid move) =>
                    places.TryReserveChannelChange(account, 51, id, true, [], 1, move) ? 51L : (long?)null);

            await SailingToTheAngelCitadel();

            Assert.IsTrue(Moved);
            CharacterShouldBeSaved();
            TheClientShouldShowTheCrossing();
            CollectionAssert.Contains(Steps, "release");
            clock.Advance(Duration.FromSeconds(14));
            Assert.IsNotNull(places.ConsumeChannelChange(account, 51, id));
            Assert.IsNull(places.ConsumeChannelChange(account, 51, id));
        }

        [TestMethod]
        public async Task MovingToExistingChannelShouldSendPackets()
        {
            await new Spec("Moving to existing channel should send packets")
                .Given(TargetChannelExists)
                .WhenAsync(MovingToChannel)
                .Then(MzPacketShouldBeSent)
                .And(CharacterShouldBeSaved)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MovingToExistingChannelShouldAwaitTheAccountOnThatChannelOnly()
        {
            await new Spec("Moving to existing channel should await the account on that channel only")
                .Given(TargetChannelExists)
                .And(MfaIsValidated)
                .WhenAsync(MovingToChannel)
                .Then(ChannelChangeShouldBeAwaitedOnTargetChannel)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(1, 1337)]
        [DataRow(2, 1339)]
        [DataRow(51, 1338)]
        public async Task AChannelIsPickedByTheNumberPlayersSee(int channelNumber, int port)
        {
            await new Spec("A channel is picked by the number players see")
                .Given(TheLoginServerRegisteredBeforeTheChannels)
                .WhenAsync(MovingToChannelNumber_, channelNumber)
                .Then(ThePlayerShouldBeSentToPort_, port)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANumberNoChannelHasDoesNothing()
        {
            await new Spec("A number no channel has does nothing")
                .Given(TheLoginServerRegisteredBeforeTheChannels)
                .WhenAsync(MovingToChannelNumber_, 3)
                .Then(NoRedirectShouldBeSent)
                .And(CharacterShouldNotBeSaved)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MovingToNonExistentChannelShouldDoNothing()
        {
            await new Spec("Moving to non-existent channel should do nothing")
                .Given(NoChannelsExist)
                .WhenAsync(MovingToChannel)
                .Then(NoRedirectShouldBeSent)
                .And(CharacterShouldNotBeSaved)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MovingToNonWorldServerShouldDoNothing()
        {
            await new Spec("Moving to non-world server should do nothing")
                .Given(OnlyLoginServerExists)
                .WhenAsync(MovingToChannel)
                .Then(NoRedirectShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChangingChannelInGlacernonDoesNotReserveAnOrdinaryChannel()
        {
            await new Spec("Changing channel in Glacernon does not reserve an ordinary channel")
                .Given(ThisIsTheAct4Channel)
                .And(BothKindsOfChannelRun)
                .And(ThePlayerIsInGlacernon)
                .WhenAsync(MovingToChannel)
                .Then(TheSessionShouldStillBeOpen)
                .And(CharacterShouldNotBeSaved)
                .And(NoRedirectShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChangingChannelInGlacernonStillWorksWhenTheOrdinaryChannelsHostIt()
        {
            await new Spec("Changing channel in Glacernon still works when the ordinary channels host it")
                .Given(OnlyThisChannelRuns)
                .And(ThePlayerIsInGlacernon)
                .WhenAsync(MovingToChannelNumber_, 2)
                .Then(ThePlayerShouldBeSentToPort_, 1339)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOrdinaryChannelSendsGlacernonToTheAct4Channel()
        {
            await new Spec("An ordinary channel sends Glacernon to the Act 4 channel")
                .Given(BothKindsOfChannelRun)
                .WhenAsync(AskingWhoHostsGlacernon)
                .Then(TheHostShouldBe_, 51L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOrdinaryChannelKeepsTheOtherMaps()
        {
            await new Spec("An ordinary channel keeps the other maps")
                .Given(BothKindsOfChannelRun)
                .WhenAsync(GoingToAnOrdinaryMap)
                .Then(ThePlayerShouldHaveStayed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WithoutAnAct4ChannelGlacernonStaysHere()
        {
            await new Spec("Without an Act 4 channel Glacernon stays here")
                .Given(TargetChannelExists)
                .WhenAsync(AskingWhoHostsGlacernon)
                .Then(ThisChannelShouldKeepThePlayer)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAct4ChannelOfAnotherServerIsNotUsed()
        {
            await new Spec("An Act 4 channel of another server is not used")
                .Given(OnlyAnotherServerHasAnAct4Channel)
                .WhenAsync(AskingWhoHostsGlacernon)
                .Then(ThisChannelShouldKeepThePlayer)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFullChannelIsNotMovedToAndNothingIsSaved()
        {
            await new Spec("A channel holding its account limit is not moved to, and nothing is saved")
                .GivenAsync(TheDisconnectStepsAreRecorded)
                .And(TargetChannelExists)
                .And(TheTargetChannelIsFull)
                .WhenAsync(MovingToChannel)
                .Then(NoRedirectShouldBeSent)
                .And(CharacterShouldNotBeSaved)
                .And(OnlyTheStepsBeforeTheSaveShouldHaveRun)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AModeratorMovesToAFullChannel()
        {
            await new Spec("A moderator moves to a channel holding its account limit")
                .Given(TargetChannelExists)
                .And(TheTargetChannelIsFull)
                .And(TheAccountIsAModerator)
                .WhenAsync(MovingToChannel)
                .Then(MzPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheAct4ChannelOffersEveryOrdinaryChannelForTheOtherMaps()
        {
            await new Spec("The Act 4 channel sends other maps to whichever ordinary channel the master picks")
                .Given(ThisIsTheAct4Channel)
                .And(BothKindsOfChannelRun)
                .And(TheMasterPicksChannel3)
                .WhenAsync(GoingToAnOrdinaryMap)
                .Then(ThePlayerShouldHaveMoved)
                .And(ThePlayerShouldBeSentToPort_, 1339)
                .And(TheClientShouldShow_, ItModeType.ToPortAlveus)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SomeoneLeavingGlacernonIsLetOntoAFullChannel()
        {
            await new Spec("Someone leaving Glacernon while every ordinary channel is full is let onto one all the same")
                .Given(ThisIsTheAct4Channel)
                .And(BothKindsOfChannelRun)
                .And(TheTargetChannelIsFull)
                .WhenAsync(GoingToAnOrdinaryMap)
                .Then(ThePlayerShouldHaveMoved)
                .And(ThePlayerShouldBeSentToPort_, 1337)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WaitingForTheFirstRefusalDoesNotUseUpThePlaceGrantedOnRetry()
        {
            ThisIsTheAct4Channel();
            BothKindsOfChannelRun();
            AuthHub.Setup(s => s.ReserveChannelChangeAsync(Session.Account.Name, It.IsAny<List<long>>(), Session.SessionId,
                    It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<Guid>()))
                .ReturnsAsync((string _, List<long> channels, int _, bool _, bool ignoreLimit, Guid _) =>
                {
                    World.Clock.AdvanceSeconds(8);
                    return ignoreLimit ? channels[0] : (long?)null;
                });

            await GoingToAnOrdinaryMap();

            ThePlayerShouldHaveMoved();
            ThePlayerShouldBeSentToPort_(1337);
        }

        [TestMethod]
        public async Task AFullAct4ChannelTakesNobodyMore()
        {
            await new Spec("A full Act 4 channel takes nobody more")
                .Given(BothKindsOfChannelRun)
                .And(TheTargetChannelIsFull)
                .WhenAsync(EnteringGlacernon)
                .Then(ThePlayerShouldHaveStayed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheAct4ChannelKeepsGlacernon()
        {
            await new Spec("The Act 4 channel keeps Glacernon")
                .Given(ThisIsTheAct4Channel)
                .And(BothKindsOfChannelRun)
                .WhenAsync(AskingWhoHostsGlacernon)
                .Then(ThisChannelShouldKeepThePlayer)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MovingToAMapOnAnotherChannelSavesThePlayerThere()
        {
            await new Spec("Moving to a map on another channel saves the player there")
                .Given(BothKindsOfChannelRun)
                .WhenAsync(SailingToTheAngelCitadel)
                .Then(TheCharacterShouldStandInTheAngelCitadel)
                .And(TheClientShouldShowTheCrossing)
                .And(CharacterShouldBeSaved)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GlacernonOnAnOrdinaryChannelSendsThePlayerToTheAct4Channel()
        {
            await new Spec("Glacernon on an ordinary channel sends the player to the Act 4 channel")
                .Given(BothKindsOfChannelRun)
                .WhenAsync(EnteringGlacernon)
                .Then(ThePlayerShouldHaveMoved)
                .And(TheClientShouldShow_, ItModeType.ToAct4)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeavingGlacernonReconnectsToThisChannelWhenItHostsBoth()
        {
            await new Spec("Leaving Glacernon reconnects to this channel when it hosts both")
                .Given(OnlyThisChannelRuns)
                .And(ThePlayerIsInGlacernon)
                .WhenAsync(GoingToAnOrdinaryMap)
                .Then(ThePlayerShouldHaveMovedTo_, 2L)
                .And(TheClientShouldShow_, ItModeType.ToPortAlveus)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MovingBetweenOrdinaryMapsKeepsTheConnection()
        {
            await new Spec("Moving between ordinary maps keeps the connection")
                .Given(OnlyThisChannelRuns)
                .WhenAsync(GoingToAnOrdinaryMap)
                .Then(ThePlayerShouldHaveStayed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MovingInsideGlacernonKeepsTheConnection()
        {
            await new Spec("Moving inside Glacernon keeps the connection")
                .Given(OnlyThisChannelRuns)
                .And(ThePlayerIsInGlacernon)
                .WhenAsync(EnteringGlacernon)
                .Then(ThePlayerShouldHaveStayed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnInstanceNeverLeavesTheChannel()
        {
            await new Spec("An instance never leaves the channel")
                .Given(BothKindsOfChannelRun)
                .WhenAsync(EnteringAnAct4Instance)
                .Then(ThePlayerShouldHaveStayed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedCancellationCannotHideASaveError()
        {
            TargetChannelExists();
            var failure = new InvalidOperationException();
            SaveService.Setup(s => s.SaveAsync(Session)).ThrowsAsync(failure);
            AuthHub.Setup(h => h.CancelChannelChangeAsync(Session.Account.Name, It.IsAny<Guid>()))
                .ThrowsAsync(new MasterUnavailableException("CancelChannelChange"));

            Assert.AreSame(failure, await Assert.ThrowsExactlyAsync<InvalidOperationException>(MovingToChannel));
            TheReservationShouldBeCancelled();
        }

        [TestMethod]
        public async Task RetryingAfterAFailedSaveUsesAnotherReservation()
        {
            TargetChannelExists();
            TheSaveFails();
            await MovingToChannel();
            TheReservationShouldBeCancelled();
            var first = ReservationId;

            await MovingToChannel();

            Assert.AreNotEqual(first, ReservationId);
            TheReservationShouldBeCancelled();
        }

        [TestMethod]
        public async Task AFailedSaveKeepsThePlayerOnThisChannel()
        {
            await new Spec("A failed save keeps the player on this channel")
                .Given(BothKindsOfChannelRun)
                .And(ThePlayerStandsInPortAlveus)
                .And(TheSaveFails)
                .WhenAsync(SailingToTheAngelCitadel)
                .Then(ThePlayerShouldHaveStayed)
                .And(TheCharacterShouldStillStandInPortAlveus)
                .And(TheReservationShouldBeCancelled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARewardBeingPaidIsSavedBeforeThePlayerMoves()
        {
            await new Spec("A player who changes channel while a reward is paid out is saved only once they have it")
                .Given(TargetChannelExists)
                .And(ARewardIsBeingPaid)
                .WhenAsync(MovingToChannelWhileTheRewardIsPaid)
                .Then(MzPacketShouldBeSent)
                .And(TheRewardShouldHaveBeenPaidBeforeTheSave)
                .And(NoMoreCanBeOwed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATimedOutReservationLeavesThePlayerOnThisChannel()
        {
            TargetChannelExists();
            AuthHub.Setup(h => h.ReserveChannelChangeAsync(Session.Account.Name, It.IsAny<List<long>>(), Session.SessionId,
                    It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<Guid>()))
                .ThrowsAsync(new MasterUnavailableException("ReserveChannelChange"));

            await Assert.ThrowsExactlyAsync<MasterUnavailableException>(MovingToChannel);

            CharacterShouldNotBeSaved();
            MoreCanBeOwed();
            Assert.IsFalse(Session.IsClosing);
        }

        [TestMethod]
        public async Task APlayerWhoStaysAfterAFailedMoveCanStillBeRewarded()
        {
            await new Spec("A player whose change of channel fell through is still paid their next reward")
                .Given(TargetChannelExists)
                .And(TheSaveFails)
                .WhenAsync(MovingToChannel)
                .Then(MoreCanBeOwed)
                .ExecuteAsync();
        }

        private readonly TaskCompletionSource _reward = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool? _paidWhenSaved;

        private void ARewardIsBeingPaid()
        {
            Session.Departure.WaitFor(_reward.Task);
            SaveService.Setup(s => s.SaveAsync(It.IsAny<ClientSession>()))
                .Callback(() => _paidWhenSaved = _reward.Task.IsCompleted).ReturnsAsync(true);
        }

        private async Task MovingToChannelWhileTheRewardIsPaid()
        {
            var moving = MovingToChannel();
            await Task.Delay(50);
            _reward.SetResult();
            await moving;
        }

        private void TheRewardShouldHaveBeenPaidBeforeTheSave() => Assert.AreEqual(true, _paidWhenSaved);

        private void NoMoreCanBeOwed() => Assert.IsFalse(Session.Departure.WaitFor(Task.CompletedTask));

        private void MoreCanBeOwed() => Assert.IsTrue(Session.Departure.WaitFor(Task.CompletedTask));

        [TestMethod]
        public async Task GlacernonStaysHereWhenThePlayerCannotBeSaved()
        {
            await new Spec("Glacernon stays here when the player cannot be saved")
                .Given(BothKindsOfChannelRun)
                .And(TheSaveFails)
                .WhenAsync(EnteringGlacernon)
                .Then(ThePlayerShouldHaveStayed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheClientIsToldToReconnectOnlyOnceThePlayerIsSaved()
        {
            await new Spec("The client is told to reconnect only once the player is saved")
                .Given(TargetChannelExists)
                .And(TheSaveFails)
                .WhenAsync(MovingToChannel)
                .Then(NoRedirectShouldBeSent)
                .And(TheReservationShouldBeCancelled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePlaceIsReservedAndTheAccountReleasedBeforeTheClientIsToldToReconnect()
        {
            await new Spec("The place is reserved before the save and the account released before the client is told to reconnect")
                .GivenAsync(TheDisconnectStepsAreRecorded)
                .AndAsync(TheSessionClaimedItsAccount)
                .And(BothKindsOfChannelRun)
                .And(TheReservationTheSaveAndTheReleaseAreRecorded)
                .WhenAsync(SailingToTheAngelCitadel)
                .Then(ThePlaceShouldBeReservedThenSavedThenReleasedBeforeAnyMz)
                .And(TheClientShouldShowTheCrossing)
                .AndAsync(TheRestShouldRunOnceTheConnectionCloses)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(true, true, false)]
        [DataRow(false, true, false)]
        [DataRow(true, false, false)]
        [DataRow(false, false, false)]
        [DataRow(false, false, true)]
        public async Task AMapCanKeepRunningWhenARefundArrivesDuringTheSave(bool saved, bool disconnecting, bool signedInAgain)
        {
            BothKindsOfChannelRun();
            Session.Account.PlaySessionId = Guid.NewGuid();
            var map = World.GetBaseMap(1);
            var parcels = World.Create<IParcelPostService>();
            var reward = World.GenerateItemProvider().Create(1012, 1);
            var writing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var finish = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            SaveService.Setup(s => s.SaveAsync(Session)).Callback(() => writing.SetResult()).Returns(finish.Task);
            SaveService.Setup(s => s.SaveAsync(Session, It.IsAny<Func<Task<bool>>>()))
                .Returns((ClientSession _, Func<Task<bool>> store) => store());

            var moving = map.Executor.RunHandlerAsync(SailingToTheAngelCitadel);
            await writing.Task.WaitAsync(TimeSpan.FromSeconds(5));
            if (disconnecting)
            {
                Session.Life.TryFire(SessionTrigger.Close);
                Session.Character.IsDisconnecting = true;
            }

            var mailing = map.Executor.RunAsync(() => parcels.RefundAsync(Session.Character, reward, 1));
            try
            {
                await map.Executor.RunAsync(() => Task.CompletedTask).WaitAsync(TimeSpan.FromSeconds(5));
                await mailing.WaitAsync(TimeSpan.FromSeconds(5));
                await parcels.RetryAsync().WaitAsync(TimeSpan.FromSeconds(5));
                Assert.AreEqual(1, parcels.Held.Count);
                Assert.IsEmpty(await World.MailDao.LoadAllAsync());
            }
            finally
            {
                finish.SetResult(saved);
                await Task.WhenAll(moving, mailing).WaitAsync(TimeSpan.FromSeconds(5));
            }

            if (signedInAgain)
            {
                Session.Account.PlaySessionId = Guid.NewGuid();
            }

            await parcels.RetryAsync();
            await parcels.RetryAsync();

            Assert.AreEqual(saved, Moved);
            SaveService.Verify(s => s.SaveAsync(Session, It.IsAny<Func<Task<bool>>>()), saved || signedInAgain ? Times.Never() : Times.Once());
            if (signedInAgain)
            {
                Assert.IsEmpty(await World.MailDao.LoadAllAsync());
                Assert.AreEqual(1, parcels.Held.Count);
                return;
            }

            Assert.AreEqual(Session.Character.CharacterId, (await World.MailDao.LoadAllAsync()).Single().ReceiverId);
            Assert.IsEmpty(parcels.Held);
        }

        [TestMethod]
        public async Task AStalledReservationDoesNotHoldUpTheGroupOrTheTimeSpace()
        {
            var chest = World.Freeze<Mock<ITimeSpaceRewardService>>();
            var checkedChest = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var refund = World.Freeze<Mock<IInstanceExitService>>();
            var group = World.Freeze<Mock<IGroupLeaveService>>();
            var reserving = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var reserved = new TaskCompletionSource<long?>(TaskCreationOptions.RunContinuationsAsynchronously);
            Session = await World.CreateSessionAsync(disconnectHandlers:
                [World.Create<GroupDisconnectHandler>(), World.Create<TimeSpaceChestDisconnectHandler>(), World.Create<TimeSpaceEntryDisconnectHandler>()]);
            SaveService.Setup(s => s.SaveAsync(Session, It.IsAny<Func<Task<bool>>>()))
                .Returns((ClientSession _, Func<Task<bool>> store) => store());
            var parcels = World.Create<IParcelPostService>();
            var reward = World.GenerateItemProvider().Create(1012, 1);
            chest.Setup(c => c.OpenChestAsync(Session)).Returns(async () =>
            {
                await parcels.SendAsync(Session.Character, reward, reward.Amount);
                checkedChest.TrySetResult();
                return true;
            });
            TargetChannelExists();
            AuthHub.Setup(h => h.ReserveChannelChangeAsync(Session.Account.Name, It.IsAny<List<long>>(), Session.SessionId,
                It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<Guid>())).Callback(() => reserving.SetResult()).Returns(reserved.Task);

            var move = MovingToChannel();
            await reserving.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var closing = Session.OnDisconnectedAsync();
            try
            {
                await checkedChest.Task.WaitAsync(SessionPacketLock.DisconnectTimeout + TimeSpan.FromSeconds(5));
                Assert.IsFalse(closing.IsCompleted);
                Assert.IsTrue(Session.HasPlayerEntity);
                Assert.AreEqual(Session.Character.CharacterId, (await World.MailDao.LoadAllAsync()).Single().ReceiverId);
                SaveService.Verify(s => s.SaveAsync(Session, It.IsAny<Func<Task<bool>>>()), Times.Once);
            }
            finally
            {
                reserved.SetResult(null);
                await Task.WhenAll(move, closing).WaitAsync(TimeSpan.FromSeconds(5));
            }

            group.Verify(g => g.LeaveAsync(It.IsAny<PlayerComponentBundle>()), Times.Once);
            chest.Verify(c => c.OpenChestAsync(Session), Times.Once);
            refund.Verify(e => e.ReturnEntryItemsAsync(Session), Times.Once);
            CharacterShouldNotBeSaved();
        }

        [TestMethod]
        public async Task AChestReadyOnlyAfterTheHandOverSaveIsCheckedOnDisconnect()
        {
            var chest = World.Freeze<Mock<ITimeSpaceRewardService>>();
            Session = await World.CreateSessionAsync(disconnectHandlers: [World.Create<TimeSpaceChestDisconnectHandler>()]);
            TargetChannelExists();
            await MovingToChannel();
            var opened = false;
            chest.Setup(c => c.OpenChestAsync(Session)).ReturnsAsync(() => opened = true);

            await Session.OnDisconnectedAsync();

            chest.Verify(c => c.OpenChestAsync(Session), Times.Once);
            Assert.IsTrue(opened);
        }

        [TestMethod]
        public async Task AFailedChannelChangeLeavesTheChestForThePlayerToOpen()
        {
            var chest = World.Freeze<Mock<ITimeSpaceRewardService>>();
            Session = await World.CreateSessionAsync(disconnectHandlers: [World.Create<TimeSpaceChestDisconnectHandler>()]);
            chest.Setup(c => c.OpenChestAsync(Session)).ReturnsAsync(true);
            TargetChannelExists();
            TheSaveFails();

            await MovingToChannel();

            chest.Verify(c => c.OpenChestAsync(Session), Times.Never);
            Assert.IsFalse(Session.IsClosing);
        }

        [TestMethod]
        public async Task AFailedChannelChangeDoesNotReopenTheOldShop()
        {
            Session = await World.CreateSessionAsync(disconnectHandlers: [World.Create<ShopDisconnectHandler>()]);
            TargetChannelExists();
            TheSaveFails();
            var shop = new GameObject.Services.ShopService.Shop();
            Assert.IsTrue(Session.Character.TryOpenShop(shop));

            await MovingToChannel();

            Assert.IsTrue(shop.IsClosed);
            Assert.IsNull(Session.Character.Shop);
            Assert.IsFalse(Session.IsClosing);
        }

        [TestMethod]
        public async Task AFailedSaveDoesNotSkipTheStepsAtTheNextDisconnect()
        {
            await new Spec("A failed save does not skip the steps at the next disconnect")
                .GivenAsync(TheDisconnectStepsAreRecorded)
                .And(TargetChannelExists)
                .And(TheSaveFails)
                .AndAsync(MovingToChannel)
                .WhenAsync(TheConnectionCloses)
                .Then(AllStepsShouldHaveRunOnTheSecondDeparture)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APacketArrivingDuringTheSaveIsNotHandledBehindTheHandOver()
        {
            await new Spec("A packet arriving during the save is not handled behind the hand-over")
                .GivenAsync(ThePlayerSendsPulses)
                .And(BothKindsOfChannelRun)
                .And(TheSaveIsSlow)
                .When(TheShipSailsFromOutsideThePlayersPackets)
                .AndAsync(APulseArrivesDuringTheSave)
                .AndAsync(TheSaveFinishes)
                .Then(ThePulseShouldNotHaveRun)
                .And(TheClientShouldShowTheCrossing)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APacketArrivingDuringAFailedSaveStillRuns()
        {
            await new Spec("A packet arriving during a failed save still runs")
                .GivenAsync(ThePlayerSendsPulses)
                .And(BothKindsOfChannelRun)
                .And(TheSaveFails)
                .And(TheSaveIsSlow)
                .When(TheShipSailsFromOutsideThePlayersPackets)
                .AndAsync(APulseArrivesDuringTheSave)
                .AndAsync(TheSaveFinishes)
                .Then(ThePulseShouldHaveRun)
                .And(ThePlayerShouldHaveStayed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APacketStillRunningKeepsThePlayerOnThisChannel()
        {
            await new Spec("A packet still running when the wait runs out keeps the player on this channel")
                .Given(BothKindsOfChannelRun)
                .And(ThePlayerStandsInPortAlveus)
                .AndAsync(APacketOfThePlayersKeepsRunning)
                .WhenAsync(TheShipSailsWhileItRuns)
                .Then(ThePlayerShouldHaveStayed)
                .And(TheCharacterShouldStillStandInPortAlveus)
                .And(CharacterShouldNotBeSaved)
                .And(TheSessionShouldStillBeOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task ADisconnectDuringTheReservationAbortsLandingAndStopsLocalMapEntry(bool byShip)
        {
            BothKindsOfChannelRun();
            AuthHub.Setup(h => h.ReserveChannelChangeAsync(Session.Account.Name, new List<long> { 51 }, Session.SessionId,
                    It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<Guid>()))
                .Callback((string _, List<long> _, int _, bool _, bool _, Guid id) =>
                {
                    ReservationId = id;
                    Session.Life.TryFire(SessionTrigger.Close);
                })
                .ReturnsAsync(51);

            if (byShip)
            {
                await SailingToTheAngelCitadel();
            }
            else
            {
                await EnteringGlacernon();
            }

            ThePlayerShouldHaveStayed();
            CharacterShouldNotBeSaved();
            TheReservationShouldBeCancelled();
        }

        [TestMethod]
        public async Task ASessionAlreadyHandedOverIsNotMovedAgain()
        {
            await new Spec("A session already handed over is not moved again")
                .Given(BothKindsOfChannelRun)
                .AndAsync(SailingToTheAngelCitadel)
                .WhenAsync(SailingToTheAngelCitadel)
                .Then(ThePlayerShouldHaveMoved)
                .And(CharacterShouldBeSaved)
                .And(TheClientShouldShowTheCrossing)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASuccessfulMoveSavesTheDestination()
        {
            await new Spec("A successful move saves the destination")
                .Given(BothKindsOfChannelRun)
                .And(ThePlayerStandsInPortAlveus)
                .And(TheSavedPlaceIsRecorded)
                .WhenAsync(SailingToTheAngelCitadel)
                .Then(ThePlayerShouldHaveMoved)
                .And(TheAngelCitadelShouldHaveBeenSaved)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AStepTakenDuringAFailedSaveIsNotUndone()
        {
            await new Spec("A step taken during a failed save is not undone")
                .Given(BothKindsOfChannelRun)
                .And(ThePlayerStandsInPortAlveus)
                .And(TheSaveFailsAfterAStepToAnotherSpot)
                .WhenAsync(SailingToTheAngelCitadel)
                .Then(ThePlayerShouldHaveStayed)
                .And(TheCharacterShouldStandOnTheNewSpotInPortAlveus)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AStepTakenWhileTheMoveWaitsForThePacketsIsNotUndone()
        {
            await new Spec("A step taken while the move waits for the packets is not undone")
                .Given(BothKindsOfChannelRun)
                .And(ThePlayerStandsInPortAlveus)
                .And(TheSaveFails)
                .AndAsync(APacketOfThePlayersKeepsRunning)
                .WhenAsync(TheShipSailsAndWaitsForThePacket)
                .And(ThePlayerStepsToAnotherSpotInPortAlveus)
                .AndAsync(ThePacketFinishes)
                .Then(TheDestinationShouldNotHaveBeenWrittenDuringTheWait)
                .And(ThePlayerShouldHaveStayed)
                .And(TheCharacterShouldStandOnTheNewSpotInPortAlveus)
                .ExecuteAsync();
        }

        private (short MapId, short MapX, short MapY) PlaceDuringTheWait;

        // Called on this flow, the move runs up to the packet lock before handing back its task.
        private async Task TheShipSailsAndWaitsForThePacket()
        {
            var act4 = (await ChannelHub.Object.GetCommunicationChannels()).Single(c => c.IsAct4);
            Sailing = Service.MoveToMapAsync(Session, act4, ItModeType.ShipToAct4, 130, 12, 38);
            Assert.IsFalse(Sailing.IsCompleted);
            PlaceDuringTheWait = (Session.Character.MapId, Session.Character.MapX, Session.Character.MapY);
        }

        private void ThePlayerStepsToAnotherSpotInPortAlveus()
        {
            Session.Character.PositionX = 60;
            Session.Character.PositionY = 55;
        }

        private async Task ThePacketFinishes()
        {
            PacketDone.SetResult();
            Moved = await Sailing.WaitAsync(TimeSpan.FromSeconds(5));
        }

        private void TheDestinationShouldNotHaveBeenWrittenDuringTheWait() =>
            Assert.AreEqual((TestWorld.ShopMapId, (short)50, (short)42), PlaceDuringTheWait);

        private void TheCharacterShouldStandOnTheNewSpotInPortAlveus()
        {
            Assert.AreEqual(TestWorld.ShopMapId, Session.Character.MapId);
            Assert.AreEqual((short)60, Session.Character.MapX);
            Assert.AreEqual((short)55, Session.Character.MapY);
        }

        private (short MapId, short MapX, short MapY)? SavedPlace;

        private void TheSavedPlaceIsRecorded()
        {
            SaveService.Setup(s => s.SaveAsync(It.IsAny<ClientSession>()))
                .Callback(() => SavedPlace = (Session.Character.MapId, Session.Character.MapX, Session.Character.MapY))
                .ReturnsAsync(true);
        }

        private void TheAngelCitadelShouldHaveBeenSaved() =>
            Assert.AreEqual(((short)130, (short)12, (short)38), SavedPlace);

        private void TheSaveFailsAfterAStepToAnotherSpot()
        {
            SaveService.Setup(s => s.SaveAsync(It.IsAny<ClientSession>()))
                .Callback(ThePlayerStepsToAnotherSpotInPortAlveus)
                .ReturnsAsync(false);
        }

        private readonly TaskCompletionSource PacketDone = new(TaskCreationOptions.RunContinuationsAsynchronously);

        // Taken on a flow of its own, so the move does not see the hold as its own.
        private async Task APacketOfThePlayersKeepsRunning()
        {
            var held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _ = Task.Run(async () =>
            {
                using (await Session.PacketLock.AcquireAsync())
                {
                    held.SetResult();
                    await PacketDone.Task;
                }
            });
            await held.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }

        private async Task TheShipSailsWhileItRuns()
        {
            try
            {
                await Task.Run(SailingToTheAngelCitadel).WaitAsync(SessionPacketLock.DisconnectTimeout + TimeSpan.FromSeconds(10));
            }
            finally
            {
                PacketDone.TrySetResult();
            }
        }

        private void TheSessionShouldStillBeOpen()
        {
            Assert.IsFalse(Session.IsClosing);
            Assert.IsFalse(Session.IsHandedOver);
            AuthHub.Verify(s => s.ReserveChannelChangeAsync(It.IsAny<string>(), It.IsAny<List<long>>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<Guid>()), Times.Never);
        }

        private readonly TaskCompletionSource SaveStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<bool> SaveDone = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool SaveSucceeds = true;
        private int Pulses;
        private Task<bool> Sailing;
        private Task PulseHandling;

        private async Task ThePlayerSendsPulses()
        {
            Session = await World.CreateSessionAsync(new List<IPacketHandler> { new CountingPulseHandler(() => Pulses++) });
            Session.Character.MapInstance = World.GetBaseMap(1);
            Session.KeepAlive.LastIdentity = 1;
        }

        private void TheSaveIsSlow()
        {
            SaveService.Setup(s => s.SaveAsync(It.IsAny<ClientSession>()))
                .Returns(() =>
                {
                    SaveStarted.TrySetResult();
                    return SaveDone.Task;
                });
        }

        private void TheShipSailsFromOutsideThePlayersPackets()
        {
            Sailing = Task.Run(async () =>
            {
                var act4 = (await ChannelHub.Object.GetCommunicationChannels()).Single(c => c.IsAct4);
                return await Service.MoveToMapAsync(Session, act4, ItModeType.ShipToAct4, 130, 12, 38);
            });
        }

        private async Task APulseArrivesDuringTheSave()
        {
            await SaveStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            PulseHandling = Session.HandlePacketsAsync(new[]
            {
                new PulsePacket { Header = "pulse", KeepAliveId = 2, Tick = 60 }
            }, true);
        }

        private async Task TheSaveFinishes()
        {
            SaveDone.SetResult(SaveSucceeds);
            Moved = await Sailing.WaitAsync(TimeSpan.FromSeconds(5));
            await PulseHandling.WaitAsync(TimeSpan.FromSeconds(5));
        }

        private void ThePulseShouldNotHaveRun() => Assert.AreEqual(0, Pulses);

        private void ThePulseShouldHaveRun() => Assert.AreEqual(1, Pulses);

        private sealed class CountingPulseHandler(Action counted) : PacketHandler<PulsePacket>, IWorldPacketHandler
        {
            public override Task ExecuteAsync(PulsePacket packet, ClientSession clientSession)
            {
                counted();
                return Task.CompletedTask;
            }
        }

        private Guid ReservationId;
        private readonly List<string> Steps = new();
        private Func<Task<bool>> Release = () => Task.FromResult(true);

        private async Task TheDisconnectStepsAreRecorded()
        {
            ISessionDisconnectHandler Step(int order)
            {
                var handler = new Mock<ISessionDisconnectHandler>();
                handler.SetupGet(h => h.Order).Returns(order);
                handler.SetupGet(h => h.BeforeHandOver).CallBase();
                handler.Setup(h => h.HandleDisconnectAsync(It.IsAny<ClientSession>()))
                    .Callback(() => Steps.Add(order.ToString()))
                    .Returns(Task.CompletedTask);
                return handler.Object;
            }

            World.Freeze<Mock<IGroupLeaveService>>().Setup(g => g.LeaveAsync(It.IsAny<PlayerComponentBundle>()))
                .Callback(() => Steps.Add("leave group")).Returns(Task.CompletedTask);
            World.Freeze<Mock<IInstanceExitService>>().Setup(e => e.ReturnEntryItemsAsync(It.IsAny<ClientSession>()))
                .Callback(() => Steps.Add("refund")).Returns(Task.CompletedTask);
            Session = await World.CreateSessionAsync(disconnectHandlers:
                [World.Create<TimeSpaceEntryDisconnectHandler>(), Step(-1), Step(0), World.Create<GroupDisconnectHandler>(), Step(-2)]);
        }

        private void OnlyTheStepsBeforeTheSaveShouldHaveRun() => CollectionAssert.AreEqual(new List<string> { "-2", "-1" }, Steps);

        private Task TheConnectionCloses() => Session.OnDisconnectedAsync();

        private void AllStepsShouldHaveRunOnTheSecondDeparture() =>
            CollectionAssert.AreEqual(new List<string> { "-2", "-1", "leave group", "refund", "-2", "-1", "0" }, Steps);

        private async Task TheRestShouldRunOnceTheConnectionCloses()
        {
            await Session.OnDisconnectedAsync();
            CollectionAssert.AreEqual(new List<string> { "-2", "-1", "reserve", "save", "release", "leave group", "refund", "0" }, Steps);
        }

        private async Task TheSessionClaimedItsAccount()
        {
            World.PubSubHub.Setup(h => h.SubscribeAsync(It.IsAny<Subscriber>())).ReturnsAsync(true);
            Assert.IsTrue(await Session.Auth.ClaimAsync(Session.SessionId, Session.Account));
        }

        private void TheReservationTheSaveAndTheReleaseAreRecorded()
        {
            World.PubSubHub.Setup(h => h.UnsubscribeAsync(Session.SessionId, It.IsAny<Guid>()))
                .Callback(() => Steps.Add(Session.LastPackets.OfType<MzPacket>().Any() ? "release after mz" : "release"))
                .Returns(Release);
            AuthHub.Setup(s => s.ReserveChannelChangeAsync(Session.Account.Name, new List<long> { 51 }, It.IsAny<int>(), It.IsAny<bool>(), false, It.IsAny<Guid>()))
                .Callback(() => Steps.Add("reserve"))
                .ReturnsAsync(51);
            SaveService.Setup(s => s.SaveAsync(Session))
                .Callback(() => Steps.Add("save"))
                .ReturnsAsync(true);
        }

        private void ThePlaceShouldBeReservedThenSavedThenReleasedBeforeAnyMz() =>
            CollectionAssert.AreEqual(new List<string> { "-2", "-1", "reserve", "save", "release" }, Steps);

        private void ThePlayerStandsInPortAlveus()
        {
            Session.Character.PositionX = 50;
            Session.Character.PositionY = 42;
        }

        private void TheSaveFails()
        {
            SaveSucceeds = false;
            SaveService.Setup(s => s.SaveAsync(It.IsAny<ClientSession>())).ReturnsAsync(false);
        }

        private void TheCharacterShouldStillStandInPortAlveus()
        {
            Assert.AreEqual(TestWorld.ShopMapId, Session.Character.MapId);
            Assert.AreEqual((short)50, Session.Character.MapX);
            Assert.AreEqual((short)42, Session.Character.MapY);
        }

        private void TheReservationShouldBeCancelled()
        {
            Assert.AreNotEqual(Guid.Empty, ReservationId);
            AuthHub.Verify(s => s.CancelChannelChangeAsync(Session.Account.Name, ReservationId), Times.Once);
            Assert.IsFalse(Session.LastPackets.OfType<ItPacket>().Any());
        }

        private bool Moved;

        private async Task EnteringGlacernon()
        {
            var map = World.GetBaseMap(1);
            map.IsAct4 = true;
            Moved = await Service.TryMoveToHostAsync(Session, map, 12, 38);
        }

        private void OnlyThisChannelRuns()
        {
            ChannelHub.Setup(s => s.GetCommunicationChannels())
                .ReturnsAsync(new List<ChannelInfo>
                {
                    new() { Id = 3, Type = ServerType.WorldServer, ConnectedAccountLimit = Room, Host = "127.0.0.1", Port = 1339 },
                    new() { Id = 2, Type = ServerType.WorldServer, ConnectedAccountLimit = Room, Host = "127.0.0.1", Port = 1337 },
                });
        }

        private void ThePlayerIsInGlacernon()
        {
            Session.Character.MapInstance.IsAct4 = true;
        }

        private async Task GoingToAnOrdinaryMap()
        {
            Moved = await Service.TryMoveToHostAsync(Session, World.GetBaseMap(TestWorld.TestMapId), 12, 38);
        }

        private void ThePlayerShouldHaveMovedTo_(long channelId)
        {
            Assert.IsTrue(Moved);
            AuthHub.Verify(s => s.ReserveChannelChangeAsync(Session.Account.Name, new List<long> { channelId }, Session.SessionId, It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<Guid>()), Times.Once);
        }

        private async Task EnteringAnAct4Instance()
        {
            var map = World.GetBaseMap(1);
            map.IsAct4 = true;
            map.MapInstanceType = MapInstanceType.NormalInstance;
            Moved = await Service.TryMoveToHostAsync(Session, map, 12, 38);
        }

        private void ThePlayerShouldHaveMoved()
        {
            Assert.IsTrue(Moved);
        }

        private void ThePlayerShouldHaveStayed()
        {
            Assert.IsFalse(Moved);
            Assert.IsFalse(Session.LastPackets.OfType<MzPacket>().Any());
        }

        private void TheClientShouldShow_(ItModeType mode)
        {
            Assert.AreEqual(mode, Session.LastPackets.OfType<ItPacket>().Single().Mode);
        }

        private ChannelInfo? Host;

        private void ThisIsTheAct4Channel()
        {
            World.WorldConfiguration.Value.Act4Channel = true;
        }

        private void BothKindsOfChannelRun()
        {
            ChannelHub.Setup(s => s.GetCommunicationChannels())
                .ReturnsAsync(new List<ChannelInfo>
                {
                    new() { Id = 3, Type = ServerType.WorldServer, ConnectedAccountLimit = Room, Host = "127.0.0.1", Port = 1339 },
                    new() { Id = 51, Type = ServerType.WorldServer, ConnectedAccountLimit = Room, Host = "127.0.0.1", Port = 1338, IsAct4 = true },
                    new() { Id = 2, Type = ServerType.WorldServer, ConnectedAccountLimit = Room, Host = "127.0.0.1", Port = 1337 },
                });
        }

        private void OnlyAnotherServerHasAnAct4Channel()
        {
            World.WorldConfiguration.Value.ServerId = 1;
            ChannelHub.Setup(s => s.GetCommunicationChannels())
                .ReturnsAsync(new List<ChannelInfo>
                {
                    new() { Id = 2, ServerId = 1, Type = ServerType.WorldServer, ConnectedAccountLimit = Room, Host = "127.0.0.1", Port = 1337 },
                    new() { Id = 51, ServerId = 2, Type = ServerType.WorldServer, ConnectedAccountLimit = Room, Host = "127.0.0.1", Port = 1338, IsAct4 = true },
                });
        }

        private async Task AskingWhoHostsGlacernon()
        {
            Host = await Service.GetAct4ChannelAsync();
        }

        private void TheMasterPicksChannel3() =>
            AuthHub.Setup(s => s.ReserveChannelChangeAsync(Session.Account.Name, new List<long> { 2, 3 }, Session.SessionId, It.IsAny<bool>(), false, It.IsAny<Guid>()))
                .ReturnsAsync(3);

        private void TheHostShouldBe_(long id)
        {
            Assert.AreEqual(id, Host?.Id);
        }

        private void ThisChannelShouldKeepThePlayer()
        {
            Assert.IsNull(Host);
        }

        private async Task SailingToTheAngelCitadel()
        {
            var act4 = (await ChannelHub.Object.GetCommunicationChannels()).Single(c => c.IsAct4);
            Moved = await Service.MoveToMapAsync(Session, act4, ItModeType.ShipToAct4, 130, 12, 38);
        }

        private void TheCharacterShouldStandInTheAngelCitadel()
        {
            Assert.AreEqual((short)130, Session.Character.MapId);
            Assert.AreEqual((short)12, Session.Character.MapX);
            Assert.AreEqual((short)38, Session.Character.MapY);
        }

        private void TheClientShouldShowTheCrossing()
        {
            Assert.AreEqual(1338, Session.LastPackets.OfType<MzPacket>().Single().Port);
            Assert.AreEqual(ItModeType.ShipToAct4, Session.LastPackets.OfType<ItPacket>().Single().Mode);
        }

        private void TargetChannelExists()
        {
            ChannelHub.Setup(s => s.GetCommunicationChannels())
                .ReturnsAsync(new List<ChannelInfo>
                {
                    new ChannelInfo
                    {
                        Id = 2,
                        Type = ServerType.WorldServer,
                        ConnectedAccountLimit = Room,
                        Host = "127.0.0.1",
                        Port = 1234
                    }
                });
        }

        private void MfaIsValidated()
        {
            Session.Auth.MfaValidated = true;
        }

        private void NoChannelsExist()
        {
            ChannelHub.Setup(s => s.GetCommunicationChannels())
                .ReturnsAsync(new List<ChannelInfo>());
        }

        private void OnlyLoginServerExists()
        {
            ChannelHub.Setup(s => s.GetCommunicationChannels())
                .ReturnsAsync(new List<ChannelInfo>
                {
                    new ChannelInfo
                    {
                        Id = 2,
                        Type = ServerType.LoginServer,
                        Host = "127.0.0.1",
                        Port = 1234
                    }
                });
        }

        private void TheTargetChannelIsFull() =>
            AuthHub.Setup(s => s.ReserveChannelChangeAsync(It.IsAny<string>(), It.IsAny<List<long>>(), It.IsAny<int>(), It.IsAny<bool>(), false, It.IsAny<Guid>()))
                .ReturnsAsync((long?)null);

        private void TheAccountIsAModerator() => Session.Account.Authority = AuthorityType.Moderator;

        private Task MovingToChannel() => MovingToChannelNumber_(1);

        private Task MovingToChannelNumber_(int channelNumber) => Service.MoveChannelAsync(Session, channelNumber);

        private void TheLoginServerRegisteredBeforeTheChannels()
        {
            World.WorldConfiguration.Value.ServerId = 1;
            ChannelHub.Setup(s => s.GetCommunicationChannels())
                .ReturnsAsync(new List<ChannelInfo>
                {
                    new() { Id = 1, ServerId = 1, Type = ServerType.LoginServer, Host = "127.0.0.1", Port = 4000 },
                    new() { Id = 2, ServerId = 2, Type = ServerType.WorldServer, ConnectedAccountLimit = Room, Host = "127.0.0.1", Port = 1340 },
                    new() { Id = 3, ServerId = 1, Type = ServerType.WorldServer, ConnectedAccountLimit = Room, Host = "127.0.0.1", Port = 1337 },
                    new() { Id = 4, ServerId = 1, Type = ServerType.WorldServer, ConnectedAccountLimit = Room, Host = "127.0.0.1", Port = 1338, IsAct4 = true },
                    new() { Id = 5, ServerId = 1, Type = ServerType.WorldServer, ConnectedAccountLimit = Room, Host = "127.0.0.1", Port = 1339 },
                });
        }

        private void ThePlayerShouldBeSentToPort_(int port) =>
            Assert.AreEqual(port, Session.LastPackets.OfType<MzPacket>().Single().Port);

        private void MzPacketShouldBeSent()
        {
            var mzPacket = Session.LastPackets.OfType<MzPacket>().FirstOrDefault();
            Assert.IsNotNull(mzPacket);
            Assert.AreEqual("127.0.0.1", mzPacket.Ip);
            Assert.AreEqual(1234, mzPacket.Port);
        }

        private void CharacterShouldBeSaved()
        {
            SaveService.Verify(s => s.SaveAsync(Session), Times.Once);
        }

        private void ChannelChangeShouldBeAwaitedOnTargetChannel()
        {
            AuthHub.Verify(s => s.ReserveChannelChangeAsync(Session.Account.Name, new List<long> { 2 }, Session.SessionId, true, false, It.IsAny<Guid>()), Times.Once);
        }

        private void NoRedirectShouldBeSent()
        {
            var mzPacket = Session.LastPackets.OfType<MzPacket>().FirstOrDefault();
            Assert.IsNull(mzPacket);
        }

        private void CharacterShouldNotBeSaved()
        {
            SaveService.Verify(s => s.SaveAsync(It.IsAny<ClientSession>()), Times.Never);
        }
    }
}
