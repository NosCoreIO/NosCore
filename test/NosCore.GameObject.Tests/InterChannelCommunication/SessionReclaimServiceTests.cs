//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Messaging.ScheduledJobs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.CharacterService;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using Wolverine;

namespace NosCore.GameObject.Tests.InterChannelCommunication
{
    [TestClass]
    public class SessionReclaimServiceTests
    {
        private TestWorld World;
        private SessionReclaimService Service;
        private ClientSession Session;
        private readonly List<Subscriber> Published = new();
        private bool Granted = true;
        private bool Closed;
        private Mock<IMessageBus> Bus;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.PubSubHub.Setup(h => h.SubscribeAsync(It.IsAny<Subscriber>()))
                .Callback<Subscriber, string?>((player, _) => Published.Add(player))
                .ReturnsAsync(() => Granted);
            World.PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()))
                .Callback<Subscriber, string?>((player, _) => Published.Add(player))
                .ReturnsAsync(() => Granted);
            Session = await World.CreateSessionAsync();
            World.SessionRegistry.Register(new SessionInfo
            {
                ChannelId = Session.ConnectedChannel.Id,
                SessionId = Session.SessionId,
                Sender = Session,
                AccountName = Session.Account.Name,
                Disconnect = () =>
                {
                    Closed = true;
                    return Task.CompletedTask;
                },
            });
            Bus = World.Freeze<Mock<IMessageBus>>();
            Service = World.Create<SessionReclaimService>();
        }

        [TestMethod]
        public async Task ASessionInTheGameClaimsItsAccountAndCharacterAgain()
        {
            await new Spec("A session in the game claims its account and character again")
                .GivenAsync(TheSessionHasClaimedItsAccount)
                .WhenAsync(TheSessionsAreReclaimed)
                .Then(TheClaimShouldNameTheSessionAndItsCharacter)
                .And(TheSessionShouldStayConnected)
                .And(EverySessionShouldBeSavedToFindOutWhoPlayedElsewhere)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASessionWhoseCharacterIsStillBeingReadNamesItToo()
        {
            await new Spec("A session whose character is still being read names it too")
                .GivenAsync(TheSessionHasClaimedItsAccount)
                .And(ItsCharacterIsStillBeingRead)
                .WhenAsync(TheSessionsAreReclaimed)
                .Then(TheClaimShouldNameTheChosenCharacter)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASessionThatNeverClaimedItsAccountClaimsNothing()
        {
            await new Spec("A session that never claimed its account claims nothing")
                .WhenAsync(TheSessionsAreReclaimed)
                .Then(NothingShouldBeClaimed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASessionWhoseAccountWasTakenMeanwhileIsClosed()
        {
            await new Spec("A session whose account was taken meanwhile is closed")
                .GivenAsync(TheSessionHasClaimedItsAccount)
                .And(TheMasterGaveTheAccountToAnotherSession)
                .WhenAsync(TheSessionsAreReclaimed)
                .Then(TheSessionShouldBeClosed)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(1, true)]
        [DataRow(1, false)]
        [DataRow(2, true)]
        [DataRow(2, false)]
        public async Task OptionsChangedDuringEitherReclaimAttemptReachTheMaster(int changeDuring, bool friends)
        {
            await TheSessionHasClaimedItsAccount();
            const string channel = "world";
            var clients = new MasterClientList();
            clients.Channels[channel] = new ChannelInfo { Host = "127.0.0.1" };
            clients.ConnectedAccounts[channel] = new();
            var hub = new PubSubHub(clients, Bus.Object, new MessagingConfiguration(), World.Clock);
            var options = World.Create<CharacterOptionService>();
            World.PubSubHub.Setup(h => h.SubscribeAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()))
                .ReturnsAsync((Subscriber player, string? _) => hub.Subscribe(channel, player));
            var attempts = 0;
            World.PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()))
                .Returns(async (Subscriber player, string? _) =>
                {
                    if (++attempts == changeDuring)
                    {
                        if (friends)
                        {
                            await options.RejectFriendRequestsAsync(Session, true);
                        }
                        else
                        {
                            await options.SetAsync(Session, GopPacketType.WhisperBlocked, false);
                        }

                        Assert.IsEmpty(clients.AccountClaims);
                    }

                    return attempts == 1 ? (bool?)null : hub.Subscribe(channel, player, World.Clock.GetCurrentInstant());
                });

            await TheSessionsAreReclaimed();

            TheSessionShouldStayConnected();
            Assert.AreEqual(2, attempts);
            var player = clients.ConnectedAccounts[channel][Session.SessionId].ConnectedCharacter;
            Assert.IsNotNull(player);
            Assert.AreEqual(friends, player.FriendRequestBlocked);
            Assert.AreEqual(!friends, player.WhisperBlocked);
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        [DataRow(null)]
        public async Task AFailedOptionUpdateDoesNotRestartRecoveryForTheWholeChannel(bool? retryAccepted)
        {
            await TheSessionHasClaimedItsAccount();
            World.PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()))
                .ReturnsAsync(() =>
                {
                    Session.Character.RejectsFriendRequests = true;
                    return true;
                });
            World.PubSubHub.SetupSequence(h => h.SubscribeAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()))
                .ThrowsAsync(new MasterUnavailableException("update", new TimeoutException()))
                .Returns(() => retryAccepted is { } accepted
                    ? Task.FromResult(accepted)
                    : Task.FromException<bool>(new MasterUnavailableException("update", new TimeoutException())));

            await TheSessionsAreReclaimed();

            World.PubSubHub.Verify(h => h.SubscribeAsync(It.Is<Subscriber>(s => s.ConnectedCharacter != null
                && s.ConnectedCharacter.FriendRequestBlocked), null), Times.Exactly(2));
            Assert.AreEqual(retryAccepted != true, Closed);
            EverySessionShouldBeSavedToFindOutWhoPlayedElsewhere();
        }

        [TestMethod]
        public async Task AReclaimRefusedAfterSignOutLeavesTheChannelChangeConnected()
        {
            const string channel = "world";
            var clients = new MasterClientList();
            clients.Channels[channel] = new ChannelInfo { Host = "127.0.0.1" };
            clients.ConnectedAccounts[channel] = new();
            var hub = new PubSubHub(clients, Bus.Object, new MessagingConfiguration(), World.Clock);
            var reclaim = new TaskCompletionSource<bool?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var signedOut = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            World.PubSubHub.Setup(h => h.SubscribeAsync(It.IsAny<Subscriber>()))
                .ReturnsAsync((Subscriber player, string? _) => hub.Subscribe(channel, player));
            World.PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()))
                .Callback<Subscriber, string?>((player, _) => Published.Add(player))
                .Returns(reclaim.Task);
            World.PubSubHub.Setup(h => h.UnsubscribeAsync(It.IsAny<long>(), It.IsAny<Guid>()))
                .Callback<long, Guid>((id, registration) => Assert.IsTrue(hub.Unsubscribe(channel, id, registration)))
                .Returns(signedOut.Task);

            await TheSessionHasClaimedItsAccount();
            var binding = TheSessionsAreReclaimed();
            var transfer = Session.HandOverAsync();
            Assert.IsFalse(transfer.IsCompleted);
            Assert.IsEmpty(clients.AccountClaims);
            var accepted = hub.Subscribe(channel, Published.Single(), World.Clock.GetCurrentInstant());
            Assert.IsFalse(accepted);
            reclaim.SetResult(accepted);
            await binding;
            signedOut.SetResult(true);
            await transfer;

            TheSessionShouldStayConnected();
            Assert.IsEmpty(clients.AccountClaims);
        }

        private async Task TheSessionHasClaimedItsAccount()
        {
            Assert.IsTrue(await Session.Auth.ClaimAsync(Session.SessionId, Session.Account));
            Published.Clear();
        }

        private void TheMasterGaveTheAccountToAnotherSession() => Granted = false;

        private Task TheSessionsAreReclaimed() => Service.ReclaimAsync();

        private void TheClaimShouldNameTheSessionAndItsCharacter()
        {
            var claim = Published.Single();
            Assert.AreEqual(Session.SessionId, claim.Id);
            Assert.AreEqual(Session.Account.Name, claim.Name);
            Assert.AreEqual(Session.Character.CharacterId, claim.ConnectedCharacter?.Id);
            Assert.AreEqual(Session.Character.Name, claim.ConnectedCharacter?.Name);
        }

        private void ItsCharacterIsStillBeingRead()
        {
            Session.ClearPlayerEntity();
            Session.ChosenCharacter = new Data.WebApi.Character { Id = 7, Name = "Chosen" };
        }

        private void TheClaimShouldNameTheChosenCharacter() => Assert.AreEqual("Chosen", Published.Single().ConnectedCharacter?.Name);

        private void NothingShouldBeClaimed() => Assert.AreEqual(0, Published.Count);

        private void TheSessionShouldStayConnected() => Assert.IsFalse(Closed);

        private void EverySessionShouldBeSavedToFindOutWhoPlayedElsewhere() =>
            Bus.Verify(b => b.PublishAsync(It.IsAny<SaveAllSessionsMessage>(), It.IsAny<DeliveryOptions>()), Times.Once);

        private void TheSessionShouldBeClosed() => Assert.IsTrue(Closed);
    }
}
