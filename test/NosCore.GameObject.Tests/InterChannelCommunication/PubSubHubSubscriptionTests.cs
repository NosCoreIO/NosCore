//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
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
using Wolverine;

namespace NosCore.GameObject.Tests.InterChannelCommunication
{
    [TestClass]
    public class PubSubHubSubscriptionTests
    {
        private const string Channel1 = "world-1";
        private const string Channel2 = "world-2";

        private readonly FakeClock Clock = new(Instant.FromUtc(2026, 1, 1, 0, 0));
        private MasterClientList Clients;
        private PubSubHub Hub;
        private bool Result;
        private bool[] RaceResults = [];
        private List<Subscriber> Subscribers = new();
        private Exception? Failure;

        [TestInitialize]
        public void Setup()
        {
            Clients = new MasterClientList { StartedAt = Clock.GetCurrentInstant() };
            Clock.Advance(ChannelHub.ReturnWindow);
            foreach (var (key, id) in new[] { (Channel1, 1), (Channel2, 2) })
            {
                Clients.Channels[key] = new ChannelInfo { Host = "127.0.0.1", Id = id, Type = ServerType.WorldServer };
                Clients.ConnectedAccounts[key] = new ConcurrentDictionary<long, Subscriber>();
            }

            Hub = new PubSubHub(Clients, new Mock<IMessageBus>().Object, new MessagingConfiguration(), Clock);
        }

        [TestMethod]
        public async Task ACharacterStillLoadingCannotRestoreTheAddressAfterSignOut()
        {
            var auth = new AuthHub(new AuthCodeService(Clock), Clients, Clock);
            var player = new Subscriber { Id = 2, Name = "Alice", Registration = Guid.NewGuid() };
            Assert.IsTrue(Hub.Subscribe(Channel1, player));
            await auth.RegisterSessionIpAsync("Alice", player.Registration, "127.0.0.1");
            var chosen = new Subscriber
            {
                Id = 2, Name = "Alice", Registration = player.Registration,
                ConnectedCharacter = new Character { Id = 7, Name = "Clover" }
            };

            await auth.UnregisterSessionIpAsync("Alice", player.Registration);
            Assert.AreSame(player, Clients.ConnectedAccounts[Channel1][player.Id]);
            Assert.AreEqual(player.Registration, Clients.AccountClaims["Alice"].Registration);
            Assert.IsTrue(Hub.Subscribe(Channel1, chosen, address: "127.0.0.1"));
            await auth.RegisterSessionIpAsync("Alice", player.Registration, "127.0.0.1");
            Assert.IsNull(await auth.GetSessionIpAsync("Alice"));
            Assert.IsTrue(Clients.IsOnline(7));

            Clock.Advance(Duration.FromSeconds(21));
            var channel = new ChannelHub(NullLogger<ChannelHub>.Instance, Clients, TestLocalizers.Log, Clock);
            channel.PingChannel(Channel1);
            new ChannelPresenceMonitor(Clients, channel, Clock, TimeProvider.System).Sweep();
            Assert.IsTrue(Hub.Subscribe(Channel1, chosen, Clock.GetCurrentInstant(), "127.0.0.1"));
            Assert.IsNull(await auth.GetSessionIpAsync("Alice"));

            Assert.IsTrue(Hub.Unsubscribe(Channel1, player.Id, player.Registration));
            Assert.IsFalse(Hub.Subscribe(Channel1, chosen, Clock.GetCurrentInstant(), "127.0.0.1"));
            Assert.IsEmpty(await Hub.GetSubscribersAsync());
        }

