//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.InventoryService;
using NodaTime;
using NosCore.Dao;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Ecs;
using Moq;
using NosCore.GameObject.Services.MateService;
using NosCore.Algorithm.DignityService;
using NosCore.Algorithm.HpService;
using NosCore.Algorithm.MpService;
using NosCore.Algorithm.ReputationService;
using NosCore.Algorithm.SpeedService;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Core;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PresenceHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;
using NosCore.GameObject.Services.AuthService;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.PacketHandlers.CharacterScreen;
using NosCore.Packets.ClientPackets.CharacterSelectionScreen;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Networking.SessionGroup;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.CharacterScreen
{
    [TestClass]
    public class SelectPacketHandlerTests
    {
        private TestWorld World;
        private SelectPacketHandler SelectPacketHandler;
        private ClientSession Session;
        private Mock<IPresenceHub> Presence;
        private Mock<IAuthHub> Auth;
        private Guid Registration;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Auth = World.Freeze<Mock<IAuthHub>>();
            Session = World.SignInAgain(Session);
            World.ChannelHub.Setup(h => h.IsRegisteredAsync()).ReturnsAsync(true);
            World.PubSubHub.Setup(h => h.SubscribeAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()))
                .Callback((Subscriber player, string? _) => Registration = player.Registration).ReturnsAsync(true);
            Assert.IsTrue(await Session.Auth.ClaimAsync(Session.SessionId, Session.Account));
            var mates = World.Freeze<Mock<NosCore.GameObject.Services.MateService.IMateService>>();
            mates.Setup(s => s.LoadAsync(It.IsAny<long>(), It.IsAny<NosCore.GameObject.Services.InventoryService.Inventory>(), It.IsAny<int>())).ReturnsAsync(new List<Mate>());
            Presence = World.Freeze<Mock<IPresenceHub>>();
            SelectPacketHandler = World.Create<SelectPacketHandler>();
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task SelectingWhileTheChannelIsBindingAgainPublishesTheCharacterAfterBind(bool missedHeartbeat)
        {
            const string key = "world-1";
            var clients = new MasterClientList();
            World.Inject(clients);
            World.Inject(new MessagingConfiguration());
            var channels = World.Create<ChannelHub>();
            var subscriptions = World.Create<PubSubHub>();
            var channel = new Channel { ClientName = key, Host = "127.0.0.1", Port = 1337, ClientType = ServerType.WorldServer };
            await channels.Bind(key, channel);
            World.ChannelHub.Setup(h => h.IsRegisteredAsync()).ReturnsAsync(() => channels.PingChannel(key).IsRegistered);
            World.PubSubHub.Setup(h => h.SubscribeAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()))
                .ReturnsAsync((Subscriber player, string? address) => subscriptions.Subscribe(key, player, address: address));
            World.PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()))
                .ReturnsAsync((Subscriber player, string? address) => subscriptions.Subscribe(key, player, World.Clock.GetCurrentInstant(), address: address));
            Assert.IsTrue(await Session.Auth.ClaimAsync(Session.SessionId, Session.Account));
            channels.RemoveChannel(key);
            if (missedHeartbeat)
            {
                var master = new MasterBus(new Mock<Wolverine.IMessageBus>().Object, new MasterLink(World.Clock) { IsLost = true });
                World.PubSubHub.Setup(h => h.SubscribeAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()))
                    .Returns(async (Subscriber player, string? _) => await master.RequestAsync<bool?>(new SubscribeRequest(key, player)) == true);
            }

            var timers = World.Clock.ArmedTimers;
            var selection = SelectingCharacterInSlot_(1);
            await World.Clock.WhenArmedAsync(timers).WaitAsync(TimeSpan.FromSeconds(5));
            Assert.IsFalse(selection.IsCompleted);
            await channels.Bind(key, channel);
            await World.Clock.PassUntilAsync(selection).WaitAsync(TimeSpan.FromSeconds(5));

            OnlyOkShouldBeSent();
            Assert.IsTrue(clients.IsOnline(Session.Character.CharacterId));
        }

        [TestMethod]
        public async Task ARebindRetriesAnExpiredReclaimBeforeRefusingThePlayer()
        {
            var node = InterChannelNode.For("NosCore.WorldServer", "world", "127.0.0.1", 1337);
            var key = node.QueueName;
            var clients = new MasterClientList();
            var sent = World.Clock.GetCurrentInstant() - Duration.FromSeconds(6);
            var clock = new Mock<IClock>();
            clock.Setup(c => c.GetCurrentInstant()).Returns(() => sent);
            World.Inject(clients);
            World.Inject(node);
            World.Inject(new MasterLink(clock.Object));
            World.Inject(new MessagingConfiguration());
            var channels = World.Create<ChannelHub>();
            var subscriptions = World.Create<PubSubHub>();
            var master = new AuthHub(new AuthCodeService(World.Clock), clients, World.Clock);
            var channel = new Channel { ClientName = key, Host = "127.0.0.1", Port = 1337, ClientType = ServerType.WorldServer };
            var player = new Subscriber { Id = Session.SessionId, Name = Session.Account.Name, Registration = Registration };
            Session.Auth.RegisterIp("127.0.0.1");
            await channels.Bind(key, channel);
            Assert.IsTrue(subscriptions.Subscribe(key, player, World.Clock.GetCurrentInstant(), "127.0.0.1"));
            Assert.AreEqual("127.0.0.1", await master.GetSessionIpAsync(Session.Account.Name));

            await channels.Bind(key, channel);
            Assert.IsNull(await master.GetSessionIpAsync(Session.Account.Name));
            var requests = 0;
            var bus = World.Freeze<Mock<Wolverine.IMessageBus>>();
            bus.Setup(b => b.InvokeAsync<Reply<bool?>>(It.IsAny<SubscribeRequest>(), It.IsAny<CancellationToken>(), It.IsAny<TimeSpan?>()))
                .ReturnsAsync((object message, CancellationToken _, TimeSpan? _) =>
                {
                    if (++requests == 1)
                    {
                        // Six seconds of skew and five seconds of delivery time.
                        World.Clock.AdvanceSeconds(5);
                        sent += Duration.FromSeconds(5);
                    }

                    return PubSubHub.Handle((SubscribeRequest)message, subscriptions);
                });
            var world = World.Create<PubSubHubClient>();
            World.PubSubHub.Setup(h => h.ReclaimAsync(player, "127.0.0.1")).Returns(() => world.ReclaimAsync(player, "127.0.0.1"));

            Assert.IsTrue(await Session.Auth.ReclaimAsync(player));
            Assert.AreEqual(2, requests);
            Assert.AreEqual("127.0.0.1", await master.GetSessionIpAsync(Session.Account.Name));
        }

        [TestMethod]
        public async Task SelectingAfterTheReturnWindowReclaimsTheMissingAccountAndAddress()
        {
            const string key = "world-1";
            var clients = new MasterClientList();
            World.Inject(clients);
            World.Inject(new MessagingConfiguration());
            var master = new AuthHub(new AuthCodeService(World.Clock), clients, World.Clock);
            var subscriptions = World.Create<PubSubHub>();
            await World.Create<ChannelHub>().Bind(key, new Channel
            {
                ClientName = key, Host = "127.0.0.1", Port = 1337, ClientType = ServerType.WorldServer
            });
            Assert.IsNull(await master.GetSessionIpAsync(Session.Account.Name));
            World.PubSubHub.Setup(h => h.SubscribeAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()))
                .ReturnsAsync((Subscriber player, string? address) => subscriptions.Subscribe(key, player, address: address));
            World.PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()))
                .ReturnsAsync((Subscriber player, string? address) => subscriptions.Subscribe(key, player, World.Clock.GetCurrentInstant(), address: address));
            World.Clock.AdvanceSeconds(7);

            await SelectingCharacterInSlot_(1);

            OnlyOkShouldBeSent();
            Assert.AreEqual("127.0.0.1", await master.GetSessionIpAsync(Session.Account.Name));
            TheMasterShouldHaveBeenSentThePlayerAgain();
        }

        [TestMethod]
        public async Task AHeartbeatLostAfterTheProbeLetsSelectionWaitForTheNextBinding()
        {
            TheMasterForgotTheSignIn();
            World.PubSubHub.SetupSequence(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()))
                .ThrowsAsync(new MasterUnavailableException("reclaim"))
                .ReturnsAsync(true);

            await World.Clock.PassUntilAsync(SelectingCharacterInSlot_(1)).WaitAsync(TimeSpan.FromSeconds(5));

            OnlyOkShouldBeSent();
            World.ChannelHub.Verify(h => h.IsRegisteredAsync(), Times.Exactly(2));
            World.PubSubHub.Verify(h => h.ReclaimAsync(It.IsAny<Subscriber>(), "127.0.0.1"), Times.Exactly(2));
        }

        [TestMethod]
        public async Task ALocallyStoppedRetryDoesNotAllowAThirdReclaimAfterTwoTimestampRefusals()
        {
            TheMasterForgotTheSignIn();
            World.PubSubHub.SetupSequence(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()))
                .ReturnsAsync((bool?)null)
                .ThrowsAsync(new MasterUnavailableException("reclaim"))
                .ReturnsAsync((bool?)null)
                .ReturnsAsync(true);

            await World.Clock.PassUntilAsync(SelectingCharacterInSlot_(1)).WaitAsync(TimeSpan.FromSeconds(5));

            CharacterShouldNotBeSelected();
            TheClientShouldBeDisconnected_(true);
            World.PubSubHub.Verify(h => h.ReclaimAsync(It.IsAny<Subscriber>(), "127.0.0.1"), Times.Exactly(3));
        }

        [TestMethod]
        public async Task SelectionSurvivesATimedOutRegistrationProbe()
        {
            TheMasterForgotTheSignIn();
            TheMasterAcceptsTheReclaim_(true);
            World.ChannelHub.SetupSequence(h => h.IsRegisteredAsync())
                .ThrowsAsync(new MasterUnavailableException("ping", new TimeoutException()))
                .ReturnsAsync(true);

            await World.Clock.PassUntilAsync(SelectingCharacterInSlot_(1)).WaitAsync(TimeSpan.FromSeconds(5));

            OnlyOkShouldBeSent();
            TheMasterShouldHaveBeenSentThePlayerAgain();
            World.ChannelHub.Verify(h => h.IsRegisteredAsync(), Times.Exactly(2));
        }

        [TestMethod]
        public async Task SelectingACharacterNeedsNoSeparateAddressReply()
        {
            Auth.Setup(h => h.RegisterSessionIpAsync(Session.Account.Name, It.IsAny<Guid>(), It.IsAny<string>()))
                .ThrowsAsync(new MasterUnavailableException("address", new TimeoutException()));

            await SelectingCharacterInSlot_(1);

            OnlyOkShouldBeSent();
            Auth.Verify(h => h.RegisterSessionIpAsync(Session.Account.Name, It.IsAny<Guid>(), It.IsAny<string>()), Times.Once);
        }

        [TestMethod]
        public async Task SelectionSurvivesAHeartbeatLostWithTheOldMaster()
        {
            TheMasterForgotTheSignIn();
            TheMasterAcceptsTheReclaim_(true);
            // The old ping can time out after ten seconds, followed by the first two-second retry.
            var started = World.Clock.GetTimestamp();
            World.ChannelHub.Setup(h => h.IsRegisteredAsync()).ReturnsAsync(() =>
                World.Clock.GetElapsedTime(started) >= TimeSpan.FromSeconds(12));

            await World.Clock.PassUntilAsync(SelectingCharacterInSlot_(1)).WaitAsync(TimeSpan.FromSeconds(5));

            OnlyOkShouldBeSent();
            TheMasterShouldHaveBeenSentThePlayerAgain();
        }

        [TestMethod]
        [DataRow(false, false)]
        [DataRow(true, false)]
        [DataRow(true, true)]
        public async Task FriendsHearOneDepartureAfterSelectionAndChannelRecoveryFinish(bool lateReply, bool selectionAccepted)
        {
            TheMasterForgotTheSignIn();
            var answer = new TaskCompletionSource<bool?>(TaskCreationOptions.RunContinuationsAsynchronously);
            World.PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>())).Returns(answer.Task);
            World.ChannelHub.Setup(h => h.IsRegisteredAsync()).ReturnsAsync(false);
            var timers = World.Clock.ArmedTimers;
            var selection = SelectingCharacterInSlot_(1);
            await World.Clock.WhenArmedAsync(timers).WaitAsync(TimeSpan.FromSeconds(5));

            var reclaim = Session.Auth.ReclaimAsync(new Subscriber
            {
                Id = Session.SessionId,
                Name = Session.Account.Name,
                ConnectedCharacter = Session.PlayedCharacter.NotNull()
            });
            if (!lateReply)
            {
                answer.SetResult(true);
                Assert.IsTrue(await reclaim);
            }

            World.ChannelHub.Setup(h => h.IsRegisteredAsync()).ReturnsAsync(true);
            if (selectionAccepted)
            {
                TheMasterAcceptsTheReclaim_(true);
                Mock.Get(Session.ConnectedChannel).SetupGet(c => c.IsClosed).Returns(true);
                await World.Clock.PassUntilAsync(selection).WaitAsync(TimeSpan.FromSeconds(5));
            }
            else
            {
                World.PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()))
                    .ThrowsAsync(new MasterUnavailableException("reclaim"));
                await World.Clock.PassUntilAsync(selection).WaitAsync(TimeSpan.FromSeconds(5));
                CharacterShouldNotBeSelected();
                TheClientShouldBeDisconnected_(true);
            }

            await Session.OnDisconnectedAsync();
            if (lateReply)
            {
                Presence.Verify(h => h.CharacterLeftAsync(It.IsAny<Character>(), Session.SessionId, Registration, It.IsAny<Occurrence>()), Times.Never);
                answer.SetResult(true);
                Assert.IsTrue(await reclaim);
                World.PubSubHub.Verify(h => h.UnsubscribeAsync(Session.SessionId, Registration), Times.Exactly(2));
            }

            Presence.Verify(h => h.CharacterLeftAsync(It.IsAny<Character>(), Session.SessionId, Registration, It.IsAny<Occurrence>()), Times.Once);
            Assert.IsFalse(Session.HasPlayerEntity);
        }

        [TestMethod]
        public async Task AReclaimWhoseReplyWasLostMayAlreadyBeVisibleToFriends()
        {
            TheMasterForgotTheSignIn();
            var timeout = new MasterUnavailableException("reclaim", new TimeoutException());
            World.PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>())).ThrowsAsync(timeout);

            var failure = await Assert.ThrowsExactlyAsync<MasterUnavailableException>(() => SelectingCharacterInSlot_(1));

            Assert.AreSame(timeout, failure);
            World.PubSubHub.Verify(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()), Times.Once);
            Presence.Verify(h => h.CharacterLeftAsync(It.IsAny<Character>(), Session.SessionId, Registration, It.IsAny<Occurrence>()), Times.Once);
            Assert.IsFalse(Session.HasPlayerEntity);
        }

        [TestMethod]
        public async Task FriendsHearAboutTheDepartureAfterTheReclaimedCharacterIsGone()
        {
            TheMasterForgotTheSignIn();
            var online = false;
            World.PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>())).ReturnsAsync(() =>
            {
                online = true;
                Mock.Get(Session.ConnectedChannel).SetupGet(c => c.IsClosed).Returns(true);
                return true;
            });
            var cleanup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var cleaning = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Auth.Setup(h => h.UnregisterSessionIpAsync(Session.Account.Name, It.IsAny<Guid>())).Returns(() =>
            {
                cleaning.SetResult();
                return cleanup.Task;
            });
            World.PubSubHub.Setup(h => h.UnsubscribeAsync(Session.SessionId, Registration)).Callback(() => online = false).ReturnsAsync(true);
            bool? onlineAtDeparture = null;
            Presence.Setup(h => h.CharacterLeftAsync(It.IsAny<Character>(), Session.SessionId, Registration, It.IsAny<Occurrence>()))
                .Callback(() => onlineAtDeparture = online).Returns(Task.CompletedTask);

            var selection = SelectingCharacterInSlot_(1);
            var disconnect = Session.OnDisconnectedAsync();
            await cleaning.Task.WaitAsync(TimeSpan.FromSeconds(5));
            try
            {
                Assert.IsTrue(online);
                Assert.IsNull(onlineAtDeparture);
            }
            finally
            {
                cleanup.SetResult();
                await Task.WhenAll(selection, disconnect).WaitAsync(TimeSpan.FromSeconds(5));
            }

            Assert.AreEqual(false, onlineAtDeparture);
        }

        [TestMethod]
        [DataRow(true, false, false)]
        [DataRow(false, true, false)]
        [DataRow(true, true, false)]
        [DataRow(true, true, true)]
        public async Task AFailedReleaseAfterReclaimDoesNotLeaveTheAccountOrAddressBehind(
            bool loseClaimRelease, bool loseAddressRelease, bool lateUnsubscribe)
        {
            var node = InterChannelNode.For("NosCore.WorldServer", "world", "127.0.0.1", 1337);
            var key = node.QueueName;
            var clients = new MasterClientList();
            World.Inject(clients);
            World.Inject(node);
            World.Inject(new MasterLink(World.Clock));
            World.Inject(new MessagingConfiguration());
            var bus = World.Freeze<Mock<Wolverine.IMessageBus>>();
            var subscriptions = World.Create<PubSubHub>();
            var channel = World.Create<ChannelHub>();
            var master = new AuthHub(new AuthCodeService(World.Clock), clients, World.Clock);
            await channel.Bind(key, new Channel
            {
                ClientName = key, Host = "127.0.0.1", Port = 1337, ClientType = ServerType.WorldServer
            });

            var account = Session.Account.Name;
            TheMasterForgotTheSignIn();
            bus.Setup(b => b.InvokeAsync<Reply<bool?>>(It.IsAny<SubscribeRequest>(), It.IsAny<CancellationToken>(), It.IsAny<TimeSpan?>()))
                .ReturnsAsync((object message, CancellationToken _, TimeSpan? _) => PubSubHub.Handle((SubscribeRequest)message, subscriptions));
            bus.Setup(b => b.InvokeAsync<Reply<bool>>(It.IsAny<object>(), It.IsAny<CancellationToken>(), It.IsAny<TimeSpan?>()))
                .ReturnsAsync((object message, CancellationToken _, TimeSpan? _) => message switch
                {
                    UnsubscribeRequest release when !loseClaimRelease => PubSubHub.Handle(release, subscriptions),
                    _ => throw new TimeoutException()
                });
            var world = World.Create<PubSubHubClient>();
            World.PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string>()))
                .Returns(async (Subscriber player, string address) =>
                {
                    var granted = await world.ReclaimAsync(player, address);
                    Assert.AreEqual("127.0.0.1", await master.GetSessionIpAsync(account));
                    Mock.Get(Session.ConnectedChannel).SetupGet(c => c.IsClosed).Returns(true);
                    return granted;
                });
            Auth.Setup(h => h.UnregisterSessionIpAsync(account, It.IsAny<Guid>()))
                .Returns((string name, Guid registration) => loseAddressRelease
                    ? Task.FromException(new TimeoutException()) : master.UnregisterSessionIpAsync(name, registration));
            World.PubSubHub.Setup(h => h.UnsubscribeAsync(Session.SessionId, Registration))
                .Returns(() => world.UnsubscribeAsync(Session.SessionId, Registration));

            await SelectingCharacterInSlot_(1);
            Assert.IsFalse(Session.HasPlayerEntity);
            var stillPresent = loseAddressRelease && loseClaimRelease;
            Assert.AreEqual(stillPresent, clients.AccountClaims.ContainsKey(account));
            Assert.AreEqual(stillPresent, await master.GetSessionIpAsync(account) != null);

            // A friend can refresh while the release still waits for the broker.
            World.Clock.Advance(ChannelHub.ReturnWindow);
            Assert.IsTrue(clients.TryStartCatchUp(World.Clock.GetCurrentInstant(), out var friendsOnly));
            Assert.IsFalse(friendsOnly);
            Assert.AreEqual(stillPresent, (await subscriptions.GetOnlineCharacterIdsAsync()).Any());

            if (lateUnsubscribe)
            {
                Assert.IsTrue(subscriptions.Unsubscribe(key, Session.SessionId, Registration));
            }

            // The broker is still unavailable on the first heartbeat.
            var heartbeats = World.Create<ChannelHubClient>();
            var ping = bus.Setup(b => b.InvokeAsync<PingChannelReply>(It.IsAny<object>(), It.IsAny<CancellationToken>(), It.IsAny<TimeSpan?>()));
            ping.ThrowsAsync(new TimeoutException());
            await Assert.ThrowsExactlyAsync<MasterUnavailableException>(() => heartbeats.Ping());
            PingChannelRequest? sent = null;
            bus.Setup(b => b.InvokeAsync<PingChannelReply>(It.IsAny<object>(), It.IsAny<CancellationToken>(), It.IsAny<TimeSpan?>()))
                .ReturnsAsync((object message, CancellationToken _, TimeSpan? _) => ChannelHub.Handle(sent = (PingChannelRequest)message, channel));
            Assert.IsTrue((await heartbeats.Ping()).IsRegistered);
            Assert.IsEmpty(await subscriptions.GetOnlineCharacterIdsAsync());
            Assert.IsFalse(clients.AccountClaims.ContainsKey(account));
            Assert.IsNull(await master.GetSessionIpAsync(account));
            World.Clock.Advance(ChannelHub.ReturnWindow);
            Assert.AreEqual(loseClaimRelease, clients.TryStartCatchUp(World.Clock.GetCurrentInstant(), out friendsOnly));
            Assert.AreEqual(loseClaimRelease, friendsOnly);

            var next = new Subscriber { Id = Session.SessionId, Name = account, Registration = Guid.NewGuid() };
            Assert.IsTrue(subscriptions.Subscribe(key, next, World.Clock.GetCurrentInstant(), address: "127.0.0.2"));
            Assert.IsNotNull(sent);
            ChannelHub.Handle(sent, channel);
            Assert.IsTrue((await heartbeats.Ping()).IsRegistered);
            Assert.IsNull(sent.Releases);
            Assert.AreSame(next, clients.ConnectedAccounts[key][Session.SessionId]);
            Assert.AreEqual("127.0.0.2", await master.GetSessionIpAsync(account));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task ReclaimCannotPublishAfterSelectionHasTimedOut(bool received)
        {
            const string key = "world-1";
            var clients = new MasterClientList();
            World.Inject(clients);
            World.Inject(new MessagingConfiguration());
            var master = new AuthHub(new AuthCodeService(World.Clock), clients, World.Clock);
            var subscriptions = World.Create<PubSubHub>();
            await World.Create<ChannelHub>().Bind(key, new Channel
            {
                ClientName = key, Host = "127.0.0.1", Port = 1337, ClientType = ServerType.WorldServer
            });
            TheMasterForgotTheSignIn();
            SubscribeRequest? delayed = null;
            var timeout = new MasterUnavailableException("reclaim", new TimeoutException());
            World.PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()))
                .Returns((Subscriber player, string? address) =>
                {
                    delayed = new SubscribeRequest(key, player, World.Clock.GetCurrentInstant(), address);
                    if (received)
                    {
                        Assert.IsTrue(PubSubHub.Handle(delayed, subscriptions).Value);
                    }

                    return Task.FromException<bool?>(timeout);
                });
            World.PubSubHub.Setup(h => h.UnsubscribeAsync(Session.SessionId, Registration))
                .ReturnsAsync(() => subscriptions.Unsubscribe(key, Session.SessionId, Registration));

            await Assert.ThrowsExactlyAsync<MasterUnavailableException>(() => SelectingCharacterInSlot_(1));

            Assert.IsNotNull(delayed);
            World.PubSubHub.Verify(h => h.UnsubscribeAsync(Session.SessionId, Registration), Times.Once);
            Assert.IsFalse(PubSubHub.Handle(delayed, subscriptions).Value);
            Assert.IsEmpty(await subscriptions.GetOnlineCharacterIdsAsync());
            Assert.IsFalse(clients.AccountClaims.ContainsKey(Session.Account.Name));
            Assert.IsNull(await master.GetSessionIpAsync(Session.Account.Name));
        }

        [TestMethod]
        public async Task LosingTheReplyAfterTheCharacterAppearsOnlineReportsTheDepartureWithoutRetrying()
        {
            const string key = "world-1";
            World.Inject(new MasterClientList());
            World.Inject(new MessagingConfiguration());
            var subscriptions = World.Create<PubSubHub>();
            await World.Create<ChannelHub>().Bind(key, new Channel
            {
                ClientName = key, Host = "127.0.0.1", Port = 1337, ClientType = ServerType.WorldServer
            });
            Assert.IsTrue(subscriptions.Subscribe(key, new Subscriber { Id = Session.SessionId, Name = Session.Account.Name, Registration = Registration }, World.Clock.GetCurrentInstant()));
            var timeout = new MasterUnavailableException(nameof(SubscribeRequest), new TimeoutException());
            long seen = 0;
            World.PubSubHub.Setup(h => h.SubscribeAsync(It.IsAny<Subscriber>(), It.IsAny<string?>())).Returns(async (Subscriber player, string? _) =>
            {
                Assert.IsTrue(subscriptions.Subscribe(key, player));
                // A friend's catch-up can read this list before the reply times out.
                seen = (await subscriptions.GetOnlineCharacterIdsAsync()).Single();
                throw timeout;
            });
            World.PubSubHub.Setup(h => h.UnsubscribeAsync(Session.SessionId, Registration))
                .ReturnsAsync(() => subscriptions.Unsubscribe(key, Session.SessionId, Registration));

            var failure = await Assert.ThrowsExactlyAsync<MasterUnavailableException>(() => SelectingCharacterInSlot_(1));

            Assert.AreSame(timeout, failure);
            Assert.IsEmpty(await subscriptions.GetOnlineCharacterIdsAsync());
            Presence.Verify(h => h.CharacterLeftAsync(It.Is<Character>(c => c.Id == seen), Session.SessionId, Registration, It.IsAny<Occurrence>()), Times.Once);
            World.PubSubHub.Verify(h => h.SubscribeAsync(It.Is<Subscriber>(p => p.ConnectedCharacter != null), "127.0.0.1"), Times.Once);
            World.PubSubHub.Verify(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()), Times.Never);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task ClosingTheClientWhilePublishingReportsTheDepartureWithoutLoading(bool afterRestart)
        {
            var accepted = new TaskCompletionSource<Subscriber>(TaskCreationOptions.RunContinuationsAsynchronously);
            var reply = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Task<bool> HoldReply(Subscriber subscriber, string? _)
            {
                accepted.SetResult(subscriber);
                return reply.Task;
            }

            if (afterRestart)
            {
                TheMasterForgotTheSignIn();
                World.PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()))
                    .Returns(async (Subscriber player, string? address) => await HoldReply(player, address));
            }
            else
            {
                World.PubSubHub.Setup(h => h.SubscribeAsync(It.IsAny<Subscriber>(), It.IsAny<string?>())).Returns<Subscriber, string?>(HoldReply);
            }

            var selection = SelectingCharacterInSlot_(1);
            var player = (await accepted.Task.WaitAsync(TimeSpan.FromSeconds(5))).ConnectedCharacter.NotNull();
            Mock.Get(Session.ConnectedChannel).SetupGet(c => c.IsClosed).Returns(true);
            var disconnect = Session.OnDisconnectedAsync();
            Assert.IsFalse(disconnect.IsCompleted);
            reply.SetResult(true);
            await Task.WhenAll(selection, disconnect).WaitAsync(TimeSpan.FromSeconds(5));

            Presence.Verify(h => h.CharacterLeftAsync(It.Is<Character>(c => c.Id == player.Id && c.Name == player.Name),
                Session.SessionId, Registration, It.IsAny<Occurrence>()), Times.Once);
            World.Freeze<Mock<IMateService>>().Verify(s => s.LoadAsync(
                It.IsAny<long>(), It.IsAny<NosCore.GameObject.Services.InventoryService.Inventory>(), It.IsAny<int>()), Times.Never);
            Assert.IsEmpty(Session.LastPackets.OfType<OkPacket>());
            Assert.IsFalse(Session.HasPlayerEntity);
        }

        [TestMethod]
        public async Task ReleasingTheClaimDuringTheWaitStopsTheReclaim()
        {
            TheMasterForgotTheSignIn();
            World.ChannelHub.Setup(h => h.IsRegisteredAsync()).ReturnsAsync(false);
            var timers = World.Clock.ArmedTimers;
            var selection = SelectingCharacterInSlot_(1);
            await World.Clock.WhenArmedAsync(timers).WaitAsync(TimeSpan.FromSeconds(5));

            await Session.Auth.ReleaseAsync();
            World.ChannelHub.Setup(h => h.IsRegisteredAsync()).ReturnsAsync(true);
            await World.Clock.PassUntilAsync(selection).WaitAsync(TimeSpan.FromSeconds(5));

            CharacterShouldNotBeSelected();
            World.PubSubHub.Verify(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()), Times.Never);
        }

        [TestMethod]
        public async Task AProbeThatNeverAnswersCannotKeepTheSelectionOpen()
        {
            TheMasterForgotTheSignIn();
            var unanswered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            World.ChannelHub.Setup(h => h.IsRegisteredAsync()).Returns(unanswered.Task);
            var timers = World.Clock.ArmedTimers;

            var selection = SelectingCharacterInSlot_(1);
            await World.Clock.WhenArmedAsync(timers).WaitAsync(TimeSpan.FromSeconds(5));
            World.Clock.AdvanceSeconds(15);
            await selection.WaitAsync(TimeSpan.FromSeconds(5));
            unanswered.SetResult(true);

            CharacterShouldNotBeSelected();
            TheClientShouldBeDisconnected_(true);
            World.PubSubHub.Verify(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()), Times.Never);
        }

        [TestMethod]
        public async Task AChannelThatNeverBindsCannotHoldTheCharacterScreenOpen()
        {
            TheMasterForgotTheSignIn();
            World.ChannelHub.Setup(h => h.IsRegisteredAsync()).ReturnsAsync(false);

            await World.Clock.PassUntilAsync(SelectingCharacterInSlot_(1)).WaitAsync(TimeSpan.FromSeconds(5));

            CharacterShouldNotBeSelected();
            TheClientShouldBeDisconnected_(true);
            World.PubSubHub.Verify(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()), Times.Never);
        }

        [TestMethod]
        public async Task AnAccountClaimedBeforeAMasterRestartBringsItsCharacterBack()
        {
            await new Spec("A player signing in while the master restarts is still known to friends")
                .Given(TheMasterForgotTheSignIn)
                .And(TheMasterAcceptsTheReclaim_, true)
                .WhenAsync(SelectingCharacterInSlot_, 1)
                .Then(TheMasterShouldHaveBeenSentThePlayerAgain)
                .And(OnlyOkShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWhoseAccountWasTakenElsewhereDoesNotEnter()
        {
            await new Spec("A player whose account was taken elsewhere during a restart cannot enter the world")
                .Given(TheMasterForgotTheSignIn)
                .And(TheMasterAcceptsTheReclaim_, false)
                .WhenAsync(SelectingCharacterInSlot_, 1)
                .Then(CharacterShouldNotBeSelected)
                .And(TheClientShouldBeDisconnected_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task ASessionLeavingDuringSelectionDoesNotKeepACharacter(bool afterRestart)
        {
            async Task<bool> AcceptAfterRelease()
            {
                await Session.Auth.ReleaseAsync();
                return true;
            }

            if (afterRestart)
            {
                TheMasterForgotTheSignIn();
                World.PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>())).Returns(async () => await AcceptAfterRelease());
            }
            else
            {
                World.PubSubHub.Setup(h => h.SubscribeAsync(It.IsAny<Subscriber>(), It.IsAny<string?>())).Returns(AcceptAfterRelease);
            }

            await SelectingCharacterInSlot_(1);

            CharacterShouldNotBeSelected();
            World.PubSubHub.Verify(h => h.UnsubscribeAsync(Session.SessionId, Registration), Times.Exactly(2));
            Presence.Verify(h => h.CharacterLeftAsync(It.IsAny<Character>(), Session.SessionId, Registration, It.IsAny<Occurrence>()), Times.Once);
        }

        private void TheMasterForgotTheSignIn() =>
            World.PubSubHub.Setup(h => h.SubscribeAsync(It.IsAny<Subscriber>(), It.IsAny<string?>())).ReturnsAsync(false);

        private void TheMasterAcceptsTheReclaim_(bool accepted) =>
            World.PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>())).ReturnsAsync(accepted);

        private void TheMasterShouldHaveBeenSentThePlayerAgain()
        {
            var characterId = Session.Character.CharacterId;
            World.PubSubHub.Verify(h => h.ReclaimAsync(It.Is<Subscriber>(s => s.Id == Session.SessionId
                && s.Name == Session.Account.Name && s.ConnectedCharacter != null
                && s.ConnectedCharacter.Id == characterId), "127.0.0.1"), Times.Once);
        }

        [TestMethod]
        public async Task SelectingValidSlotShouldSelectCharacter()
        {
            await new Spec("Selecting valid slot should select character")
                .WhenAsync(SelectingCharacterInSlot_, 1)
                .Then(CharacterShouldBeSelected)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SelectingACharacterAnswersOnlyOk()
        {
            await new Spec("Selecting a character answers only OK; the inventory comes with the game start")
                .WhenAsync(SelectingCharacterInSlot_, 1)
                .Then(OnlyOkShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SelectingACharacterKeepsItsSpecialistPoints()
        {
            await new Spec("Selecting a character loads the specialist points it was saved with")
                .GivenAsync(TheCharacterInSlot_HasSpecialistPoints_AndAdditionalPoints_, 1, 4000, 250)
                .WhenAsync(SelectingCharacterInSlot_, 1)
                .Then(TheCharacterShouldHaveSpecialistPoints_AndAdditionalPoints_, 4000, 250)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SelectingACharacterLoadsItsStaticBuffs()
        {
            var staticBuffs = World.Freeze<Mock<NosCore.GameObject.Services.BattleService.IStaticBuffService>>();

            await World.Create<SelectPacketHandler>().ExecuteAsync(new SelectPacket { Slot = 1 }, Session);

            staticBuffs.Verify(s => s.LoadAsync(It.IsAny<NosCore.GameObject.Ecs.PlayerComponentBundle>()), Times.Once);
        }

        [TestMethod]
        public async Task ASelectionThatFailsReachesThePacketBoundary()
        {
            World.Freeze<Mock<IMateService>>()
                .Setup(s => s.LoadAsync(It.IsAny<long>(), It.IsAny<NosCore.GameObject.Services.InventoryService.Inventory>(), It.IsAny<int>()))
                .ThrowsAsync(new InvalidOperationException());

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
                World.Create<SelectPacketHandler>().ExecuteAsync(new SelectPacket { Slot = 1 }, Session));
            Presence.Verify(h => h.CharacterLeftAsync(It.IsAny<Character>(), Session.SessionId, Registration, It.IsAny<Occurrence>()), Times.Once);
        }

        [TestMethod]
        public async Task AFailedVitalityRefreshLeavesNoCharacterToSaveOrAnnounceAgain()
        {
            World.Freeze<Mock<IVitalityService>>().Setup(s => s.Refresh(It.IsAny<PlayerComponentBundle>()))
                .Throws(new InvalidOperationException());
            var saves = new Mock<ISaveService>();
            saves.Setup(s => s.SaveAsync(Session)).ReturnsAsync(true);

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
                World.Create<SelectPacketHandler>().ExecuteAsync(new SelectPacket { Slot = 1 }, Session));
            await new SaveDisconnectHandler(saves.Object, TimeProvider.System).HandleDisconnectAsync(Session);
            await new PresenceDisconnectHandler(Presence.Object, World.Clock).HandleDisconnectAsync(Session);
            await Session.OnDisconnectedAsync();

            Presence.Verify(h => h.CharacterLeftAsync(It.IsAny<Character>(), Session.SessionId, Registration, It.IsAny<Occurrence>()), Times.Once);
            saves.Verify(s => s.SaveAsync(Session), Times.Never);
            World.PubSubHub.Verify(h => h.UnsubscribeAsync(Session.SessionId, Registration), Times.Once);
        }

        [TestMethod]
        public async Task SelectingTwiceLoadsTheCharacterOnce()
        {
            await new Spec("Selecting twice loads the character once")
                .WhenAsync(SelectingCharacterInSlot_, 1)
                .WhenAsync(SelectingCharacterInSlot_, 1)
                .Then(OnlyOkShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AClientThatNeverStartsTheGameIsDisconnected()
        {
            await new Spec("A client that chooses a character and never starts the game is disconnected")
                .WhenAsync(SelectingCharacterInSlot_, 1)
                .And(TimePasses_, CharacterSelectionService.StartWait - TimeSpan.FromSeconds(1))
                .Then(TheClientShouldBeDisconnected_, false)
                .When(TimePasses_, TimeSpan.FromSeconds(1))
                .Then(TheClientShouldBeDisconnected_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AClientThatStartedTheGameStaysConnected()
        {
            await new Spec("A client that started the game stays connected after the wait")
                .WhenAsync(SelectingCharacterInSlot_, 1)
                .And(TheClientStartsTheGame)
                .And(TimePasses_, CharacterSelectionService.StartWait)
                .Then(TheClientShouldBeDisconnected_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SelectingEmptySlotShouldFail()
        {
            await new Spec("Selecting empty slot should fail")
                .WhenAsync(SelectingCharacterInSlot_, 0)
                .Then(CharacterShouldNotBeSelected)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SelectingInvalidSlotShouldFail()
        {
            await new Spec("Selecting invalid slot should fail")
                .WhenAsync(SelectingCharacterInSlot_, 5)
                .Then(CharacterShouldNotBeSelected)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SelectingACharacterLoadsTheTimeSpacesItCompleted()
        {
            await new Spec("Selecting a character loads the time-spaces it completed on an earlier session")
                .GivenAsync(TheCharacterInSlot_CompletedTimeSpaces_, 1, new short[] { 4, 6 })
                .WhenAsync(SelectingCharacterInSlot_, 1)
                .Then(TheCharacterShouldHaveCompleted_, new short[] { 4, 6 })
                .ExecuteAsync();
        }

        private async Task TheCharacterInSlot_CompletedTimeSpaces_(int slot, short[] timeSpaces)
        {
            var accountId = Session.Account.AccountId;
            var row = (await World.CharacterDao.FirstOrDefaultAsync(s => s.AccountId == accountId && s.Slot == slot)).NotNull();
            foreach (var timeSpace in timeSpaces)
            {
                await World.CompletedTimeSpaceDao.TryInsertOrUpdateAsync(new CompletedTimeSpaceDto
                {
                    Id = Guid.NewGuid(), CharacterId = row.CharacterId, TimeSpaceId = timeSpace
                }).OrThrowAsync();
            }
        }

        private void TheCharacterShouldHaveCompleted_(short[] timeSpaces) =>
            CollectionAssert.AreEquivalent(timeSpaces, Session.Character.CompletedTimeSpaces?.ToArray() ?? []);

        [TestMethod]
        public async Task SelectingCharacterRestoresSavedOptions()
        {
            await new Spec("Selecting a character restores the options saved on the previous session")
                .GivenAsync(CharacterHasSavedOptions)
                .WhenAsync(SelectingCharacterInSlot_, 1)
                .Then(OptionsShouldBeRestored)
                .And(StatPacketShouldEchoOptions)
                .And(MasterServerShouldKnowWhispersAreBlocked)
                .ExecuteAsync();
        }

        private async Task CharacterHasSavedOptions()
        {
            var accountId = Session.Account.AccountId;
            var row = (await World.CharacterDao.FirstOrDefaultAsync(s => s.AccountId == accountId && s.Slot == 1)).NotNull();
            row.ExchangeBlocked = true;
            row.WhisperBlocked = true;
            row.GroupRequestBlocked = true;
            row.HeroChatBlocked = true;
            row.EmoticonsBlocked = true;
            await World.CharacterDao.TryInsertOrUpdateAsync(row).OrThrowAsync();
        }

        private void OptionsShouldBeRestored()
        {
            Assert.IsTrue(Session.Character.ExchangeBlocked);
            Assert.IsTrue(Session.Character.WhisperBlocked);
            Assert.IsTrue(Session.Character.GroupRequestBlocked);
            Assert.IsTrue(Session.Character.HeroChatBlocked);
            Assert.IsTrue(Session.Character.EmoticonsBlocked);
            Assert.IsFalse(Session.Character.FriendRequestBlocked);
        }

        private void StatPacketShouldEchoOptions()
        {
            var expected = (1 << ((int)GopPacketType.ExchangeBlocked - 1))
                | (1 << ((int)GopPacketType.WhisperBlocked - 1))
                | (1 << ((int)GopPacketType.GroupRequestBlocked - 1))
                | (1 << ((int)GopPacketType.MouseAimLock - 1))
                | 0x40 | 0x80
                | (1 << ((int)GopPacketType.HeroChatBlocked - 1))
                | (1 << ((int)GopPacketType.EmoticonsBlocked - 1));
            Assert.AreEqual(expected, Session.Character.GenerateStat().Option);
        }

        private void MasterServerShouldKnowWhispersAreBlocked() =>
            World.PubSubHub.Verify(x => x.SubscribeAsync(It.Is<Subscriber>(s =>
                s.ConnectedCharacter != null && s.ConnectedCharacter.WhisperBlocked), It.IsAny<string?>()), Times.AtLeastOnce);

        private void TimePasses_(TimeSpan time) => World.Clock.Advance(Duration.FromTimeSpan(time));

        private void TheClientStartsTheGame() => Assert.IsTrue(Session.Life.TryFire(SessionTrigger.StartGame));

        private void TheClientShouldBeDisconnected_(bool expected)
        {
            var closing = Mock.Get(Session.ConnectedChannel);
            Assert.AreEqual(expected, SpinWait.SpinUntil(
                () => closing.Invocations.Any(i => i.Method.Name == nameof(NosCore.Networking.IChannel.DisconnectAsync)),
                expected ? TimeSpan.FromSeconds(10) : TimeSpan.FromMilliseconds(200)));
        }

        private async Task SelectingCharacterInSlot_(int slot)
        {
            var packet = new SelectPacket
            {
                Slot = (byte)slot
            };
            using var packetLock = await Session.PacketLock.AcquireAsync();
            await SelectPacketHandler.ExecuteAsync(packet, Session);
        }

        private async Task TheCharacterInSlot_HasSpecialistPoints_AndAdditionalPoints_(int slot, int points, int additional)
        {
            var dto = (await World.CharacterDao.FirstOrDefaultAsync(c => c.Slot == slot)).NotNull();
            dto.SpPoint = points;
            dto.SpAdditionPoint = additional;
            await World.CharacterDao.TryInsertOrUpdateAsync(dto).OrThrowAsync();
        }

        private void TheCharacterShouldHaveSpecialistPoints_AndAdditionalPoints_(int points, int additional)
        {
            Assert.AreEqual(points, Session.Character.SpPoint);
            Assert.AreEqual(additional, Session.Character.SpAdditionPoint);
        }

        private void CharacterShouldBeSelected()
        {
            Assert.IsTrue(Session.HasSelectedCharacter);
        }

        private void OnlyOkShouldBeSent() =>
            Assert.IsTrue(Session.LastPackets.Count == 1 && Session.LastPackets.Single() is OkPacket);

        private void CharacterShouldNotBeSelected()
        {
            Assert.IsFalse(Session.HasSelectedCharacter);
        }
    }
}
