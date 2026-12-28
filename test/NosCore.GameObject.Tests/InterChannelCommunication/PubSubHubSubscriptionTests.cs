//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NodaTime.Testing;
using NosCore.Core;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Services.AuthService;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.InterChannelCommunication
{
    [TestClass]
    public class PubSubHubSubscriptionTests
    {
        private const string Channel1 = "world-1";
        private const string Channel2 = "world-2";

        private readonly FakeClock Clock = new(Instant.FromUtc(2026, 1, 1, 0, 0));
        private TestWorld World;
        private MasterClientList Clients;
        private PubSubHub Hub;
        private AuthHub Auth;
        private bool Result;
        private bool[] RaceResults = [];
        private List<Subscriber> Subscribers = new();
        private Exception? Failure;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Clients = new MasterClientList { StartedAt = Clock.GetCurrentInstant() };
            Clock.Advance(ChannelHub.ReturnWindow);
            foreach (var (key, id) in new[] { (Channel1, 1), (Channel2, 2) })
            {
                Clients.Channels[key] = new ChannelInfo { Host = "127.0.0.1", Id = id, Type = ServerType.WorldServer };
                Clients.ConnectedAccounts[key] = new ConcurrentDictionary<long, Subscriber>();
            }

            World.Inject(Clients);
            World.Inject<IClock>(Clock);
            World.Inject(new MessagingConfiguration());
            World.Inject<IAuthCodeService>(World.Create<AuthCodeService>());
            Auth = World.Create<AuthHub>();
            Hub = World.Create<PubSubHub>();
        }

        [TestMethod]
        public async Task ALostCancellationEventuallyFreesTheLastPlaceEvenWhileThePlayerIsOnline()
        {
            Clients.Channels[Channel2].ConnectedAccountLimit = 1;
            Session_OnChannel_ChoseCharacter_(2, Channel1, 42);
            Assert.AreEqual(2L, await Auth.ReserveChannelChangeAsync(Channel1, "Alice", [2], 2, true, false));

            Clock.Advance(AuthCodeService.ChannelChangeLifetime);
            Assert.IsFalse(await Auth.ConfirmChannelChangeAsync(Channel1, "Alice", 2, 2));
            Assert.AreEqual(2L, await Auth.ReserveChannelChangeAsync(Channel1, "Bob", [2], 3, true, false));
        }

        [TestMethod]
        public async Task ASlowCommitAndALostSourceStillLeaveTimeForTheRedirect()
        {
            Clients.Channels[Channel2].ConnectedAccountLimit = 1;
            Session_OnChannel_ChoseCharacter_(2, Channel1, 42);
            Assert.AreEqual(2L, await Auth.ReserveChannelChangeAsync(Channel1, "Alice", [2], 2, true, false));
            Assert.IsTrue(await Auth.ConfirmChannelChangeAsync(Channel1, "Alice", 2, 2));

            Channel_IsRemoved(Channel1);
            Clock.Advance(Duration.FromSeconds(16));
            Assert.IsNull(await Auth.ReserveChannelChangeAsync(Channel1, "Bob", [2], 3, true, false));
            Assert.IsTrue(Hub.Unsubscribe(Channel1, 2, "Alice"));
            Clock.Advance(Duration.FromSeconds(14));
            Assert.IsNotNull(await Auth.RedeemChannelChangeAsync(Channel2, "Alice", 2));
            Assert.IsNull(await Auth.RedeemChannelChangeAsync(Channel2, "Alice", 2));
        }

        [TestMethod]
        public async Task LosingTheSourceAloneCannotReleaseAnUncommittedMove()
        {
            Clients.Channels[Channel2].ConnectedAccountLimit = 1;
            Session_OnChannel_ChoseCharacter_(2, Channel1, 42);
            Assert.AreEqual(2L, await Auth.ReserveChannelChangeAsync(Channel1, "Alice", [2], 2, true, false));
            Assert.IsTrue(await Auth.ConfirmChannelChangeAsync(Channel1, "Alice", 2, 2));
            Channel_IsRemoved(Channel1);
            Assert.IsFalse(Hub.Unsubscribe(Channel1, 2));
            Assert.IsFalse(Hub.Unsubscribe(Channel1, 2, "Bob"));
            Assert.IsFalse(Hub.Unsubscribe(Channel2, 2, "Alice"));
            var arrival = Auth.RedeemChannelChangeAsync(Channel2, "Alice", 2);
            Assert.IsFalse(arrival.IsCompleted);
            await Auth.CancelChannelChangeAsync(Channel1, "Alice", 2);
            Assert.IsNull(await arrival);
            Assert.AreEqual(2L, await Auth.ReserveChannelChangeAsync(Channel1, "Bob", [2], 3, true, false));
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task AnArrivalThatOvertakesTheReleaseWaitsForItsOutcome(bool handOver)
        {
            Clients.Channels[Channel2].ConnectedAccountLimit = 1;
            Session_OnChannel_ChoseCharacter_(2, Channel1, 42);
            Assert.AreEqual(2L, await Auth.ReserveChannelChangeAsync(Channel1, "Alice", [2], 2, true, false));
            Assert.IsTrue(await Auth.ConfirmChannelChangeAsync(Channel1, "Alice", 2, 2));
            Assert.IsNull(await Auth.RedeemChannelChangeAsync(Channel1, "Alice", 2));
            Assert.IsNull(await Auth.RedeemChannelChangeAsync(Channel2, "Alice", 3));

            var arrival = Auth.RedeemChannelChangeAsync(Channel2, "Alice", 2);
            Assert.IsFalse(arrival.IsCompleted);
            Assert.IsTrue(Hub.Unsubscribe(Channel1, 2, handOver ? "Alice" : null));

            var grant = await arrival;
            Assert.AreEqual(handOver, grant != null);
            if (handOver)
            {
                Assert.IsTrue(grant?.MfaValidated);
            }
            Assert.IsNull(await Auth.RedeemChannelChangeAsync(Channel2, "Alice", 2));
        }

        [TestMethod]
        public async Task ASlowDepartureLeavesTheFullTimeToReconnect()
        {
            Clients.Channels[Channel2].ConnectedAccountLimit = 1;
            Session_OnChannel_ChoseCharacter_(2, Channel1, 42);
            Assert.AreEqual(2L, await Auth.ReserveChannelChangeAsync(Channel1, "Alice", [2], 2, true, false));

            Assert.IsNull(await Auth.RedeemChannelChangeAsync(Channel2, "Alice", 2));
            Clock.Advance(Duration.FromSeconds(14));
            Assert.IsNull(await Auth.ReserveChannelChangeAsync(Channel1, "Bob", [2], 3, true, false));
            Assert.IsTrue(await Auth.ConfirmChannelChangeAsync(Channel1, "Alice", 2, 2));
            Clock.Advance(Duration.FromSeconds(119));
            Assert.IsNull(await Auth.ReserveChannelChangeAsync(Channel1, "Bob", [2], 3, true, false));
            Assert.IsTrue(Hub.Unsubscribe(Channel1, 2, "Alice"));
            Assert.AreEqual(Clock.GetCurrentInstant() + AuthCodeService.ChannelChangeLifetime, Clients.Expected[42].Until);

            Clock.Advance(AuthCodeService.ChannelChangeLifetime - Duration.FromSeconds(1));
            Assert.IsTrue((await Auth.RedeemChannelChangeAsync(Channel2, "Alice", 2))?.MfaValidated);
            Assert.IsNull(await Auth.RedeemChannelChangeAsync(Channel2, "Alice", 2));
            Assert.IsNull(await Auth.ReserveChannelChangeAsync(Channel1, "Bob", [2], 3, true, false));
            Clock.Advance(Duration.FromSeconds(1));
            Assert.AreEqual(2L, await Auth.ReserveChannelChangeAsync(Channel1, "Bob", [2], 3, true, false));
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(30)]
        public async Task LosingTheConfirmationReplyAndCancellationDoesNotTurnALogoutIntoAMove(int seconds)
        {
            Clients.Channels[Channel2].ConnectedAccountLimit = 1;
            Session_OnChannel_ChoseCharacter_(2, Channel1, 42);
            Assert.AreEqual(2L, await Auth.ReserveChannelChangeAsync(Channel1, "Alice", [2], 2, true, false));
            Assert.IsTrue(await Auth.ConfirmChannelChangeAsync(Channel1, "Alice", 2, 2));

            Clock.Advance(Duration.FromSeconds(seconds));
            Assert.IsTrue(Hub.Unsubscribe(Channel1, 2));
            Assert.IsFalse(Clients.Expected.ContainsKey(42));
            Assert.IsNull(await Auth.RedeemChannelChangeAsync(Channel2, "Alice", 2));
            Assert.AreEqual(2L, await Auth.ReserveChannelChangeAsync(Channel1, "Bob", [2], 3, true, false));
        }

        [TestMethod]
        public async Task LosingTheReservationReplyDoesNotMakeAnOrdinaryLogoutAChannelChange()
        {
            Clients.Channels[Channel2].ConnectedAccountLimit = 1;
            AccountIsSubscribed_WithSession_OnChannel_("Alice", 2, Channel1);
            Assert.AreEqual(2L, await Auth.ReserveChannelChangeAsync(Channel1, "Alice", [2], 2, true, false));

            Assert.IsTrue(Hub.Unsubscribe(Channel1, 2));
            Assert.IsNull(await Auth.RedeemChannelChangeAsync(Channel2, "Alice", 2));
            Assert.AreEqual(2L, await Auth.ReserveChannelChangeAsync(Channel1, "Bob", [2], 3, true, false));
        }

        [TestMethod]
        public async Task AChannelCanReserveBeforeReclaimingItsSession()
        {
            Clients.Channels[Channel2].ConnectedAccountLimit = 1;
            Assert.AreEqual(2L, await Auth.ReserveChannelChangeAsync(Channel1, "Alice", [2], 2, true, false));
            Assert.IsFalse(await Auth.ConfirmChannelChangeAsync(Channel1, "Alice", 2, 2));
            Assert.IsNull(await Auth.RedeemChannelChangeAsync(Channel2, "Alice", 2));

            ReclaimingAccount_WithSession_OnChannel_("Alice", 2, Channel1);
            Assert.IsTrue(await Auth.ConfirmChannelChangeAsync(Channel1, "Alice", 2, 2));
            Assert.IsTrue(Hub.Unsubscribe(Channel1, 2, "Alice"));
            Assert.IsNotNull(await Auth.RedeemChannelChangeAsync(Channel2, "Alice", 2));
            Assert.IsNull(await Auth.RedeemChannelChangeAsync(Channel2, "Alice", 2));
        }

        [TestMethod]
        public async Task AChannelThatReclaimsTheSameSessionCanFinishItsChange()
        {
            Clients.Channels[Channel2].ConnectedAccountLimit = 1;
            Session_OnChannel_ChoseCharacter_(2, Channel1, 42);
            Assert.AreEqual(2L, await Auth.ReserveChannelChangeAsync(Channel1, "Alice", [2], 2, true, false));

            var source = Clients.Channels[Channel1];
            Channel_IsRemoved(Channel1);
            Clients.Channels[Channel1] = source;
            Clients.ConnectedAccounts[Channel1] = new ConcurrentDictionary<long, Subscriber>();
            ReclaimingAccount_WithSession_OnChannel_("Alice", 2, Channel1);

            await Auth.CancelChannelChangeAsync(Channel1, "Alice", 3);
            Assert.IsFalse(await Auth.ConfirmChannelChangeAsync(Channel2, "Alice", 2, 2));
            Assert.IsFalse(await Auth.ConfirmChannelChangeAsync(Channel1, "Alice", 1, 2));
            Assert.IsFalse(await Auth.ConfirmChannelChangeAsync(Channel1, "Alice", 2, 3));
            Assert.IsTrue(await Auth.ConfirmChannelChangeAsync(Channel1, "Alice", 2, 2));
            Assert.IsTrue(Hub.Unsubscribe(Channel1, 2, "Alice"));
            Assert.IsNotNull(await Auth.RedeemChannelChangeAsync(Channel2, "Alice", 2));
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task ACancellationOrALostSourceCannotLeaveAPlaceHeld(bool cancel)
        {
            Clients.Channels[Channel2].ConnectedAccountLimit = 1;
            AccountIsSubscribed_WithSession_OnChannel_("Alice", 2, Channel1);
            Assert.AreEqual(2L, await Auth.ReserveChannelChangeAsync(Channel1, "Alice", [2], 2, true, false));

            if (cancel)
            {
                await Auth.CancelChannelChangeAsync(Channel1, "Alice", 2);
                Assert.IsTrue(Hub.Unsubscribe(Channel1, 2));
            }
            else
            {
                Channel_IsRemoved(Channel1);
                Clock.Advance(AuthCodeService.ChannelChangeLifetime);
            }

            Assert.IsNull(await Auth.RedeemChannelChangeAsync(Channel2, "Alice", 2));
            Assert.AreEqual(2L, await Auth.ReserveChannelChangeAsync(Channel1, "Bob", [2], 3, true, false));
        }

        [TestMethod]
        public async Task FirstSessionOfAnAccountIsAccepted()
        {
            await new Spec("First session of an account is accepted")
                .When(SubscribingAccount_WithSession_OnChannel_, "Alice", 2L, Channel1)
                .Then(TheSubscriptionShouldBeAccepted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANewSessionWaitsWhileTheChannelsFindAMasterThatRestarted()
        {
            await new Spec("A new session waits while the channels find a master that restarted")
                .Given(TheMasterHasJustStarted)
                .When(SubscribingAccount_WithSession_OnChannel_, "Alice", 4L, Channel2)
                .Then(TheSubscriptionShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASessionThatOutlivedTheMasterGetsItsAccountBackAtOnce()
        {
            await new Spec("A session that outlived the master gets its account back at once")
                .Given(TheMasterHasJustStarted)
                .When(ReclaimingAccount_WithSession_OnChannel_, "Alice", 2L, Channel1)
                .Then(TheSubscriptionShouldBeAccepted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASessionThatGotItsAccountBackCanUpdateItsSubscriptionAtOnce()
        {
            await new Spec("A session that got its account back can update its subscription at once")
                .Given(TheMasterHasJustStarted)
                .And(ReclaimingAccount_WithSession_OnChannel_, "Alice", 2L, Channel1)
                .When(SubscribingAccount_WithSession_OnChannel_, "Alice", 2L, Channel1)
                .Then(TheSubscriptionShouldBeAccepted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALateReclaimDoesNotTakeAwayTheCharacterChosenMeanwhile()
        {
            await new Spec("A late reclaim does not take away the character chosen meanwhile")
                .Given(Session_OnChannel_ChoseCharacter_, 2L, Channel1, 7L)
                .When(ReclaimingAccount_WithSession_OnChannel_, "Alice", 2L, Channel1)
                .Then(Session_OnChannel_ShouldPlayCharacter_, 2L, Channel1, 7L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EveryoneCatchesUpAfterASessionGotItsAccountBack()
        {
            await new Spec("Everyone catches up after a session got its account back")
                .Given(ReclaimingAccount_WithSession_OnChannel_, "Alice", 2L, Channel1)
                .When(TheOtherChannelsHadTimeToReturn)
                .Then(ACatchUp_BeDue, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NobodyCatchesUpAfterAnOrdinaryLogin()
        {
            await new Spec("Nobody catches up after an ordinary login")
                .Given(SubscribingAccount_WithSession_OnChannel_, "Alice", 2L, Channel1)
                .When(TheOtherChannelsHadTimeToReturn)
                .Then(ACatchUp_BeDue, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SecondSessionOfTheSameAccountIsRefused()
        {
            await new Spec("Second session of the same account is refused")
                .Given(AccountIsSubscribed_WithSession_OnChannel_, "Alice", 2L, Channel1)
                .When(SubscribingAccount_WithSession_OnChannel_, "Alice", 4L, Channel2)
                .Then(TheSubscriptionShouldBeRefused)
                .And(Channel_ShouldHoldNoSubscriber, Channel2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyOneOfTwoConcurrentSessionsOfAnAccountIsAccepted()
        {
            await new Spec("Only one of two concurrent sessions of an account is accepted")
                .WhenAsync(TwoSessionsOfTheSameAccountSubscribeAtOnce)
                .Then(ExactlyOneSubscriptionShouldBeAccepted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSameSessionCanUpdateItsSubscription()
        {
            await new Spec("The same session can update its subscription")
                .Given(AccountIsSubscribed_WithSession_OnChannel_, "Alice", 2L, Channel1)
                .When(SubscribingAccount_WithSession_OnChannel_, "Alice", 2L, Channel1)
                .Then(TheSubscriptionShouldBeAccepted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASessionIdHeldByAnotherAccountIsRefused()
        {
            await new Spec("A session id held by another account is refused")
                .Given(AccountIsSubscribed_WithSession_OnChannel_, "Alice", 2L, Channel1)
                .When(SubscribingAccount_WithSession_OnChannel_, "Bob", 2L, Channel1)
                .Then(TheSubscriptionShouldBeRefused)
                .And(Session_OnChannel_ShouldStillBelongTo_, 2L, Channel1, "Alice")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UnsubscribingReleasesTheAccount()
        {
            await new Spec("Unsubscribing releases the account")
                .Given(AccountIsSubscribed_WithSession_OnChannel_, "Alice", 2L, Channel1)
                .And(Session_IsUnsubscribedFromChannel_, 2L, Channel1)
                .When(SubscribingAccount_WithSession_OnChannel_, "Alice", 4L, Channel2)
                .Then(TheSubscriptionShouldBeAccepted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UnsubscribingAnotherIdKeepsTheAccountClaimed()
        {
            await new Spec("Unsubscribing another id keeps the account claimed")
                .Given(AccountIsSubscribed_WithSession_OnChannel_, "Alice", 2L, Channel1)
                .And(Session_IsUnsubscribedFromChannel_, 2L, Channel2)
                .When(SubscribingAccount_WithSession_OnChannel_, "Alice", 4L, Channel2)
                .Then(TheSubscriptionShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RemovingAChannelReleasesItsAccounts()
        {
            await new Spec("Removing a channel releases its accounts")
                .Given(AccountIsSubscribed_WithSession_OnChannel_, "Alice", 2L, Channel1)
                .And(Channel_IsRemoved, Channel1)
                .When(SubscribingAccount_WithSession_OnChannel_, "Alice", 4L, Channel2)
                .Then(TheSubscriptionShouldBeAccepted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SubscribersOfEveryChannelAreListedWithTheirChannel()
        {
            await new Spec("Subscribers of every channel are listed with their channel")
                .Given(AccountIsSubscribed_WithSession_OnChannel_, "Alice", 2L, Channel1)
                .And(AccountIsSubscribed_WithSession_OnChannel_, "Bob", 4L, Channel2)
                .WhenAsync(TheSubscribersAreListed)
                .Then(TheSubscribersShouldBe, "Alice@1,Bob@2")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASubscriberWithoutAnAccountNameIsRefused()
        {
            await new Spec("A subscriber without an account name is refused")
                .When(SubscribingANamelessSessionOnChannel_, Channel1)
                .Then(TheSubscriptionShouldBeRefused)
                .And(Channel_ShouldHoldNoSubscriber, Channel1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SubscribingOnAnUnknownChannelIsRefused()
        {
            await new Spec("Subscribing on an unknown channel is refused")
                .When(SubscribingAccount_WithSession_OnChannel_, "Alice", 2L, "world-9")
                .Then(TheSubscriptionShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMasterCannotSubscribeItself()
        {
            await new Spec("The master cannot subscribe itself")
                .WhenAsync(TheMasterSubscribesThroughTheChannelApi)
                .Then(TheMasterShouldRefuseToActAsAChannel)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMasterCannotUnsubscribeItself()
        {
            await new Spec("The master cannot unsubscribe itself")
                .WhenAsync(TheMasterUnsubscribesThroughTheChannelApi)
                .Then(TheMasterShouldRefuseToActAsAChannel)
                .ExecuteAsync();
        }

        private async Task TheSubscribersAreListed() => Subscribers = await Hub.GetSubscribersAsync();

        private void TheSubscribersShouldBe(string expected) =>
            Assert.AreEqual(expected,
                string.Join(",", Subscribers.OrderBy(s => s.Name).Select(s => $"{s.Name}@{s.ChannelId}")));

        private void SubscribingANamelessSessionOnChannel_(string channel) =>
            Result = Hub.Subscribe(channel, new Subscriber { Id = 2 });

        private async Task TheMasterSubscribesThroughTheChannelApi()
        {
            try
            {
                await Hub.SubscribeAsync(new Subscriber { Id = 2, Name = "Alice" });
            }
            catch (InvalidOperationException e)
            {
                Failure = e;
            }
        }

        private async Task TheMasterUnsubscribesThroughTheChannelApi()
        {
            try
            {
                await Hub.UnsubscribeAsync(2);
            }
            catch (InvalidOperationException e)
            {
                Failure = e;
            }
        }

        private void TheMasterShouldRefuseToActAsAChannel() => Assert.IsInstanceOfType<InvalidOperationException>(Failure);

        private void AccountIsSubscribed_WithSession_OnChannel_(string name, long sessionId, string channel) =>
            Assert.IsTrue(Hub.Subscribe(channel, new Subscriber { Id = sessionId, Name = name }));

        private void SubscribingAccount_WithSession_OnChannel_(string name, long sessionId, string channel) =>
            Result = Hub.Subscribe(channel, new Subscriber { Id = sessionId, Name = name });

        private void Session_OnChannel_ChoseCharacter_(long sessionId, string channel, long characterId) =>
            Hub.Subscribe(channel, new Subscriber
            {
                Id = sessionId, Name = "Alice", ConnectedCharacter = new Data.WebApi.Character { Id = characterId, Name = "Al" }
            });

        private void Session_OnChannel_ShouldPlayCharacter_(long sessionId, string channel, long characterId) =>
            Assert.AreEqual(characterId, Clients.ConnectedAccounts[channel][sessionId].ConnectedCharacter?.Id);

        private void TheOtherChannelsHadTimeToReturn() => Clock.Advance(ChannelHub.ReturnWindow);

        private void ACatchUp_BeDue(bool due) => Assert.AreEqual(due, Clients.TryStartCatchUp(Clock.GetCurrentInstant()));

        private void TheMasterHasJustStarted() => Clock.Advance(-ChannelHub.ReturnWindow);

        private void ReclaimingAccount_WithSession_OnChannel_(string name, long sessionId, string channel) =>
            Result = Hub.Subscribe(channel, new Subscriber { Id = sessionId, Name = name }, isReclaim: true);

        private void Session_IsUnsubscribedFromChannel_(long sessionId, string channel) => Hub.Unsubscribe(channel, sessionId);

        private void Channel_IsRemoved(string channel) => World.Create<ChannelHub>().RemoveChannel(channel);

        private async Task TwoSessionsOfTheSameAccountSubscribeAtOnce()
        {
            using var barrier = new Barrier(2);
            var first = Task.Run(() =>
            {
                barrier.SignalAndWait();
                return Hub.Subscribe(Channel1, new Subscriber { Id = 2, Name = "Alice" });
            });
            var second = Task.Run(() =>
            {
                barrier.SignalAndWait();
                return Hub.Subscribe(Channel2, new Subscriber { Id = 4, Name = "Alice" });
            });
            RaceResults = await Task.WhenAll(first, second);
        }

        private void TheSubscriptionShouldBeAccepted() => Assert.IsTrue(Result);

        private void TheSubscriptionShouldBeRefused() => Assert.IsFalse(Result);

        private void ExactlyOneSubscriptionShouldBeAccepted()
        {
            Assert.AreEqual(1, RaceResults.Count(r => r));
            Assert.AreEqual(1, Clients.ConnectedAccounts.Values.Sum(c => c.Count));
        }

        private void Channel_ShouldHoldNoSubscriber(string channel) => Assert.AreEqual(0, Clients.ConnectedAccounts[channel].Count);

        private void Session_OnChannel_ShouldStillBelongTo_(long sessionId, string channel, string name) =>
            Assert.AreEqual(name, Clients.ConnectedAccounts[channel][sessionId].Name);
    }
}
