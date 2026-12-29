//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Core;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PresenceHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Services.AbsenceService;
using NosCore.GameObject.Services.AuthService;
using NosCore.GameObject.Services.FriendService;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using Wolverine;
using IMessage = NosCore.GameObject.InterChannelCommunication.Messages.IMessage;

namespace NosCore.GameObject.Tests.Services.AbsenceService
{
    [TestClass]
    public class AbsenceServiceTests
    {
        private const string LeftChannel = "world-left";
        private const string OtherChannel = "world-other";
        private const long SessionId = 7;
        private const long FamilyId = 42;
        private readonly Guid MoveId = Guid.NewGuid();
        private static readonly Character Traveller = new() { Id = 5, Name = "Traveller" };

        private TestWorld World;
        private MasterClientList Clients;
        private Mock<IFriendStatusService> Friends;
        private IAbsenceService Absences;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.UseReal<IAuthCodeService, AuthCodeService>();
            Friends = new Mock<IFriendStatusService>();
            World.Inject(Friends.Object);
            World.Freeze<Mock<IDao<FamilyCharacterDto, long>>>()
                .Setup(d => d.FirstOrDefaultAsync(It.IsAny<Expression<Func<FamilyCharacterDto, bool>>>()))
                .ReturnsAsync(new FamilyCharacterDto { CharacterId = Traveller.Id, FamilyId = FamilyId });
            StartMaster(new MasterClientList());
        }

        private void StartMaster(MasterClientList clients)
        {
            Clients = clients;
            World.Inject(Clients);
            Absences = World.Create<GameObject.Services.AbsenceService.AbsenceService>();
            World.Inject(Absences);
        }

        [TestMethod]
        public async Task SomeoneWhoNeverArrivesIsShownOffline()
        {
            await new Spec("Someone expected on a channel who never arrives is shown offline once")
                .Given(TheTravellerIsExpectedWithin_Seconds, 15)
                .And(_SecondsPass, 15)
                .WhenAsync(TheOverdueAreAnnounced)
                .AndAsync(TheOverdueAreAnnounced)
                .Then(FriendsAndFamilyShouldSeeTheTravellerOffline)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SomeoneStillOnTheWayIsNotShownOffline()
        {
            await new Spec("Someone still on the way is not shown offline")
                .Given(TheTravellerIsExpectedWithin_Seconds, 15)
                .And(_SecondsPass, 14)
                .WhenAsync(TheOverdueAreAnnounced)
                .Then(NobodyShouldBeTold)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SomeoneWhoArrivedIsNotShownOffline()
        {
            await new Spec("Someone who arrived is not shown offline")
                .Given(TheTravellerIsExpectedWithin_Seconds, 15)
                .And(TheTravellerIsOn_AsSession_, OtherChannel, SessionId)
                .And(_SecondsPass, 15)
                .WhenAsync(TheOverdueAreAnnounced)
                .Then(NobodyShouldBeTold)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(true, 0)]
        [DataRow(false, 0)]
        [DataRow(false, 12)]
        public async Task ARetryBeforeTheSourceReturnsUpdatesTheDestinationAndDeadline(bool reserveDuringRebind, int beforeBind)
        {
            var channel = World.Create<ChannelHub>();
            await channel.Bind(LeftChannel, WorldServer(LeftChannel));
            await channel.Bind(OtherChannel, WorldServer(OtherChannel));
            await channel.Bind("third", WorldServer("third"));
            var first = Clients.Channels[OtherChannel].Id;
            var second = Clients.Channels["third"].Id;
            var auth = World.Create<AuthHub>();
            var player = new Subscriber
            {
                Id = SessionId, Name = "account", Registration = Guid.NewGuid(), ConnectedCharacter = Traveller
            };
            Assert.IsTrue(World.Create<PubSubHub>().Subscribe(LeftChannel, player, World.Clock.GetCurrentInstant()));
            if (reserveDuringRebind)
            {
                await channel.Bind(LeftChannel, WorldServer(LeftChannel));
            }

            Assert.AreEqual(first, await auth.ReserveChannelChangeAsync("account", [first], (int)SessionId, true, false, MoveId));
            if (!reserveDuringRebind)
            {
                _SecondsPass(beforeBind);
                await channel.Bind(LeftChannel, WorldServer(LeftChannel));
            }

            _SecondsPass(1);
            await auth.CancelChannelChangeAsync("account", MoveId);
            _SecondsPass(2);
            await TheOverdueAreAnnounced();
            NobodyShouldBeTold();
            _SecondsPass(1);
            Assert.AreEqual(second, await auth.ReserveChannelChangeAsync("account", [second], (int)SessionId, true, false, Guid.NewGuid()));

            var expected = Clients.Expected[Traveller.Id];
            Assert.AreEqual(second, expected.DestinationId);
            Assert.IsTrue((await World.Create<PubSubHub>().GetOnlineCharacterIdsAsync()).Contains(Traveller.Id));
            Assert.AreEqual(World.Clock.GetCurrentInstant() + AuthCodeService.ChannelChangeLifetime, expected.Until);
            Assert.AreEqual(player.Registration, expected.SourceRegistration);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task ASignOutAfterACancelledMoveIsAnnouncedOnce(bool cancelBeforeReturn)
        {
            var channel = World.Create<ChannelHub>();
            var auth = World.Create<AuthHub>();
            var subscriptions = World.Create<PubSubHub>();
            await channel.Bind(LeftChannel, WorldServer(LeftChannel));
            await channel.Bind(OtherChannel, WorldServer(OtherChannel));
            var target = Clients.Channels[OtherChannel].Id;
            var player = new Subscriber
            {
                Id = SessionId, Name = "account", Registration = Guid.NewGuid(), ConnectedCharacter = Traveller
            };
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, player, World.Clock.GetCurrentInstant()));
            await channel.Bind(LeftChannel, WorldServer(LeftChannel));
            Assert.AreEqual(target, await auth.ReserveChannelChangeAsync("account", [target], (int)SessionId, true, false, MoveId));
            if (cancelBeforeReturn)
            {
                await auth.CancelChannelChangeAsync("account", MoveId);
            }

            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, player, World.Clock.GetCurrentInstant()));
            if (!cancelBeforeReturn)
            {
                await auth.CancelChannelChangeAsync("account", MoveId);
            }

