//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Services.AuthService;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Wolverine;

namespace NosCore.GameObject.Tests.InterChannelCommunication
{
    [TestClass]
    public class HubClientTests
    {
        private readonly InterChannelNode Node = InterChannelNode.For("NosCore.WorldServer", "world", "127.0.0.1", 1337);
        private TestWorld World;
        private Mock<IMessageBus> Bus;
        private object? Sent;
        private object? Answer;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Bus = World.Freeze<Mock<IMessageBus>>();
            World.Inject(Node);
            World.Inject(new MasterLink(World.Clock));
        }

        [TestMethod]
        public async Task SubscribingNamesTheChannelQueue()
        {
            await new Spec("Subscribing names the channel queue")
                .Given(TheMasterReplies_, (object)true)
                .WhenAsync(TheChannelSubscribesSession_, 7L)
                .Then(TheRequestShouldBe_, (object)new SubscribeRequest(Node.QueueName, new Subscriber { Id = 7 }))
                .And(TheAnswerShouldBe_, (object)true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FriendStatusUsesTheCharacterIdsFromTheMaster()
        {
            MasterRepliesWith(new HashSet<long> { 7, 9 });

            var online = await PubSub().GetOnlineCharacterIdsAsync();

            TheRequestShouldBe_(new GetOnlineCharacterIdsRequest());
            Assert.IsTrue(online.SetEquals([7L, 9L]));
        }

        [TestMethod]
        public async Task UnsubscribingNamesTheChannelQueue()
        {
            await new Spec("Unsubscribing names the channel queue")
                .Given(TheMasterReplies_, (object)false)
                .WhenAsync(TheChannelUnsubscribesSession_, 7L)
                .Then(TheRequestShouldBe_, (object)new UnsubscribeRequest(Node.QueueName, 7, default))
                .And(TheAnswerShouldBe_, (object)false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheChannelNamesTheSameMoveWhenReservingAndCancelling()
        {
            var id = Guid.NewGuid();
            var channels = new List<long> { 2 };
            MasterRepliesWith<long?>(2);
            var auth = Auth();
            Assert.AreEqual(2L, await auth.ReserveChannelChangeAsync("account", channels, 7, true, false, id));
            TheRequestShouldBe_(new AuthReserveChannelChangeRequest("account", channels, 7, true, false, id));

            TheMasterAcceptsCommands();
            await auth.CancelChannelChangeAsync("account", id);
            TheRequestShouldBe_(new AuthCancelChannelChangeRequest("account", id));
        }

        [TestMethod]
        public async Task RedeemingAChannelChangeNamesTheChannelQueue()
        {
            await new Spec("Redeeming a channel change names the channel queue")
                .Given(TheMasterReplies_, (object?)null)
                .WhenAsync(TheChannelRedeemsAChangeFor_, "account")
                .Then(TheRequestShouldBe_, (object)new AuthRedeemChannelChangeRequest(Node.QueueName, "account", 7))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task StoringAnAuthCodeIsSentToTheMaster()
        {
            await new Spec("Storing an auth code is sent to the master")
                .Given(TheMasterAcceptsCommands)
                .WhenAsync(TheLoginServerStoresCode_For_, "code", "account")
                .Then(TheRequestShouldBe_, (object)new StoreAuthCodeRequest("code", "account"))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChannelPingReportsWhetherItIsRegistered()
        {
            await new Spec("A channel ping reports whether it is registered")
                .Given(TheMasterAnswersThePingWith_, true)
                .WhenAsync(TheChannelPings)
                .Then(TheRequestShouldBe_, (object)new PingChannelRequest(Node.QueueName))
                .And(TheAnswerShouldBe_, (object)new PingChannelReply(true, false, 1))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChannelAsksAboutItsOwnMaintenance()
        {
            await new Spec("A channel asks about its own maintenance")
                .Given(TheMasterReplies_, (object)true)
                .WhenAsync(TheChannelAsksWhetherItIsInMaintenance)
                .Then(TheRequestShouldBe_, (object)new ChannelIsInMaintenanceRequest(Node.QueueName))
                .And(TheAnswerShouldBe_, (object)true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChannelRequestsGlobalMaintenance()
        {
            await new Spec("A channel requests global maintenance")
                .Given(TheMasterAcceptsCommands)
                .WhenAsync(TheChannelSetsGlobalMaintenance)
                .Then(TheRequestShouldBe_, (object)new ChannelSetMaintenanceRequest(Node.QueueName, true, true))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARequestIsRefusedAtOnceWhileTheMasterIsGone()
        {
            await new Spec("Once a ping goes unanswered, other requests are not sent until the master answers one again")
                .Given(TheMasterReplies_, (object)true)
                .And(TheMasterDoesNotAnswerPings)
                .AndAsync(ThePingIsRefused)
                .WhenAsync(ASubscriptionIsRefused)
                .Then(NothingWasSent)
                .And(TheMasterAnswersThePingWith_, true)
                .AndAsync(TheChannelPings)
                .AndAsync(TheChannelSubscribesSession_, 7L)
                .And(TheAnswerShouldBe_, (object)true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChannelTheMasterForgotRepeatsItsPendingReleaseWhenRegistered()
        {
            TheMasterDoesNotAnswerRequests();
            var registration = Guid.NewGuid();
            await Assert.ThrowsExactlyAsync<MasterUnavailableException>(() => PubSub().UnsubscribeAsync(7, registration));
            TheMasterAnswersThePingWith_(false);
            Assert.IsFalse((await Channel().Ping()).IsRegistered);

            TheMasterAnswersThePingWith_(true);
            Assert.IsTrue((await Channel().Ping()).IsRegistered);
            Assert.AreEqual(new ReleasedSession(7, registration), (Sent as PingChannelRequest)?.Releases?.Single());

            await Channel().Ping();
            TheRequestShouldBe_(new PingChannelRequest(Node.QueueName));
        }

        [TestMethod]
        public async Task AReleaseDuringAHeartbeatGoesWithTheNextOne()
        {
            TheMasterDoesNotAnswerRequests();
            var first = Guid.NewGuid();
            var second = Guid.NewGuid();
            await Assert.ThrowsExactlyAsync<MasterUnavailableException>(() => PubSub().UnsubscribeAsync(7, first));
            var answer = new TaskCompletionSource<PingChannelReply>(TaskCreationOptions.RunContinuationsAsynchronously);
            Bus.Setup(b => b.InvokeAsync<PingChannelReply>(It.IsAny<object>(), It.IsAny<CancellationToken>(), It.IsAny<TimeSpan?>()))
                .Callback<object, CancellationToken, TimeSpan?>((m, _, _) => Sent = m)
                .Returns(answer.Task);

            var ping = Channel().Ping();
            await Assert.ThrowsExactlyAsync<MasterUnavailableException>(() => PubSub().UnsubscribeAsync(7, second));
            answer.SetResult(new PingChannelReply(true, false, 1));
            await ping;
            Assert.AreEqual(new ReleasedSession(7, first), (Sent as PingChannelRequest)?.Releases?.Single());

            await Channel().Ping();
            Assert.AreEqual(new ReleasedSession(7, second), (Sent as PingChannelRequest)?.Releases?.Single());
            await Channel().Ping();
            TheRequestShouldBe_(new PingChannelRequest(Node.QueueName));
        }

        [TestMethod]
        public async Task ASlowSelectionCheckCannotUndoANewerHeartbeat()
        {
            var check = new TaskCompletionSource<PingChannelReply>(TaskCreationOptions.RunContinuationsAsynchronously);
            Bus.Setup(b => b.InvokeAsync<PingChannelReply>(It.IsAny<object>(), It.IsAny<CancellationToken>(), It.IsAny<TimeSpan?>()))
                .Returns(check.Task);
            var pending = Channel().IsRegisteredAsync();
            TheMasterAnswersThePingWith_(true);
            await TheChannelPings();
            check.SetException(new TimeoutException());

            await Assert.ThrowsExactlyAsync<MasterUnavailableException>(() => pending);
            TheMasterReplies_(true);
            await TheChannelUnsubscribesSession_(7);
            TheRequestShouldBe_(new UnsubscribeRequest(Node.QueueName, 7, default));
        }

        [TestMethod]
        public async Task ARequestThatTimesOutDoesNotMakeTheMasterGone()
        {
            await new Spec("A request that times out alone does not make the master gone")
                .Given(TheMasterDoesNotAnswerRequests)
                .WhenAsync(ASubscriptionIsRefused)
                .And(TheMasterReplies_, (object)true)
                .AndAsync(TheChannelSubscribesSession_, 7L)
                .Then(TheAnswerShouldBe_, (object)true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SelectionWaitsForTheHeartbeatToRestoreALostLink()
        {
            TheMasterDoesNotAnswerPings();
            await ThePingIsRefused();
            TheMasterAnswersThePingWith_(true);

            Assert.IsFalse(await Channel().IsRegisteredAsync());
            NothingWasSent();
            await TheChannelPings();
            Assert.IsTrue(await Channel().IsRegisteredAsync());
        }

        private void TheMasterDoesNotAnswerPings() =>
            Bus.Setup(b => b.InvokeAsync<PingChannelReply>(It.IsAny<object>(), It.IsAny<CancellationToken>(), It.IsAny<TimeSpan?>()))
                .ThrowsAsync(new TimeoutException());

        private void TheMasterDoesNotAnswerRequests()
        {
            Bus.Setup(b => b.InvokeAsync<Reply<bool>>(It.IsAny<object>(), It.IsAny<CancellationToken>(), It.IsAny<TimeSpan?>()))
                .ThrowsAsync(new TimeoutException());
            Bus.Setup(b => b.InvokeAsync<Reply<bool?>>(It.IsAny<object>(), It.IsAny<CancellationToken>(), It.IsAny<TimeSpan?>()))
                .ThrowsAsync(new TimeoutException());
        }

        private Task ThePingIsRefused() => Assert.ThrowsExactlyAsync<MasterUnavailableException>(() => Channel().Ping());

        private Task ASubscriptionIsRefused() =>
            Assert.ThrowsExactlyAsync<MasterUnavailableException>(() => TheChannelSubscribesSession_(7));

        private void NothingWasSent() => Assert.IsNull(Sent);

        private void MasterRepliesWith<T>(T value)
        {
            Bus.Setup(b => b.InvokeAsync<Reply<T>>(It.IsAny<object>(), It.IsAny<CancellationToken>(), It.IsAny<TimeSpan?>()))
                .Callback<object, CancellationToken, TimeSpan?>((m, _, _) => Sent = m)
                .ReturnsAsync(new Reply<T>(value));
        }

        private void TheMasterReplies_(object? value)
        {
            switch (value)
            {
                case bool flag:
                    MasterRepliesWith(flag);
                    MasterRepliesWith<bool?>(flag);
                    break;
                default:
                    MasterRepliesWith<WorldEntryGrant?>(null);
                    break;
            }
        }

        private void TheMasterAnswersThePingWith_(bool registered)
        {
            Bus.Setup(b => b.InvokeAsync<PingChannelReply>(It.IsAny<object>(), It.IsAny<CancellationToken>(), It.IsAny<TimeSpan?>()))
                .Callback<object, CancellationToken, TimeSpan?>((m, _, _) => Sent = m)
                .ReturnsAsync(new PingChannelReply(registered, false, 1));
        }

        private void TheMasterAcceptsCommands()
        {
            Bus.Setup(b => b.InvokeAsync(It.IsAny<object>(), It.IsAny<CancellationToken>(), It.IsAny<TimeSpan?>()))
                .Callback<object, CancellationToken, TimeSpan?>((m, _, _) => Sent = m)
                .Returns(Task.CompletedTask);
        }

        private PubSubHubClient PubSub() => World.Create<PubSubHubClient>();

        private AuthHubClient Auth() => World.Create<AuthHubClient>();

        private ChannelHubClient Channel() => World.Create<ChannelHubClient>();

        private async Task TheChannelSubscribesSession_(long id) =>
            Answer = await PubSub().SubscribeAsync(new Subscriber { Id = id });

        private async Task TheChannelUnsubscribesSession_(long id) => Answer = await PubSub().UnsubscribeAsync(id, default);

        private async Task TheChannelRedeemsAChangeFor_(string account) =>
            Answer = await Auth().RedeemChannelChangeAsync(account, 7);

        private Task TheLoginServerStoresCode_For_(string code, string account) => Auth().StoreAuthCodeAsync(code, account);

        private async Task TheChannelPings() => Answer = await Channel().Ping();

        private async Task TheChannelAsksWhetherItIsInMaintenance() => Answer = await Channel().IsInMaintenanceAsync();

        private Task TheChannelSetsGlobalMaintenance() => Channel().SetMaintenance(true, true);

        private void TheRequestShouldBe_(object expected)
        {
            if (expected is SubscribeRequest subscribe)
            {
                var sent = Sent as SubscribeRequest;
                Assert.AreEqual(subscribe.ChannelKey, sent?.ChannelKey);
                Assert.AreEqual(subscribe.Subscriber.Id, sent?.Subscriber.Id);
                return;
            }

            Assert.AreEqual(expected, Sent);
        }

        private void TheAnswerShouldBe_(object expected) => Assert.AreEqual(expected, Answer);
    }
}
