//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Core;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.InterChannelCommunication
{
    [TestClass]
    public class ChannelHubRegistryTests
    {
        private const string First = "world-1";
        private const string Second = "world-2";

        private TestWorld World;
        private MasterClientList Clients;
        private ChannelHub Hub;
        private bool Answer;
        private PingChannelReply? Ping;
        private Exception? Thrown;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Clients = new MasterClientList();
            World.Inject(Clients);
            Hub = World.Create<ChannelHub>();
        }

        [TestMethod]
        public async Task AChannelBoundInMaintenanceReportsIt()
        {
            await new Spec("A channel bound in maintenance reports it")
                .Given(Channel_IsBound_, First, true)
                .WhenAsync(AskingWhether_IsInMaintenance, First)
                .Then(TheAnswerShouldBe_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnknownChannelIsNotInMaintenance()
        {
            await new Spec("An unknown channel is not in maintenance")
                .WhenAsync(AskingWhether_IsInMaintenance, First)
                .Then(TheAnswerShouldBe_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChannelMaintenanceOnlyTouchesThatChannel()
        {
            await new Spec("Channel maintenance only touches that channel")
                .Given(Channel_IsBound_, First, false)
                .And(Channel_IsBound_, Second, false)
                .WhenAsync(Channel_AsksForMaintenance_, First, false, true)
                .Then(Channel_MaintenanceShouldBe_, First, true)
                .And(Channel_MaintenanceShouldBe_, Second, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GlobalMaintenanceTouchesEveryChannel()
        {
            await new Spec("Global maintenance touches every channel")
                .Given(Channel_IsBound_, First, false)
                .And(Channel_IsBound_, Second, false)
                .WhenAsync(Channel_AsksForMaintenance_, First, true, true)
                .Then(Channel_MaintenanceShouldBe_, First, true)
                .And(Channel_MaintenanceShouldBe_, Second, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GlobalMaintenanceCanBeLifted()
        {
            await new Spec("Global maintenance can be lifted")
                .Given(Channel_IsBound_, First, true)
                .And(Channel_IsBound_, Second, true)
                .WhenAsync(Channel_AsksForMaintenance_, First, true, false)
                .Then(Channel_MaintenanceShouldBe_, First, false)
                .And(Channel_MaintenanceShouldBe_, Second, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABoundChannelAnswersItsPing()
        {
            await new Spec("A bound channel answers its ping")
                .Given(Channel_IsBound_, First, false)
                .And(TheClockMoves_Seconds, 10L)
                .When(Channel_Pings, First)
                .Then(TheAnswerShouldBe_, true)
                .And(Channel_ShouldBeLastSeenNow, First)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APingCarriesTheChannelsMaintenance()
        {
            await new Spec("A ping carries the channel's maintenance")
                .Given(Channel_IsBound_, First, true)
                .When(Channel_Pings, First)
                .Then(ThePingShouldReportMaintenance_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChannelBindingAgainReleasesTheAccountsItHeld()
        {
            await new Spec("A channel binding again releases the accounts it held")
                .Given(Channel_IsBound_, First, false)
                .And(Channel_IsBound_, Second, false)
                .And(Account_IsClaimedOn_, "alpha", First)
                .And(Account_IsClaimedOn_, "beta", Second)
                .When(Channel_IsBound_, First, false)
                .Then(Account_ShouldBeFree, "alpha")
                .And(Account_ShouldBeClaimedOn_, "beta", Second)
                .And(Channel_ShouldHoldNoAccount, First)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnknownChannelPingIsRefused()
        {
            await new Spec("An unknown channel ping is refused")
                .When(Channel_Pings, First)
                .Then(TheAnswerShouldBe_, false)
                .And(Channel_ShouldNotBeTracked, First)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EachBoundChannelGetsItsOwnId()
        {
            await new Spec("Each bound channel gets its own id")
                .Given(Channel_IsBound_, First, false)
                .And(Channel_IsBound_, Second, false)
                .Then(Channel_ShouldHaveId_, First, 1)
                .And(Channel_ShouldHaveId_, Second, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChannelThatComesBackKeepsItsId()
        {
            await new Spec("A channel that comes back keeps its id")
                .Given(Channel_IsBound_, First, false)
                .And(Channel_IsBound_, Second, false)
                .And(Channel_IsRemoved, First)
                .When(Channel_IsBound_, First, false)
                .Then(Channel_ShouldHaveId_, First, 1)
                .And(Channel_ShouldHaveId_, Second, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChannelsKeepTheIdsTheyHadOnAMasterThatRestarted()
        {
            await new Spec("Channels keep the ids they had on a master that restarted")
                .Given(Channel_IsBoundWithId_, Second, 2L)
                .And(Channel_IsBoundWithId_, First, 1L)
                .When(Channel_IsBound_, "world-3", false)
                .Then(Channel_ShouldHaveId_, First, 1)
                .And(Channel_ShouldHaveId_, Second, 2)
                .And(Channel_ShouldHaveId_, "world-3", 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnIdAlreadyTakenIsNotGivenTwice()
        {
            await new Spec("An id held by a channel numbered here for a while is not given to another")
                .Given(Channel_IsBound_, First, false)
                .And(AMinutePasses)
                .When(Channel_IsBoundWithId_, Second, 1L)
                .Then(Channel_ShouldHaveId_, First, 1)
                .And(Channel_ShouldHaveId_, Second, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChannelComingBackTakesItsIdFromANewOne()
        {
            await new Spec("A channel coming back to a master that restarted takes its id back from a world that just started")
                .Given(Channel_IsBound_, First, false)
                .And(Account_IsClaimedOn_, "alpha", First)
                .When(Channel_IsBoundWithId_, Second, 1L)
                .And(Channel_Pings, First)
                .Then(Channel_ShouldHaveId_, Second, 1)
                .And(Channel_ShouldHaveId_, First, 2)
                .And(ThePingShouldCarryId_, 2L)
                .And(TheSubscribersOf_ShouldBeOnChannel_, First, 2L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APingCarriesTheChannelsId()
        {
            await new Spec("A ping carries the channel's id")
                .Given(Channel_IsBound_, First, false)
                .And(Channel_IsBound_, Second, false)
                .When(Channel_Pings, Second)
                .Then(ThePingShouldCarryId_, 2L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RemovingAChannelReleasesItsAccountsOnly()
        {
            await new Spec("Removing a channel releases its accounts only")
                .Given(Channel_IsBound_, First, false)
                .And(Channel_IsBound_, Second, false)
                .And(Account_IsClaimedOn_, "alpha", First)
                .And(Account_IsClaimedOn_, "beta", Second)
                .When(Channel_IsRemoved, First)
                .Then(Channel_ShouldNotBeTracked, First)
                .And(Account_ShouldBeFree, "alpha")
                .And(Account_ShouldBeClaimedOn_, "beta", Second)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RemovingAnUnknownChannelDoesNothing()
        {
            await new Spec("Removing an unknown channel does nothing")
                .Given(Channel_IsBound_, Second, false)
                .And(Account_IsClaimedOn_, "beta", Second)
                .When(Channel_IsRemoved, First)
                .Then(Account_ShouldBeClaimedOn_, "beta", Second)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMasterRefusesToActAsAChannel()
        {
            await new Spec("The master refuses to act as a channel")
                .WhenAsync(TheMasterIsPinged)
                .Then(AnInvalidOperationShouldBeThrown)
                .ExecuteAsync();
        }

        private void Channel_IsBound_(string key, bool maintenance)
        {
            _ = ChannelHubReceiver.Handle(new ChannelBindRequest(key, new Channel
            {
                ClientName = key, Host = "127.0.0.1", Port = 1337, ServerId = 1,
                ClientType = ServerType.WorldServer, StartInMaintenance = maintenance,
            }), Hub);
        }

        private void Channel_IsBoundWithId_(string key, long id)
        {
            _ = ChannelHubReceiver.Handle(new ChannelBindRequest(key, new Channel
            {
                ClientName = key, Host = "127.0.0.1", Port = 1337, ServerId = 1,
                ClientType = ServerType.WorldServer, RegisteredId = id,
            }), Hub);
        }

        private void AMinutePasses() => World.Clock.AdvanceMinutes(1);

        private void TheSubscribersOf_ShouldBeOnChannel_(string key, long id) =>
            Assert.IsTrue(Clients.ConnectedAccounts[key].Values.All(s => s.ChannelId == id));

        private void ThePingShouldCarryId_(long expected) => Assert.AreEqual(expected, Ping?.Id);

        private void Account_IsClaimedOn_(string account, string key)
        {
            Clients.AccountClaims[account] = new AccountClaim(key, 1);
            Clients.ConnectedAccounts[key][1] = new Subscriber { Id = 1, Name = account };
        }

        private async Task AskingWhether_IsInMaintenance(string key)
        {
            Answer = (await ChannelHubReceiver.Handle(new ChannelIsInMaintenanceRequest(key), Hub)).Value;
        }

        private Task Channel_AsksForMaintenance_(string key, bool global, bool value) =>
            ChannelHubReceiver.Handle(new ChannelSetMaintenanceRequest(key, global, value), Hub);

        private void Channel_Pings(string key)
        {
            Ping = ChannelHub.Handle(new PingChannelRequest(key), Hub);
            Answer = Ping.IsRegistered;
        }

        private void ThePingShouldReportMaintenance_(bool expected) => Assert.AreEqual(expected, Ping?.IsMaintenance);

        private void Channel_ShouldHoldNoAccount(string key) => Assert.IsTrue(Clients.ConnectedAccounts[key].IsEmpty);

        private void TheClockMoves_Seconds(long seconds) => World.Clock.AdvanceSeconds(seconds);

        private void Channel_IsRemoved(string key) => Hub.RemoveChannel(key);

        private async Task TheMasterIsPinged()
        {
            try
            {
                await Hub.Ping();
            }
            catch (InvalidOperationException ex)
            {
                Thrown = ex;
            }
        }

        private void TheAnswerShouldBe_(bool expected) => Assert.AreEqual(expected, Answer);

        private void Channel_MaintenanceShouldBe_(string key, bool expected) =>
            Assert.AreEqual(expected, Clients.Channels[key].IsMaintenance);

        private void Channel_ShouldBeLastSeenNow(string key) =>
            Assert.AreEqual(World.Clock.GetCurrentInstant(), Clients.LastSeen[key]);

        private void Channel_ShouldNotBeTracked(string key)
        {
            Assert.IsFalse(Clients.Channels.ContainsKey(key));
            Assert.IsFalse(Clients.LastSeen.ContainsKey(key));
            Assert.IsFalse(Clients.ConnectedAccounts.ContainsKey(key));
        }

        private void Channel_ShouldHaveId_(string key, int id) => Assert.AreEqual(id, Clients.Channels[key].Id);

        private void Account_ShouldBeFree(string account) => Assert.IsFalse(Clients.AccountClaims.ContainsKey(account));

        private void Account_ShouldBeClaimedOn_(string account, string key) =>
            Assert.AreEqual(key, Clients.AccountClaims[account].ChannelKey);

        private void AnInvalidOperationShouldBeThrown() => Assert.IsNotNull(Thrown);
    }
}