            World.Clock.Advance(ChannelHub.ReturnWindow);
            await TheOverdueAreAnnounced();
            Assert.IsTrue(subscriptions.Unsubscribe(LeftChannel, SessionId, player.Registration));
            _SecondsPass(15);
            await TheOverdueAreAnnounced();
            FriendsAndFamilyShouldSeeTheTravellerOffline();
            await World.Create<PresenceHub>().CharacterLeftAsync(LeftChannel, Traveller, SessionId,
                player.Registration, Occurrence.Now(World.Clock));
            FriendsAndFamilyShouldSeeTheTravellerOffline();
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task AFailedSelectionAndTheReturnSweepAnnounceOneDeparture(bool reportBeforeSweep)
        {
            var channels = World.Create<ChannelHub>();
            var subscriptions = World.Create<PubSubHub>();
            await channels.Bind(LeftChannel, WorldServer(LeftChannel));
            var player = new Subscriber
            {
                Id = SessionId, Name = "account", Registration = Guid.NewGuid(), ConnectedCharacter = Traveller
            };
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, player, World.Clock.GetCurrentInstant()));
            await channels.Bind(LeftChannel, WorldServer(LeftChannel));
            var presence = World.Create<PresenceHub>();
            Task ReportAsync() => presence.CharacterLeftAsync(LeftChannel, Traveller, SessionId,
                player.Registration, Occurrence.Now(World.Clock));

            if (reportBeforeSweep)
            {
                await ReportAsync();
            }

            World.Clock.Advance(ChannelHub.ReturnWindow);
            await TheOverdueAreAnnounced();
            FriendsAndFamilyShouldSeeTheTravellerOffline();
            if (!reportBeforeSweep)
            {
                await ReportAsync();
                FriendsAndFamilyShouldSeeTheTravellerOffline();
            }
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task SigningBackInOnTheSourceReplacesThePreviousTrip(bool reportBeforeRelease)
        {
            var channels = World.Create<ChannelHub>();
            var subscriptions = World.Create<PubSubHub>();
            await channels.Bind(LeftChannel, WorldServer(LeftChannel));
            await channels.Bind(OtherChannel, WorldServer(OtherChannel));
            var first = new Subscriber
            {
                Id = SessionId, Name = "account", Registration = Guid.NewGuid(), ConnectedCharacter = Traveller
            };
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, first, World.Clock.GetCurrentInstant()));
            var target = Clients.Channels[OtherChannel].Id;
            Assert.AreEqual(target, await World.Create<AuthHub>().ReserveChannelChangeAsync("account", [target],
                (int)SessionId, true, false, MoveId));
            Assert.IsTrue(subscriptions.Unsubscribe(LeftChannel, SessionId, first.Registration));

            var next = new Subscriber { Id = SessionId, Name = "account", Registration = Guid.NewGuid() };
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, next));
            next.ConnectedCharacter = Traveller;
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, next));
            var presence = World.Create<PresenceHub>();
            Task ReportAsync() => presence.CharacterLeftAsync(LeftChannel, Traveller, SessionId,
                next.Registration, Occurrence.Now(World.Clock));
            _SecondsPass(14);
            if (reportBeforeRelease)
            {
                await ReportAsync();
            }
            else
            {
                Assert.IsTrue(subscriptions.Unsubscribe(LeftChannel, SessionId, next.Registration));
            }

            _SecondsPass(1);
            await TheOverdueAreAnnounced();
            if (reportBeforeRelease)
            {
                Assert.IsTrue(subscriptions.Unsubscribe(LeftChannel, SessionId, next.Registration));
            }
            else
            {
                await ReportAsync();
            }

            FriendsAndFamilyShouldSeeTheTravellerOffline();
        }

        [TestMethod]
        public async Task ThePreviousSignOutCannotAnnounceSomeoneOnTheWayOffline()
        {
            var channels = World.Create<ChannelHub>();
            var subscriptions = World.Create<PubSubHub>();
            await channels.Bind(LeftChannel, WorldServer(LeftChannel));
            await channels.Bind(OtherChannel, WorldServer(OtherChannel));
            var previous = Guid.NewGuid();
            var player = new Subscriber
            {
                Id = SessionId, Name = "account", Registration = Guid.NewGuid(), ConnectedCharacter = Traveller
            };
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, player, World.Clock.GetCurrentInstant()));
            var target = Clients.Channels[OtherChannel].Id;
            Assert.AreEqual(target, await World.Create<AuthHub>().ReserveChannelChangeAsync("account", [target],
                (int)SessionId, true, false, MoveId));
            Assert.IsTrue(subscriptions.Unsubscribe(LeftChannel, SessionId, player.Registration));

            await World.Create<PresenceHub>().CharacterLeftAsync(LeftChannel, Traveller, SessionId, previous, Occurrence.Now(World.Clock));

            NobodyShouldBeTold();
            Assert.AreEqual(player.Registration, Clients.Expected[Traveller.Id].SourceRegistration);
            _SecondsPass(15);
            await TheOverdueAreAnnounced();
            FriendsAndFamilyShouldSeeTheTravellerOffline();
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task ADepartureWaitingOnItsLookupCannotUndoANewSignIn(bool readingFriends)
        {
            var endpoint = new Mock<IDestinationEndpoint>();
            var messaging = new MessagingConfiguration();
            World.Inject(messaging);
            World.Freeze<Mock<IMessageBus>>().Setup(b => b.EndpointFor(messaging.NewsQueueUri(LeftChannel)))
                .Returns(endpoint.Object);
            var subscriptions = World.Create<PubSubHub>();
            World.Inject<IPubSubHub>(subscriptions);
            World.Inject<IFriendStatusService>(World.Create<GameObject.Services.FriendService.FriendStatusService>());
            StartMaster(Clients);
            await World.Create<ChannelHub>().Bind(LeftChannel, WorldServer(LeftChannel));

            var lookup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            World.FriendHub.Setup(h => h.GetFriendsAsync(Traveller.Id)).Returns(async () =>
            {
                if (readingFriends)
                {
                    await lookup.Task;
                }

                return [new CharacterRelationStatus { CharacterId = 42 }];
            });
            World.Freeze<Mock<IDao<FamilyCharacterDto, long>>>()
                .Setup(d => d.FirstOrDefaultAsync(It.IsAny<Expression<Func<FamilyCharacterDto, bool>>>()))
                .Returns(async () =>
                {
                    await lookup.Task;
                    return new FamilyCharacterDto { CharacterId = Traveller.Id, FamilyId = FamilyId };
                });

            var old = World.Create<PresenceHub>().CharacterLeftAsync(LeftChannel, Traveller, SessionId,
                Guid.NewGuid(), Occurrence.Now(World.Clock));
            Assert.IsFalse(old.IsCompleted);
            var next = new Subscriber
            {
                Id = SessionId, Name = "account", Registration = Guid.NewGuid(), ConnectedCharacter = Traveller
            };
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, next, World.Clock.GetCurrentInstant()));
            endpoint.Invocations.Clear();
            lookup.SetResult();
            await old;

            endpoint.Verify(e => e.SendAsync(It.IsAny<OrderedChannelMessage>(), It.IsAny<DeliveryOptions?>()), Times.Never);

            await World.Create<PresenceHub>().CharacterLeftAsync(LeftChannel, Traveller, SessionId,
                next.Registration, Occurrence.Now(World.Clock));
            endpoint.Verify(e => e.SendAsync(It.Is<OrderedChannelMessage>(m => m.Message is FriendConnectionData),
                It.IsAny<DeliveryOptions?>()), Times.Once);
            endpoint.Verify(e => e.SendAsync(It.Is<OrderedChannelMessage>(m => m.Message is FamilyMemberConnectionData),
                It.IsAny<DeliveryOptions?>()), Times.Once);
        }

        [TestMethod]
        public async Task ANewWaitSurvivesAReplyToThePreviousAnnouncement()
        {
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var sent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Friends.Setup(f => f.NotifyFriendsAsync(Traveller.Id, Traveller.Name, false))
                .Callback(() => started.SetResult()).Returns(sent.Task);
            Clients.Expected[Traveller.Id] = new ExpectedCharacter(Traveller, World.Clock.GetCurrentInstant(),
                SourceRegistration: Guid.NewGuid());
            var sweep = TheOverdueAreAnnounced();
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var next = Guid.NewGuid();
            Clients.Expected[Traveller.Id] = new ExpectedCharacter(Traveller,
                World.Clock.GetCurrentInstant() + AuthCodeService.ChannelChangeLifetime, 2, next);
            sent.SetResult();
            await sweep;
            Assert.AreEqual(next, Clients.Expected[Traveller.Id].SourceRegistration);
        }

        [TestMethod]
        [DataRow(false, false)]
        [DataRow(true, false)]
        [DataRow(false, true)]
        [DataRow(true, true)]
        public async Task ARebindAfterALostReleaseDoesNotRepeatTheDeparture(bool cancelledMove, bool failWhileBinding)
        {
            var channels = World.Create<ChannelHub>();
            var subscriptions = World.Create<PubSubHub>();
            var player = new Subscriber
            {
                Id = SessionId, Name = "account", Registration = Guid.NewGuid(), ConnectedCharacter = Traveller
            };
            await channels.Bind(LeftChannel, WorldServer(LeftChannel));
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, player, World.Clock.GetCurrentInstant()));
            if (cancelledMove)
            {
                await channels.Bind(OtherChannel, WorldServer(OtherChannel));
                var target = Clients.Channels[OtherChannel].Id;
                var auth = World.Create<AuthHub>();
                Assert.AreEqual(target, await auth.ReserveChannelChangeAsync("account", [target], (int)SessionId, true, false, MoveId));
                await auth.CancelChannelChangeAsync("account", MoveId);
            }

            var reply = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            if (failWhileBinding)
            {
                Friends.SetupSequence(f => f.NotifyFriendsAsync(Traveller.Id, Traveller.Name, false))
                    .Returns(reply.Task).Returns(Task.CompletedTask);
            }

            var report = World.Create<PresenceHub>().CharacterLeftAsync(LeftChannel, Traveller, SessionId,
                player.Registration, Occurrence.Now(World.Clock));
            if (!failWhileBinding)
            {
                await report;
            }

            await channels.Bind(LeftChannel, WorldServer(LeftChannel));
            channels.PingChannel(LeftChannel, [new ReleasedSession(SessionId, player.Registration)]);
            if (failWhileBinding)
            {
                reply.SetException(new InvalidOperationException());
                await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => report);
            }

            _SecondsPass(16);
            await TheOverdueAreAnnounced();
            Assert.IsFalse(Clients.Expected.ContainsKey(Traveller.Id));
            Friends.Verify(f => f.NotifyFriendsAsync(Traveller.Id, Traveller.Name, false), Times.Exactly(failWhileBinding ? 2 : 1));
            World.PubSubHub.Verify(h => h.SendMessageAsync(It.Is<FamilyMemberConnectionData>(d =>
                d.CharacterId == Traveller.Id && !d.IsConnected)), Times.Once);
        }

        [TestMethod]
        public async Task AFailedReturnAnnouncementCanBeRetried()
        {
            Clients.Expected[Traveller.Id] = new ExpectedCharacter(Traveller, World.Clock.GetCurrentInstant(),
                SourceRegistration: Guid.NewGuid());
            Friends.SetupSequence(f => f.NotifyFriendsAsync(Traveller.Id, Traveller.Name, false))
                .ThrowsAsync(new InvalidOperationException())
                .Returns(Task.CompletedTask);
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(TheOverdueAreAnnounced);
            Assert.IsTrue(Clients.Expected.ContainsKey(Traveller.Id));

            await TheOverdueAreAnnounced();
            await TheOverdueAreAnnounced();

            Assert.IsFalse(Clients.Expected.ContainsKey(Traveller.Id));
            Friends.Verify(f => f.NotifyFriendsAsync(Traveller.Id, Traveller.Name, false), Times.Exactly(2));
            World.PubSubHub.Verify(h => h.SendMessageAsync(It.Is<FamilyMemberConnectionData>(d =>
                d.CharacterId == Traveller.Id && !d.IsConnected)), Times.Once);
        }

        [TestMethod]
        public async Task ASignOutAtANewMasterPreventsAnEarlierReclaim()
        {
            var sent = World.Clock.GetCurrentInstant();
            _SecondsPass(1);
            StartMaster(new MasterClientList
            {
                StartedAt = World.Clock.GetCurrentInstant() - ChannelHub.ReturnWindow + Duration.FromSeconds(1)
            });
            var channels = World.Create<ChannelHub>();
            var subscriptions = World.Create<PubSubHub>();
            var player = new Subscriber
            {
                Id = SessionId, Name = "account", Registration = Guid.NewGuid(), ConnectedCharacter = Traveller
            };
            var departure = World.Create<PresenceHub>().CharacterLeftAsync(LeftChannel, Traveller, SessionId,
                player.Registration, Occurrence.Now(World.Clock));

            await channels.Bind(LeftChannel, WorldServer(LeftChannel));
            Assert.IsFalse(subscriptions.Subscribe(LeftChannel, player, sent));
            await departure;
            Assert.IsFalse(subscriptions.Subscribe(LeftChannel, player, sent));
            Assert.IsEmpty(await subscriptions.GetOnlineCharacterIdsAsync());
            FriendsAndFamilyShouldSeeTheTravellerOffline();
        }

        [TestMethod]
        public async Task ASignOutDuringAFailedSweepKeepsTheRetryWhenAReclaimArrives()
        {
            var channels = World.Create<ChannelHub>();
            var subscriptions = World.Create<PubSubHub>();
            var player = new Subscriber
            {
                Id = SessionId, Name = "account", Registration = Guid.NewGuid(), ConnectedCharacter = Traveller
            };
            await channels.Bind(LeftChannel, WorldServer(LeftChannel));
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, player, World.Clock.GetCurrentInstant()));
            await channels.Bind(LeftChannel, WorldServer(LeftChannel));
            var sent = World.Clock.GetCurrentInstant();
            World.Clock.Advance(ChannelHub.ReturnWindow);
            var firstReply = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Friends.SetupSequence(f => f.NotifyFriendsAsync(Traveller.Id, Traveller.Name, false))
                .Returns(firstReply.Task).Returns(Task.CompletedTask);
            var sweep = TheOverdueAreAnnounced();
            Assert.IsFalse(sweep.IsCompleted);
            await World.Create<PresenceHub>().CharacterLeftAsync(LeftChannel, Traveller, SessionId,
                player.Registration, Occurrence.Now(World.Clock));
            _SecondsPass(1);
            var accepted = subscriptions.Subscribe(LeftChannel, player, sent);
            firstReply.SetException(new InvalidOperationException());
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => sweep);

            await TheOverdueAreAnnounced();

            Friends.Verify(f => f.NotifyFriendsAsync(Traveller.Id, Traveller.Name, false), Times.Exactly(2));
            World.PubSubHub.Verify(h => h.SendMessageAsync(It.Is<FamilyMemberConnectionData>(d =>
                d.CharacterId == Traveller.Id && !d.IsConnected)), Times.Once);
            Assert.IsFalse(accepted);
            Assert.IsEmpty(await subscriptions.GetOnlineCharacterIdsAsync());
            Assert.IsEmpty(Clients.Expected);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task AReclaimInFlightCannotUndoASignOut(bool afterSweep)
        {
            var channels = World.Create<ChannelHub>();
            var subscriptions = World.Create<PubSubHub>();
            var registration = Guid.NewGuid();
            Subscriber Player() => new()
            {
                Id = SessionId, Name = "account", Registration = registration, ConnectedCharacter = Traveller
            };
            await channels.Bind(LeftChannel, WorldServer(LeftChannel));
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, Player(), World.Clock.GetCurrentInstant()));
            await channels.Bind(LeftChannel, WorldServer(LeftChannel));
            var sent = World.Clock.GetCurrentInstant();
            if (afterSweep)
            {
                World.Clock.Advance(ChannelHub.ReturnWindow);
                await TheOverdueAreAnnounced();
            }

            await World.Create<PresenceHub>().CharacterLeftAsync(LeftChannel, Traveller, SessionId,
                registration, Occurrence.Now(World.Clock));
            Assert.IsFalse(subscriptions.Subscribe(LeftChannel, Player(), sent));

            World.Clock.Advance(ChannelHub.ReturnWindow);
            await TheOverdueAreAnnounced();
            Assert.IsFalse((await subscriptions.GetOnlineCharacterIdsAsync()).Contains(Traveller.Id));
            Assert.IsFalse(subscriptions.Unsubscribe(LeftChannel, SessionId, registration));
            FriendsAndFamilyShouldSeeTheTravellerOffline();

            var next = Player();
            next.Registration = Guid.NewGuid();
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, next, World.Clock.GetCurrentInstant()));
            Assert.IsTrue((await subscriptions.GetOnlineCharacterIdsAsync()).Contains(Traveller.Id));
        }

        [TestMethod]
        public async Task AWorldThatReturnsLateCanReportAnotherDepartureForTheSamePlayer()
        {
            var channels = World.Create<ChannelHub>();
            var subscriptions = World.Create<PubSubHub>();
            var player = new Subscriber
            {
                Id = SessionId, Name = "account", Registration = Guid.NewGuid(), ConnectedCharacter = Traveller
            };
            await channels.Bind(LeftChannel, WorldServer(LeftChannel));
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, player, World.Clock.GetCurrentInstant()));
            await channels.Bind(LeftChannel, WorldServer(LeftChannel));
            World.Clock.Advance(ChannelHub.ReturnWindow);
            await TheOverdueAreAnnounced();
            FriendsAndFamilyShouldSeeTheTravellerOffline();

            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, player, World.Clock.GetCurrentInstant()));
            await World.Create<PresenceHub>().CharacterLeftAsync(LeftChannel, Traveller, SessionId,
                player.Registration, Occurrence.Now(World.Clock));

            Friends.Verify(f => f.NotifyFriendsAsync(Traveller.Id, Traveller.Name, false), Times.Exactly(2));
            World.PubSubHub.Verify(h => h.SendMessageAsync(It.Is<FamilyMemberConnectionData>(d =>
                d.CharacterId == Traveller.Id && !d.IsConnected)), Times.Exactly(2));
        }

        [TestMethod]
        public async Task AnEarlierCancellationCannotHideANewerDeparture()
        {
            var channel = World.Create<ChannelHub>();
            var auth = World.Create<AuthHub>();
            var subscriptions = World.Create<PubSubHub>();
            await channel.Bind(LeftChannel, WorldServer(LeftChannel));
            await channel.Bind(OtherChannel, WorldServer(OtherChannel));
            var target = Clients.Channels[OtherChannel].Id;
            var first = new Subscriber
            {
                Id = SessionId, Name = "account", Registration = Guid.NewGuid(), ConnectedCharacter = Traveller
            };
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, first, World.Clock.GetCurrentInstant()));
            Assert.AreEqual(target, await auth.ReserveChannelChangeAsync("account", [target], (int)SessionId, true, false, MoveId));
            await channel.Bind(LeftChannel, WorldServer(LeftChannel));
            _SecondsPass(2);

            var next = new Subscriber
            {
                Id = SessionId, Name = "account", Registration = Guid.NewGuid(), ConnectedCharacter = Traveller
            };
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, next, World.Clock.GetCurrentInstant()));
            Assert.AreEqual(target, await auth.ReserveChannelChangeAsync("account", [target], (int)SessionId, true, false, Guid.NewGuid()));
            // The first save only now reports it failed. The second world has saved and lets the player go.
            await auth.CancelChannelChangeAsync("account", MoveId);
            Assert.IsFalse(subscriptions.Unsubscribe(LeftChannel, SessionId, first.Registration));
            Assert.IsTrue(subscriptions.Unsubscribe(LeftChannel, SessionId, next.Registration));
            Assert.IsTrue((await subscriptions.GetOnlineCharacterIdsAsync()).Contains(Traveller.Id));
            Assert.IsNotNull(await auth.RedeemChannelChangeAsync(OtherChannel, "account", (int)SessionId));
            _SecondsPass(13);
            await TheOverdueAreAnnounced();
            NobodyShouldBeTold();
            _SecondsPass(2);
            await TheOverdueAreAnnounced();
            FriendsAndFamilyShouldSeeTheTravellerOffline();
        }

        [TestMethod]
        [DataRow(1)]
        [DataRow((int)SessionId)]
        public async Task ASecondCharacterOnTheAccountCannotRedirectTheFirstTrip(int previousSession)
        {
            var channel = World.Create<ChannelHub>();
            var auth = World.Create<AuthHub>();
            var subscriptions = World.Create<PubSubHub>();
            await channel.Bind(LeftChannel, WorldServer(LeftChannel));
            await channel.Bind(OtherChannel, WorldServer(OtherChannel));
            await channel.Bind("third", WorldServer("third"));
            var first = Clients.Channels[OtherChannel].Id;
            var second = Clients.Channels["third"].Id;
            var previous = new Subscriber
            {
                Id = previousSession, Name = "account", Registration = Guid.NewGuid(),
                ConnectedCharacter = new Character { Id = 1, Name = "Earlier" }
            };
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, previous, World.Clock.GetCurrentInstant()));
            Assert.AreEqual(first, await auth.ReserveChannelChangeAsync("account", [first], previousSession, true, false, Guid.NewGuid()));
            var original = Clients.Expected[previous.ConnectedCharacter.Id];
            Assert.IsTrue(subscriptions.Unsubscribe(LeftChannel, previousSession, previous.Registration));
            _SecondsPass(2);

            var current = new Subscriber
            {
                Id = SessionId, Name = "account", Registration = Guid.NewGuid(), ConnectedCharacter = Traveller
            };
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, current, World.Clock.GetCurrentInstant()));
            await channel.Bind(LeftChannel, WorldServer(LeftChannel));
            Assert.AreEqual(second, await auth.ReserveChannelChangeAsync("account", [second], (int)SessionId, true, false, MoveId));

            Assert.AreEqual(original, Clients.Expected[previous.ConnectedCharacter.Id]);
            Assert.AreEqual(second, Clients.Expected[Traveller.Id].DestinationId);
            Assert.AreEqual(current.Registration, Clients.Expected[Traveller.Id].SourceRegistration);

            await auth.CancelChannelChangeAsync("account", MoveId);
            var online = await subscriptions.GetOnlineCharacterIdsAsync();
            Assert.IsTrue(online.Contains(previous.ConnectedCharacter.Id));
            Assert.IsFalse(online.Contains(Traveller.Id));
        }

        private static Channel WorldServer(string name) => new()
        {
            ClientName = name, Host = "127.0.0.1", ClientType = ServerType.WorldServer, ConnectedAccountLimit = 5
        };

        [TestMethod]
        public async Task ARefreshBetweenTheSignOutAndReleaseShowsTheCharacterOffline()
        {
            var channels = World.Create<ChannelHub>();
            var subscriptions = World.Create<PubSubHub>();
            var player = new Subscriber
            {
                Id = SessionId, Name = "account", Registration = Guid.NewGuid(), ConnectedCharacter = Traveller
            };
            await channels.Bind(LeftChannel, WorldServer(LeftChannel));
            var account = new Subscriber { Id = player.Id, Name = player.Name, Registration = player.Registration };
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, account));
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, player));
            channels.PingChannel(LeftChannel, [new ReleasedSession(SessionId + 1, Guid.NewGuid())]);
            _SecondsPass(5);
            await World.Create<PresenceHub>().CharacterLeftAsync(LeftChannel, Traveller, SessionId,
                player.Registration, Occurrence.Now(World.Clock));
            _SecondsPass(1);

            Assert.IsTrue(Clients.TryStartCatchUp(World.Clock.GetCurrentInstant(), out var friendsOnly));
            Assert.IsTrue(friendsOnly);
            Assert.IsFalse(subscriptions.Subscribe(LeftChannel, new Subscriber
            {
                Id = SessionId, Name = "account", Registration = player.Registration, ConnectedCharacter = Traveller
            }));
            Assert.IsFalse((await subscriptions.GetOnlineCharacterIdsAsync()).Contains(Traveller.Id));
            Assert.AreEqual(player.Name, (await subscriptions.GetSubscribersAsync()).Single().Name);
            Assert.IsTrue(subscriptions.Unsubscribe(LeftChannel, SessionId, player.Registration));
            FriendsAndFamilyShouldSeeTheTravellerOffline();
        }

        [TestMethod]
        [DataRow(true, true)]
        [DataRow(true, false)]
        [DataRow(false, true)]
        public async Task ACancelledMoveOnlyShowsThePlayerOnlineWhileTheSourceHoldsThem(bool restart, bool cancelFirst)
        {
            var channels = World.Create<ChannelHub>();
            var subscriptions = World.Create<PubSubHub>();
            var auth = World.Create<AuthHub>();
            await channels.Bind(LeftChannel, WorldServer(LeftChannel));
            await channels.Bind(OtherChannel, WorldServer(OtherChannel));
            var player = new Subscriber
            {
                Id = SessionId, Name = "account", Registration = Guid.NewGuid(), ConnectedCharacter = Traveller
            };
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, player, World.Clock.GetCurrentInstant()));
            var target = Clients.Channels[OtherChannel].Id;
            Assert.AreEqual(target, await auth.ReserveChannelChangeAsync("account", [target], (int)SessionId, true, false, MoveId));
            if (cancelFirst)
            {
                await auth.CancelChannelChangeAsync("account", MoveId);
            }

            Assert.IsTrue((await subscriptions.GetOnlineCharacterIdsAsync()).Contains(Traveller.Id));
            _SecondsPass(1);
            if (restart)
            {
                await channels.Bind(LeftChannel, WorldServer(LeftChannel));
                if (!cancelFirst)
                {
                    await auth.CancelChannelChangeAsync("account", MoveId);
                }

                World.Clock.Advance(ChannelHub.ReturnWindow);
            }
            else
            {
                Assert.IsTrue(subscriptions.Unsubscribe(LeftChannel, SessionId, player.Registration));
            }

            Assert.IsFalse((await subscriptions.GetOnlineCharacterIdsAsync()).Contains(Traveller.Id));
            if (!restart)
            {
                await World.Create<PresenceHub>().CharacterLeftAsync(LeftChannel, Traveller, SessionId,
                    player.Registration, Occurrence.Now(World.Clock));
            }

            await TheOverdueAreAnnounced();
            FriendsAndFamilyShouldSeeTheTravellerOffline();
            _SecondsPass(15);
            await TheOverdueAreAnnounced();
            FriendsAndFamilyShouldSeeTheTravellerOffline();
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task AFailedMoveDoesNotReplaceTheTimeForTheSourceToReturn(bool reserveFirst)
        {
            var channels = World.Create<ChannelHub>();
            var subscriptions = World.Create<PubSubHub>();
            var auth = World.Create<AuthHub>();
            await channels.Bind(LeftChannel, WorldServer(LeftChannel));
            await channels.Bind(OtherChannel, WorldServer(OtherChannel));
            var target = Clients.Channels[OtherChannel].Id;
            var player = new Subscriber
            {
                Id = SessionId, Name = "account", Registration = Guid.NewGuid(), ConnectedCharacter = Traveller
            };
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, player, World.Clock.GetCurrentInstant()));
            if (!reserveFirst)
            {
                await channels.Bind(LeftChannel, WorldServer(LeftChannel));
                _SecondsPass(1);
            }

            Assert.AreEqual(target, await auth.ReserveChannelChangeAsync("account", [target], (int)SessionId, true, false, MoveId));
            if (reserveFirst)
            {
                _SecondsPass(12);
                await channels.Bind(LeftChannel, WorldServer(LeftChannel));
                _SecondsPass(3);
                Assert.IsEmpty(await subscriptions.GetOnlineCharacterIdsAsync());
                await TheOverdueAreAnnounced();
                NobodyShouldBeTold();
            }

            _SecondsPass(1);
            await auth.CancelChannelChangeAsync("account", MoveId);
            _SecondsPass(reserveFirst ? 1 : 3);
            await TheOverdueAreAnnounced();
            NobodyShouldBeTold();
            if (reserveFirst)
            {
                Assert.IsTrue(subscriptions.Subscribe(LeftChannel, player, World.Clock.GetCurrentInstant()));
            }

            _SecondsPass(1);
            await TheOverdueAreAnnounced();
            if (reserveFirst)
            {
                NobodyShouldBeTold();
            }
            else
            {
                FriendsAndFamilyShouldSeeTheTravellerOffline();
            }
        }

        [TestMethod]
        public async Task ATravellerIsOnlineForFriendsButHasNoChannelUntilArrival()
        {
            var channels = World.Create<ChannelHub>();
            var subscriptions = World.Create<PubSubHub>();
            await channels.Bind(LeftChannel, WorldServer(LeftChannel));
            await channels.Bind(OtherChannel, WorldServer(OtherChannel));
            var player = new Subscriber
            {
                Id = SessionId, Name = "account", Registration = Guid.NewGuid(), ConnectedCharacter = Traveller
            };
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, player, World.Clock.GetCurrentInstant()));
            var target = Clients.Channels[OtherChannel].Id;
            Assert.AreEqual(target, await World.Create<AuthHub>().ReserveChannelChangeAsync("account", [target],
                (int)SessionId, true, false, MoveId));
            Assert.IsTrue(subscriptions.Unsubscribe(LeftChannel, SessionId, player.Registration));

            _SecondsPass(14);
            Assert.IsEmpty(await subscriptions.GetSubscribersAsync());
            Assert.IsTrue(PubSubHub.Handle(new GetOnlineCharacterIdsRequest(), subscriptions).Value.Contains(Traveller.Id));
            _SecondsPass(1);
            Assert.IsFalse((await subscriptions.GetOnlineCharacterIdsAsync()).Contains(Traveller.Id));
            await TheOverdueAreAnnounced();
            FriendsAndFamilyShouldSeeTheTravellerOffline();
        }

        [TestMethod]
        public async Task TheRosterLeavesTheRegistrationWithTheMaster()
        {
            var subscriptions = World.Create<PubSubHub>();
            await World.Create<ChannelHub>().Bind(LeftChannel, new Channel
            {
                ClientName = LeftChannel, Host = "127.0.0.1", ClientType = ServerType.WorldServer
            });
            var registration = Guid.NewGuid();
            var player = new Subscriber
            {
                Id = SessionId, Name = "account", Registration = registration, ConnectedCharacter = Traveller
            };
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, player, World.Clock.GetCurrentInstant()));

            var roster = await subscriptions.GetSubscribersAsync();
            Assert.HasCount(1, roster);
            Assert.AreEqual(Guid.Empty, roster[0].Registration);
            Assert.AreEqual(player.Id, roster[0].Id);
            Assert.AreEqual(player.ChannelId, roster[0].ChannelId);
            Assert.AreEqual(Traveller.Id, roster[0].ConnectedCharacter?.Id);
            Assert.AreEqual(player.Name, roster[0].Name);
            Assert.AreEqual(registration, Clients.ConnectedAccounts[LeftChannel][SessionId].Registration);
            Assert.IsTrue(subscriptions.Unsubscribe(LeftChannel, SessionId, registration));
        }

        [TestMethod]
        [DataRow(OtherChannel, false, false)]
        [DataRow(OtherChannel, false, true)]
        [DataRow(OtherChannel, true, false)]
        [DataRow(OtherChannel, true, true)]
        [DataRow(LeftChannel, false, false)]
        [DataRow(LeftChannel, false, true)]
        [DataRow(LeftChannel, true, false)]
        [DataRow(LeftChannel, true, true)]
        public async Task TheSourceReclaimDoesNotCompleteItsOwnTransfer(string target, bool reserveDuringRebind, bool arrived)
        {
            var channel = World.Create<ChannelHub>();
            var source = new Channel
            {
                ClientName = LeftChannel, Host = "127.0.0.1", ClientType = ServerType.WorldServer, ConnectedAccountLimit = 5
            };
            await channel.Bind(LeftChannel, source);
            await channel.Bind(OtherChannel, new Channel
            {
                ClientName = OtherChannel, Host = "127.0.0.1", ClientType = ServerType.WorldServer, ConnectedAccountLimit = 5
            });
            var destination = Clients.Channels[target].Id;
            var auth = World.Create<AuthHub>();
            var subscriptions = World.Create<PubSubHub>();
            var player = new Subscriber
            {
                Id = SessionId, Name = "account", Registration = Guid.NewGuid(), ConnectedCharacter = Traveller
            };
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, player, World.Clock.GetCurrentInstant()));
            if (reserveDuringRebind)
            {
                await channel.Bind(LeftChannel, source);
            }

            Assert.AreEqual(destination, await auth.ReserveChannelChangeAsync("account", [destination], (int)SessionId, true, false, MoveId));
            if (!reserveDuringRebind)
            {
                await channel.Bind(LeftChannel, source);
            }

            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, player, World.Clock.GetCurrentInstant()));
            await auth.UnregisterSessionIpAsync("account", player.Registration);
            Assert.IsTrue(subscriptions.Unsubscribe(LeftChannel, SessionId, player.Registration));
            World.Clock.Advance(ChannelHub.ReturnWindow);
            await TheOverdueAreAnnounced();
            NobodyShouldBeTold();

            var next = new Subscriber { Id = SessionId, Name = "account", Registration = Guid.NewGuid() };
            if (arrived)
            {
                Assert.IsNotNull(await auth.RedeemChannelChangeAsync(target, "account", (int)SessionId));
                Assert.IsTrue(subscriptions.Subscribe(target, next));
                next.ConnectedCharacter = Traveller;
                Assert.IsTrue(subscriptions.Subscribe(target, next));
                await auth.UnregisterSessionIpAsync("account", next.Registration);
                Assert.IsTrue(subscriptions.Unsubscribe(target, SessionId, next.Registration));
            }

            _SecondsPass(15);
            await TheOverdueAreAnnounced();
            if (arrived)
            {
                NobodyShouldBeTold();
                await World.Create<PresenceHub>().CharacterLeftAsync(target, Traveller, SessionId,
                    next.Registration, Occurrence.Now(World.Clock));
            }

            FriendsAndFamilyShouldSeeTheTravellerOffline();
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task AReclaimedPlayerWhoLeavesBeforeTheNextSweepIsAnnouncedOnce(bool earlierDrop)
        {
            var channel = World.Create<ChannelHub>();
            var world = new Channel { ClientName = LeftChannel, Host = "127.0.0.1", ClientType = ServerType.WorldServer };
            await channel.Bind(LeftChannel, world);
            var subscriptions = World.Create<PubSubHub>();
            var player = new Subscriber
            {
                Id = SessionId, Name = "account", Registration = Guid.NewGuid(), ConnectedCharacter = Traveller
            };
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, player, World.Clock.GetCurrentInstant()));

            if (earlierDrop)
            {
                Clients.Expected[Traveller.Id] = new ExpectedCharacter(Traveller, World.Clock.GetCurrentInstant());
            }

            await channel.Bind(LeftChannel, world);
            Assert.IsTrue(Clients.Expected.ContainsKey(Traveller.Id));
            Assert.IsTrue(subscriptions.Subscribe(LeftChannel, player, World.Clock.GetCurrentInstant()));
            await World.Create<AuthHub>().UnregisterSessionIpAsync(player.Name, player.Registration);
            Assert.IsTrue(subscriptions.Unsubscribe(LeftChannel, SessionId, player.Registration));

            World.Clock.Advance(ChannelHub.ReturnWindow);
            await TheOverdueAreAnnounced();
            NobodyShouldBeTold();
            await World.Create<PresenceHub>().CharacterLeftAsync(LeftChannel, Traveller, SessionId,
                player.Registration, Occurrence.Now(World.Clock));

            FriendsAndFamilyShouldSeeTheTravellerOffline();
        }

        [TestMethod]
        public async Task AReusedSessionNumberDoesNotHideTheReturningTraveller()
        {
            TheTravellerIsOn_AsSession_(LeftChannel, SessionId);
            Clients.ConnectedAccounts[LeftChannel][SessionId].Registration = Guid.NewGuid();

            await TheChannelReportsTheTravellerLeft();

            NobodyShouldBeTold();
        }

        [TestMethod]
        public async Task SomeoneWhoLogsOutIsShownOfflineWhileTheirSessionIsStillClosing()
        {
            await new Spec("Someone who logs out is shown offline although their session still holds the account")
                .Given(TheTravellerIsOn_AsSession_, LeftChannel, SessionId)
                .WhenAsync(TheChannelReportsTheTravellerLeft)
                .Then(FriendsAndFamilyShouldSeeTheTravellerOffline)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SomeoneWhoArrivesAndLogsOutIsShownOfflineOnce()
        {
            await new Spec("Someone who arrives and then logs out is shown offline once")
                .Given(TheTravellerIsExpectedWithin_Seconds, 15)
                .WhenAsync(TheChannelReportsTheTravellerLeft)
                .And(_SecondsPass, 15)
                .AndAsync(TheOverdueAreAnnounced)
                .Then(FriendsAndFamilyShouldSeeTheTravellerOffline)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(LeftChannel, SessionId + 1)]
        [DataRow(OtherChannel, SessionId)]
        public async Task ALateReportOfSomeoneWhoIsBackIsIgnored(string channel, long sessionId)
        {
            await new Spec("A late report of someone who is back already is ignored")
                .Given(TheTravellerIsOn_AsSession_, channel, sessionId)
                .WhenAsync(TheChannelReportsTheTravellerLeft)
                .Then(NobodyShouldBeTold)
                .ExecuteAsync();
        }

        private void TheTravellerIsExpectedWithin_Seconds(int seconds) =>
            Clients.Expected[Traveller.Id] = new ExpectedCharacter(Traveller, World.Clock.GetCurrentInstant() + Duration.FromSeconds(seconds));

        private void TheTravellerIsOn_AsSession_(string channel, long sessionId) =>
            Clients.ConnectedAccounts[channel] = new ConcurrentDictionary<long, Subscriber>
            {
                [sessionId] = new Subscriber { Id = sessionId, ConnectedCharacter = Traveller }
            };

        private void _SecondsPass(int seconds) => World.Clock.AdvanceSeconds(seconds);

        private Task TheOverdueAreAnnounced() => Absences.AnnounceOverdueAsync();

        private Task TheChannelReportsTheTravellerLeft() =>
            World.Create<PresenceHub>().CharacterLeftAsync(LeftChannel, Traveller, SessionId, default, Occurrence.Now(World.Clock));

        private void FriendsAndFamilyShouldSeeTheTravellerOffline()
        {
            Friends.Verify(f => f.NotifyFriendsAsync(Traveller.Id, Traveller.Name, false), Times.Once);
            World.PubSubHub.Verify(h => h.SendMessageAsync(It.Is<FamilyMemberConnectionData>(d =>
                d.FamilyId == FamilyId && d.CharacterId == Traveller.Id && !d.IsConnected)), Times.Once);
        }

        private void NobodyShouldBeTold()
        {
            Friends.Verify(f => f.NotifyFriendsAsync(It.IsAny<long>(), It.IsAny<string?>(), It.IsAny<bool>()), Times.Never);
            World.PubSubHub.Verify(h => h.SendMessageAsync(It.IsAny<IMessage>()), Times.Never);
        }
    }
}