        [TestMethod]
        public async Task AReclaimInFlightAtSignOutCannotRestoreTheAddressAfterARebind()
        {
            var auth = new AuthHub(new AuthCodeService(Clock), Clients, Clock);
            var player = new Subscriber { Id = 2, Name = "Alice", Registration = Guid.NewGuid() };
            Assert.IsTrue(Hub.Subscribe(Channel1, player));
            await auth.RegisterSessionIpAsync("Alice", player.Registration, "127.0.0.1");

            var channel = new ChannelHub(NullLogger<ChannelHub>.Instance, Clients, TestLocalizers.Log, Clock);
            await channel.Bind(Channel1, new Channel
            {
                ClientName = Channel1, Host = "127.0.0.1", ClientType = ServerType.WorldServer
            });
            var reclaim = new SubscribeRequest(Channel1, player, Clock.GetCurrentInstant(), "127.0.0.1");
            await auth.UnregisterSessionIpAsync("Alice", player.Registration);

            Assert.IsTrue(PubSubHub.Handle(reclaim, Hub).Value);
            Assert.IsNull(await auth.GetSessionIpAsync("Alice"));
            Assert.IsTrue(Hub.Unsubscribe(Channel1, player.Id, player.Registration));

            var next = new Subscriber { Id = 2, Name = "Alice", Registration = Guid.NewGuid() };
            Assert.IsTrue(Hub.Subscribe(Channel1, next, address: "127.0.0.2"));
            Assert.IsFalse(Hub.Unsubscribe(Channel1, player.Id, player.Registration));
            Assert.AreEqual("127.0.0.2", await auth.GetSessionIpAsync("Alice"));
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
        [DataRow("Alice", true)]
        [DataRow("Alice", false)]
        [DataRow("Bob", true)]
        [DataRow("Bob", false)]
        public void AReusedSessionNumberDoesNotLetAnOldSelectionReplaceOrRemoveTheNewPlayer(string name, bool reclaim)
        {
            var next = new Subscriber { Id = 2, Name = name, Registration = Guid.NewGuid() };
            var old = new Subscriber { Id = 2, Name = "Alice", Registration = Guid.NewGuid() };
            Assert.IsTrue(Hub.Subscribe(Channel1, next, Clock.GetCurrentInstant()));

            Assert.IsFalse(Hub.Subscribe(Channel1, old, reclaim ? Clock.GetCurrentInstant() : null));
            Assert.IsFalse(Hub.Unsubscribe(Channel1, old.Id, old.Registration));
            Assert.AreSame(next, Clients.ConnectedAccounts[Channel1][next.Id]);
            Assert.IsTrue(Clients.AccountClaims.ContainsKey(name));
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
        public void ADelayedOptionUpdateCannotBringBackAPlayerWhoLeft()
        {
            var registration = Guid.NewGuid();
            var update = new Subscriber
            {
                Id = 2, Name = "Alice", Registration = registration,
                ConnectedCharacter = new Data.WebApi.Character { Id = 7, Name = "Al", WhisperBlocked = true }
            };
            Assert.IsTrue(Hub.Subscribe(Channel1, new Subscriber { Id = 2, Name = "Alice", Registration = registration }));
            Assert.IsTrue(Hub.Unsubscribe(Channel1, 2, registration));

            Assert.IsFalse(Hub.Subscribe(Channel1, update));
            Assert.IsFalse(Clients.IsOnline(7));
            Assert.IsFalse(Clients.AccountClaims.ContainsKey("Alice"));
        }

        [TestMethod]
        public void UpdatingASubscriberCannotPreventReleaseOfTheSameSignIn()
        {
            var registration = Guid.NewGuid();
            Subscriber Player() => new() { Id = 2, Name = "Alice", Registration = registration };

            bool? refreshed = null;
            var releasing = false;
            var lookups = 0;
            var ids = EqualityComparer<long>.Create((x, y) => x == y, id =>
            {
                // Release looks up the subscriber, then looks up the same key to remove it.
                // Run the refresh between those operations without relying on thread scheduling.
                if (releasing && ++lookups == 2)
                {
                    refreshed = Hub.Subscribe(Channel1, Player());
                }

                return id.GetHashCode();
            });
            Clients.ConnectedAccounts[Channel1] = new ConcurrentDictionary<long, Subscriber>(ids);
            Assert.IsTrue(Hub.Subscribe(Channel1, Player()));

            releasing = true;
            Assert.IsTrue(Hub.Unsubscribe(Channel1, 2, registration));
            Assert.AreEqual(false, refreshed);
            Assert.IsFalse(Clients.ConnectedAccounts[Channel1].ContainsKey(2));
            Assert.IsFalse(Clients.AccountClaims.ContainsKey("Alice"));
        }

        [TestMethod]
        public void AReclaimThatOutlivesTheReleaseRecordCannotBringBackThePlayer()
        {
            var player = new Subscriber { Id = 2, Name = "Alice", Registration = Guid.NewGuid() };
            var delayed = new SubscribeRequest(Channel1, player, Clock.GetCurrentInstant() + Duration.FromSeconds(9));
            Assert.IsFalse(Hub.Unsubscribe(Channel1, player.Id, player.Registration));
            Assert.IsFalse(PubSubHub.Handle(delayed, Hub).Value);

            Clock.Advance(Duration.FromSeconds(21));
            var channel = new ChannelHub(NullLogger<ChannelHub>.Instance, Clients, TestLocalizers.Log, Clock);
            new ChannelPresenceMonitor(Clients, channel, Clock, TimeProvider.System).Sweep();

            Assert.IsNull(PubSubHub.Handle(delayed, Hub).Value);
            Assert.IsTrue(Hub.Subscribe(Channel1, new Subscriber { Id = 2, Name = "Alice", Registration = Guid.NewGuid() }));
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
                await Hub.UnsubscribeAsync(2, default);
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

        private void Session_OnChannel_ChoseCharacter_(long sessionId, string channel, long characterId)
        {
            AccountIsSubscribed_WithSession_OnChannel_("Alice", sessionId, channel);
            Assert.IsTrue(Hub.Subscribe(channel, new Subscriber
            {
                Id = sessionId, Name = "Alice", ConnectedCharacter = new Data.WebApi.Character { Id = characterId, Name = "Al" }
            }));
        }

        private void Session_OnChannel_ShouldPlayCharacter_(long sessionId, string channel, long characterId) =>
            Assert.AreEqual(characterId, Clients.ConnectedAccounts[channel][sessionId].ConnectedCharacter?.Id);

        private void TheOtherChannelsHadTimeToReturn() => Clock.Advance(ChannelHub.ReturnWindow);

        private void ACatchUp_BeDue(bool due) => Assert.AreEqual(due, Clients.TryStartCatchUp(Clock.GetCurrentInstant(), out _));

        private void TheMasterHasJustStarted() => Clock.Advance(-ChannelHub.ReturnWindow);

        private void ReclaimingAccount_WithSession_OnChannel_(string name, long sessionId, string channel) =>
            Result = Hub.Subscribe(channel, new Subscriber { Id = sessionId, Name = name }, Clock.GetCurrentInstant());

        private void Session_IsUnsubscribedFromChannel_(long sessionId, string channel) => Hub.Unsubscribe(channel, sessionId, default);

        private void Channel_IsRemoved(string channel) =>
            new ChannelHub(NullLogger<ChannelHub>.Instance, Clients, TestLocalizers.Log,
                new FakeClock(Instant.FromUtc(2026, 1, 1, 0, 0))).RemoveChannel(channel);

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
