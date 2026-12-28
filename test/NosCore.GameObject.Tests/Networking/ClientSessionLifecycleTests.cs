//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core.Configuration;
using NosCore.Data.WebApi;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.PresenceHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;
using NosCore.GameObject.Services.SaveService;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Movement;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Networking
{
    [TestClass]
    public class ClientSessionLifecycleTests
    {
        private TestWorld World;
        private ClientSession Session;
        private RecordingPulseHandler PulseHandler;
        private Mock<ISessionDisconnectHandler> DisconnectHandler;
        private readonly List<string> Events = new();
        private SessionPacketLock.Scope? HeldPacketLock;
        private Task DisconnectTask;
        private Task QueuedPacketTask;
        private int ClaimedSessionId;
        private ClientSession OtherSession;
        private FailureCounter Failures;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Events.Clear();
            PulseHandler = new RecordingPulseHandler(Events);
            DisconnectHandler = new Mock<ISessionDisconnectHandler>();
            DisconnectHandler.Setup(h => h.HandleDisconnectAsync(It.IsAny<ClientSession>()))
                .Callback(() => Events.Add("save"))
                .Returns(Task.CompletedTask);
            World.PubSubHub.Reset();
            World.PubSubHub.Setup(h => h.SubscribeAsync(It.IsAny<Subscriber>())).ReturnsAsync(true);
            World.PubSubHub.Setup(h => h.UnsubscribeAsync(It.IsAny<long>()))
                .Callback(() => Events.Add("unsubscribe"))
                .ReturnsAsync(true);
            Session = await World.CreateSessionAsync(
                new List<IPacketHandler> { PulseHandler },
                new List<ISessionDisconnectHandler> { DisconnectHandler.Object });
            Session.KeepAlive.LastIdentity = 1;
            ClaimedSessionId = Session.SessionId;
        }

        [TestMethod]
        public async Task SessionThatNeverClaimedAnAccountDoesNotUnsubscribe()
        {
            await new Spec("Session that never claimed an account does not unsubscribe")
                .WhenAsync(TheSessionDisconnects)
                .Then(NothingShouldBeUnsubscribed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClaimedSessionUnsubscribesTheIdItClaimed()
        {
            await new Spec("Claimed session unsubscribes the id it claimed")
                .GivenAsync(TheSessionClaimedItsAccount)
                .And(TheSessionIdChangesAfterwards)
                .WhenAsync(TheSessionDisconnects)
                .Then(OnlyTheClaimedIdShouldBeUnsubscribed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClaimedSessionUnsubscribesAfterTheDisconnectSave()
        {
            await new Spec("Claimed session unsubscribes after the disconnect save")
                .GivenAsync(TheSessionClaimedItsAccount)
                .WhenAsync(TheSessionDisconnects)
                .Then(SaveShouldComeBeforeUnsubscribe)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADisconnectStepThatFailsDoesNotStopTheSave()
        {
            var failing = new Mock<ISessionDisconnectHandler>();
            failing.SetupGet(h => h.Order).Returns(-50);
            failing.Setup(h => h.HandleDisconnectAsync(It.IsAny<ClientSession>())).ThrowsAsync(new InvalidOperationException());
            Session = await World.CreateSessionAsync(
                new List<IPacketHandler> { PulseHandler },
                new List<ISessionDisconnectHandler> { failing.Object, DisconnectHandler.Object });

            await Session.OnDisconnectedAsync();

            CollectionAssert.Contains(Events, "save");
        }

        [TestMethod]
        public async Task TheSaveDoesNotWaitForTheMasterToHearOfTheDeparture()
        {
            World.Freeze<Mock<IPresenceHub>>()
                .Setup(h => h.CharacterLeftAsync(It.IsAny<Character>(), It.IsAny<long>(), It.IsAny<Occurrence>()))
                .Callback(() => Events.Add("announce")).Returns(Task.CompletedTask);
            World.Freeze<Mock<ISaveService>>().Setup(s => s.SaveAsync(It.IsAny<ClientSession>()))
                .Callback(() => Events.Add("save")).ReturnsAsync(true);
            Session = await World.CreateSessionAsync(
                new List<IPacketHandler> { PulseHandler },
                new List<ISessionDisconnectHandler>
                {
                    World.Create<PresenceDisconnectHandler>(), World.Create<SaveDisconnectHandler>()
                });

            await Session.OnDisconnectedAsync();

            CollectionAssert.AreEqual(new[] { "save", "announce" }, Events.Take(2).ToArray());
        }

        [TestMethod]
        public async Task PacketErrorDoesNotUnsubscribeBeforeTheDisconnectSave()
        {
            await new Spec("Packet error does not unsubscribe before the disconnect save")
                .GivenAsync(TheSessionClaimedItsAccount)
                .And(ThePulseHandlerThrows)
                .WhenAsync(APulseArrivesFromTheNetwork)
                .Then(NothingShouldBeUnsubscribed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASessionWithinThePacketLimitKeepsPlaying()
        {
            await new Spec("A session within the packet limit keeps playing")
                .GivenAsync(TheSessionMaySend_PacketsAtOnce, 3)
                .WhenAsync(_PulsesArriveOneByOne, 3)
                .Then(_PulsesShouldBeHandled, 3)
                .And(TheSessionShouldStillBeConnected)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASessionAboveThePacketLimitIsDisconnected()
        {
            await new Spec("A session above the packet limit is disconnected")
                .GivenAsync(TheSessionMaySend_PacketsAtOnce, 3)
                .WhenAsync(_PulsesArriveOneByOne, 6)
                .Then(_PulsesShouldBeHandled, 3)
                .And(TheSessionShouldBeDisconnectedOnce)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OneFrameAboveThePacketLimitIsRefusedWhole()
        {
            await new Spec("One frame above the packet limit is refused whole")
                .GivenAsync(TheSessionMaySend_PacketsAtOnce, 3)
                .WhenAsync(_PulsesArriveInOneFrame, 4)
                .Then(_PulsesShouldBeHandled, 0)
                .And(TheSessionShouldBeDisconnectedOnce)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EachSessionHasItsOwnPacketLimit()
        {
            await new Spec("Each session has its own packet limit")
                .GivenAsync(AnotherSessionSharingALimitOf_IsFlooding, 3)
                .WhenAsync(_PulsesArriveOneByOne, 3)
                .Then(_PulsesShouldBeHandled, 3)
                .And(TheSessionShouldStillBeConnected)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALeavingPlayerIsPaidBeforeTheyAreSavedAndGone()
        {
            var paying = new TaskCompletionSource();
            var paid = new[] { Session }.ForEveryPlayerAtOnceAsync(async (_, player) =>
            {
                await paying.Task;
                Assert.IsFalse(player.IsDisconnecting);
                Events.Add("paid");
            });

            var leaving = Session.OnDisconnectedAsync();
            Assert.IsFalse(leaving.IsCompleted);
            paying.SetResult();
            await paid;
            await leaving.WaitAsync(TimeSpan.FromSeconds(5));

            CollectionAssert.AreEqual(new[] { "paid", "save" }, Events.Take(2).ToArray());
            Assert.IsFalse(Session.Departure.WaitFor(Task.CompletedTask));
        }

        [TestMethod]
        public async Task DisconnectWaitsForThePacketInFlight()
        {
            await new Spec("Disconnect waits for the packet in flight")
                .GivenAsync(APacketHoldsTheSessionLock)
                .When(TheSessionStartsDisconnecting)
                .Then(TheDisconnectSaveShouldNotHaveRun)
                .AndAsync(ThePacketFinishes)
                .And(TheDisconnectSaveShouldHaveRun)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DisconnectHandlerCanReuseTheDisconnectLock()
        {
            await new Spec("Disconnect handler can reuse the disconnect lock")
                .Given(TheDisconnectSaveTakesThePacketLockUnlessHeld)
                .WhenAsync(TheSessionDisconnectsWithinFiveSeconds)
                .Then(TheDisconnectSaveShouldHaveRun)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheDisconnectSaveRunsUnderTheDisconnectLock()
        {
            await new Spec("The save run on disconnect completes while the disconnect holds the packet lock")
                .Given(TheDisconnectRunsTheSaveHandler)
                .WhenAsync(TheSessionDisconnectsWithinFiveSeconds)
                .Then(TheDisconnectSaveShouldHaveRun)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PacketQueuedBeforeTheDisconnectRunsBeforeTheSave()
        {
            await new Spec("Packet queued before the disconnect runs before the save")
                .GivenAsync(APacketHoldsTheSessionLock)
                .And(APulseIsQueuedFromTheNetwork)
                .And(TheSessionStartsDisconnecting)
                .WhenAsync(ThePacketFinishes)
                .Then(ThePulseShouldComeBeforeTheSave)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PacketQueuedBehindTheDisconnectIsSkipped()
        {
            await new Spec("Packet queued behind the disconnect is skipped")
                .GivenAsync(APacketHoldsTheSessionLock)
                .And(TheSessionStartsDisconnecting)
                .And(APulseIsQueuedFromTheNetwork)
                .WhenAsync(ThePacketFinishes)
                .Then(TheQueuedPulseShouldNotHaveRun)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHandedOverSessionReleasesItsAccountOnce()
        {
            await new Spec("A handed-over session releases its account once")
                .GivenAsync(TheSessionClaimedItsAccount)
                .AndAsync(TheSessionIsHandedToAnotherChannel)
                .WhenAsync(TheSessionDisconnects)
                .Then(OnlyTheClaimedIdShouldBeHandedOver)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHandedOverSessionIsNotSavedAgainOnDisconnect()
        {
            await new Spec("A handed-over session is not saved again on disconnect")
                .Given(TheDisconnectRunsTheSaveHandler)
                .AndAsync(TheSessionIsHandedToAnotherChannel)
                .WhenAsync(TheSessionDisconnects)
                .Then(TheDisconnectSaveShouldNotHaveRun)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHandOverWhileTheDisconnectSaveWaitsForThePacketLockSkipsTheSave()
        {
            await new Spec("A hand-over while the disconnect save waits for the packet lock skips the save")
                .Given(TheDisconnectRunsTheSaveHandler)
                .AndAsync(APacketHoldsTheSessionLock)
                .And(TheDisconnectSaveWaitsForThePacket)
                .WhenAsync(TheSessionIsHandedToAnotherChannel)
                .AndAsync(ThePacketFinishes)
                .Then(TheDisconnectSaveShouldNotHaveRun)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PacketArrivingAfterTheHandOverIsSkipped()
        {
            await new Spec("Packet arriving after the hand-over is skipped")
                .GivenAsync(TheSessionIsHandedToAnotherChannel)
                .WhenAsync(APulseArrivesFromTheNetwork)
                .Then(TheQueuedPulseShouldNotHaveRun)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AReleaseStartedElsewhereIsWaitedFor()
        {
            await new Spec("A release started elsewhere is waited for")
                .GivenAsync(TheSessionClaimedItsAccount)
                .And(TheMasterIsSlowToUnsubscribe)
                .And(TheSessionStartsDisconnecting)
                .WhenAsync(TheSessionIsHandedOverMeanwhile)
                .Then(TheHandOverShouldStillBeWaiting)
                .AndAsync(TheMasterUnsubscribes)
                .And(OnlyTheClaimedIdShouldBeUnsubscribed)
                .ExecuteAsync();
        }

        private readonly TaskCompletionSource<bool> Unsubscribed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource UnsubscribeAsked = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private Task HandOverTask;

        private void TheMasterIsSlowToUnsubscribe() =>
            World.PubSubHub.Setup(h => h.UnsubscribeAsync(It.IsAny<long>()))
                .Callback(() => UnsubscribeAsked.TrySetResult())
                .Returns(Unsubscribed.Task);

        private async Task TheSessionIsHandedOverMeanwhile()
        {
            await UnsubscribeAsked.Task.WaitAsync(TimeSpan.FromSeconds(5));
            HandOverTask = Session.HandOverAsync();
        }

        private void TheHandOverShouldStillBeWaiting()
        {
            World.PubSubHub.Verify(h => h.UnsubscribeAsync(ClaimedSessionId), Times.Once);
            Assert.IsFalse(HandOverTask.IsCompleted);
        }

        private async Task TheMasterUnsubscribes()
        {
            Unsubscribed.SetResult(true);
            await HandOverTask.WaitAsync(TimeSpan.FromSeconds(5));
            await DisconnectTask.WaitAsync(TimeSpan.FromSeconds(5));
        }

        private Task TheSessionIsHandedToAnotherChannel() => Session.HandOverAsync();

        private async Task TheSessionClaimedItsAccount()
        {
            Assert.IsTrue(await Session.Auth.ClaimAsync(Session.SessionId, Session.Account));
        }

        [TestMethod]
        public async Task FailedUnsubscribeStillReleasesThePacketLock()
        {
            await new Spec("Failed unsubscribe still releases the packet lock")
                .GivenAsync(TheSessionClaimedItsAccount)
                .And(TheMasterFailsToUnsubscribe)
                .WhenAsync(TheSessionDisconnects)
                .ThenAsync(ThePacketLockShouldBeFree)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailingDisconnectStepIsCountedAndTheNextOneStillRuns()
        {
            using var failures = new FailureCounter("disconnect");
            Failures = failures;
            await new Spec("A disconnect step that throws is counted, and the steps after it still run")
                .GivenAsync(ASessionWhoseFirstDisconnectStepFails)
                .WhenAsync(ThatSessionDisconnects)
                .Then(TheDisconnectSaveShouldHaveRun)
                .And(TheFailureShouldBeCounted)
                .ExecuteAsync();
        }

        private async Task ASessionWhoseFirstDisconnectStepFails()
        {
            var failing = new Mock<ISessionDisconnectHandler>();
            failing.Setup(h => h.Order).Returns(int.MinValue);
            failing.Setup(h => h.HandleDisconnectAsync(It.IsAny<ClientSession>())).ThrowsAsync(new InvalidOperationException());
            DisconnectHandler.Setup(h => h.Order).Returns(int.MaxValue);
            OtherSession = await World.CreateSessionAsync(
                new List<IPacketHandler> { PulseHandler },
                new List<ISessionDisconnectHandler> { failing.Object, DisconnectHandler.Object });
        }

        private async Task ThatSessionDisconnects() => await OtherSession.OnDisconnectedAsync();

        private void TheFailureShouldBeCounted() => Assert.IsTrue(Failures.Count >= 1);

        private void TheMasterFailsToUnsubscribe() =>
            World.PubSubHub.Setup(h => h.UnsubscribeAsync(It.IsAny<long>()))
                .ThrowsAsync(new TimeoutException());

        private async Task ThePacketLockShouldBeFree()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            using var packetLock = await Session.PacketLock.AcquireAsync(timeout.Token);
        }

        private void TheDisconnectSaveTakesThePacketLockUnlessHeld() =>
            DisconnectHandler.Setup(h => h.HandleDisconnectAsync(It.IsAny<ClientSession>()))
                .Returns(async () =>
                {
                    using (await Session.PacketLock.AcquireUnlessHeldAsync())
                    {
                        Events.Add("save");
                    }
                });

        private void TheDisconnectRunsTheSaveHandler()
        {
            var saveService = new Mock<ISaveService>();
            saveService.Setup(s => s.SaveAsync(It.IsAny<ClientSession>()))
                .Callback(() => Events.Add("save"))
                .ReturnsAsync(true);
            DisconnectHandler.Setup(h => h.HandleDisconnectAsync(It.IsAny<ClientSession>()))
                .Returns((ClientSession session) => new SaveDisconnectHandler(saveService.Object, World.Clock).HandleDisconnectAsync(session));
        }

        private async Task TheSessionDisconnectsWithinFiveSeconds() =>
            await Session.OnDisconnectedAsync().WaitAsync(TimeSpan.FromSeconds(5));

        private void TheSessionIdChangesAfterwards() => Session.SessionId = ClaimedSessionId + 100;

        private void ThePulseHandlerThrows() => PulseHandler.Throws = true;

        private async Task TheSessionDisconnects() => await Session.OnDisconnectedAsync();

        private async Task APulseArrivesFromTheNetwork() =>
            await Session.HandlePacketAsync(new NosPackageInfo { Packets = new[] { Pulse() } });

        private async Task TheSessionMaySend_PacketsAtOnce(int burst) =>
            Session = await SessionLimitedByAsync(new PacketLimiter(Options.Create(new PacketLimitConfiguration { PerSecond = 1, Burst = burst })));

        private async Task AnotherSessionSharingALimitOf_IsFlooding(int burst)
        {
            var limiter = new PacketLimiter(Options.Create(new PacketLimitConfiguration { PerSecond = 1, Burst = burst }));
            Session = await SessionLimitedByAsync(limiter);
            await _PulsesArriveInOneFrame(burst);
            Events.Clear();
            Session = await SessionLimitedByAsync(limiter);
        }

        private async Task<ClientSession> SessionLimitedByAsync(PacketLimiter limiter)
        {
            var session = await World.CreateSessionAsync(new List<IPacketHandler> { PulseHandler },
                new List<ISessionDisconnectHandler> { DisconnectHandler.Object }, limiter);
            session.KeepAlive.LastIdentity = 1;
            return session;
        }

        private async Task _PulsesArriveOneByOne(int count)
        {
            for (var i = 0; i < count; i++)
            {
                await Session.HandlePacketAsync(new NosPackageInfo { Packets = new[] { PulseNumber(i) } });
            }
        }

        private Task _PulsesArriveInOneFrame(int count) =>
            Session.HandlePacketAsync(new NosPackageInfo { Packets = Enumerable.Range(0, count).Select(PulseNumber).ToList() });

        private PulsePacket PulseNumber(int index)
        {
            var pulse = Pulse();
            pulse.KeepAliveId = (ushort)(index + 2);
            return pulse;
        }

        private void _PulsesShouldBeHandled(int count) => Assert.AreEqual(count, Events.Count(e => e == "pulse"));

        private void TheSessionShouldStillBeConnected() =>
            Mock.Get(Session.ConnectedChannel).Verify(c => c.DisconnectAsync(), Times.Never);

        private void TheSessionShouldBeDisconnectedOnce() =>
            Mock.Get(Session.ConnectedChannel).Verify(c => c.DisconnectAsync(), Times.Once);

        private async Task APacketHoldsTheSessionLock() => HeldPacketLock = await Session.PacketLock.AcquireAsync();

        private void TheSessionStartsDisconnecting() => DisconnectTask = Session.OnDisconnectedAsync();

        private void TheDisconnectSaveWaitsForThePacket()
        {
            Session.Life.TryFire(SessionTrigger.Close);
            DisconnectTask = DisconnectHandler.Object.HandleDisconnectAsync(Session);
            Assert.IsFalse(DisconnectTask.IsCompleted);
        }

        private void APulseIsQueuedFromTheNetwork() => QueuedPacketTask = Session.HandlePacketsAsync(new[] { Pulse() }, true);

        private async Task ThePacketFinishes()
        {
            HeldPacketLock.NotNull().Dispose();
            await DisconnectTask.WaitAsync(TimeSpan.FromSeconds(5));
            if (QueuedPacketTask != null)
            {
                await QueuedPacketTask.WaitAsync(TimeSpan.FromSeconds(5));
            }
        }

        private void NothingShouldBeUnsubscribed() =>
            World.PubSubHub.Verify(h => h.UnsubscribeAsync(It.IsAny<long>(), It.IsAny<string?>()), Times.Never);

        private void OnlyTheClaimedIdShouldBeHandedOver()
        {
            World.PubSubHub.Verify(h => h.UnsubscribeAsync(ClaimedSessionId, Session.Account.Name), Times.Once);
            World.PubSubHub.Verify(h => h.UnsubscribeAsync(It.IsAny<long>(), It.IsAny<string?>()), Times.Once);
        }

        private void OnlyTheClaimedIdShouldBeUnsubscribed()
        {
            World.PubSubHub.Verify(h => h.UnsubscribeAsync(ClaimedSessionId), Times.Once);
            World.PubSubHub.Verify(h => h.UnsubscribeAsync(It.IsAny<long>(), It.IsAny<string?>()), Times.Once);
        }

        private void SaveShouldComeBeforeUnsubscribe() =>
            CollectionAssert.AreEqual(new List<string> { "save", "unsubscribe" }, Events);

        private void TheDisconnectSaveShouldNotHaveRun() => Assert.IsFalse(Events.Contains("save"));

        private void TheDisconnectSaveShouldHaveRun() => Assert.IsTrue(Events.Contains("save"));

        private void ThePulseShouldComeBeforeTheSave() =>
            CollectionAssert.AreEqual(new List<string> { "pulse", "save" }, Events);

        private void TheQueuedPulseShouldNotHaveRun() => Assert.IsFalse(Events.Contains("pulse"));

        private PulsePacket Pulse() => new()
        {
            Header = "pulse",
            KeepAliveId = (ushort)((Session.KeepAlive.LastIdentity ?? 0) + 1),
            Tick = 60,
        };

        private sealed class RecordingPulseHandler(List<string> events) : PacketHandler<PulsePacket>, IWorldPacketHandler
        {
            public bool Throws { get; set; }

            public override Task ExecuteAsync(PulsePacket packet, ClientSession clientSession)
            {
                if (Throws)
                {
                    throw new InvalidOperationException("pulse failed");
                }

                events.Add("pulse");
                return Task.CompletedTask;
            }
        }
    }
}
