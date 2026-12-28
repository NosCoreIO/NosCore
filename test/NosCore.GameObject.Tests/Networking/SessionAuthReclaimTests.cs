//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Shared.I18N;
using SpecLight;

namespace NosCore.GameObject.Tests.Networking
{
    [TestClass]
    public class SessionAuthReclaimTests
    {
        private const string Address = "10.0.0.7";

        private readonly Mock<IPubSubHub> PubSubHub = new();
        private readonly Mock<IAuthHub> AuthHub = new();
        private SessionAuth Auth;
        private bool Answer;
        private bool MasterHoldsTheAccount;
        private bool MasterHoldsTheAddress;
        private TaskCompletionSource<bool> MasterAnswer = new();
        private Task<bool> Reclaim = Task.FromResult(false);

        [TestInitialize]
        public void Setup()
        {
            PubSubHub.Setup(h => h.SubscribeAsync(It.IsAny<Subscriber>())).ReturnsAsync(true);
            PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>())).ReturnsAsync(true);
            Auth = new SessionAuth(PubSubHub.Object, AuthHub.Object, NullLogger.Instance,
                new Mock<ILogLanguageLocalizer<LogLanguageKey>>().Object)
            {
                Account = new AccountDto { Name = "alpha" },
            };
        }

        [TestMethod]
        public async Task AReclaimedSessionRegistersItsAddressAgain()
        {
            await new Spec("A reclaimed session registers its address again")
                .GivenAsync(TheSessionHasClaimedItsAccountFrom_, Address)
                .WhenAsync(TheSessionReclaimsItsAccount)
                .Then(TheAnswerShouldBe_, true)
                .And(TheAddress_ShouldHaveBeenRegistered_Times, Address, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARefusedReclaimRegistersNoAddress()
        {
            await new Spec("A refused reclaim registers no address")
                .GivenAsync(TheSessionHasClaimedItsAccountFrom_, Address)
                .And(TheMasterGaveTheAccountToAnotherSession)
                .WhenAsync(TheSessionReclaimsItsAccount)
                .Then(TheAnswerShouldBe_, false)
                .And(TheAddress_ShouldHaveBeenRegistered_Times, Address, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASessionThatClaimedNothingHasNothingToReclaim()
        {
            await new Spec("A session that claimed nothing has nothing to reclaim")
                .WhenAsync(TheSessionReclaimsItsAccount)
                .Then(TheAnswerShouldBe_, true)
                .And(NothingShouldBeSubscribed)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task ASessionLeavingWhileItReclaimsLeavesNothingClaimed(bool handOver)
        {
            await new Spec("A session leaving while it reclaims leaves nothing claimed")
                .GivenAsync(TheSessionHasClaimedItsAccountFrom_, Address)
                .And(TheMasterTracksWhatItHolds)
                .And(TheSessionStartsReclaimingItsAccount)
                .And(TheSessionLeaves_, handOver)
                .AndAsync(TheDepartingSessionSkipsAnotherReclaim)
                .WhenAsync(TheMasterAcceptsTheReclaim)
                .Then(TheMasterShouldHoldNeitherTheAccountNorItsAddress)
                .And(TheClaimShouldBeReleasedForTheMove_, handOver)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMapKeepsRunningWhileAHandoverWaitsForAReclaim()
        {
            await TheSessionHasClaimedItsAccountFrom_(Address);
            TheMasterTracksWhatItHolds();
            TheSessionStartsReclaimingItsAccount();
            var map = new MapExecutor();
            Release = map.RunHandlerAsync(() => Auth.ReleaseAsync(handOver: true));
            try
            {
                await map.RunAsync(() => Task.CompletedTask).WaitAsync(TimeSpan.FromSeconds(5));
                Assert.IsFalse(Release.IsCompleted);
            }
            finally
            {
                await TheMasterAcceptsTheReclaim();
            }

            TheMasterShouldHoldNeitherTheAccountNorItsAddress();
        }

        private async Task TheSessionHasClaimedItsAccountFrom_(string address)
        {
            Assert.IsTrue(await Auth.ClaimAsync(1, Auth.Account));
            Auth.RegisterIp(address);
        }

        private void TheMasterTracksWhatItHolds()
        {
            MasterHoldsTheAccount = true;
            MasterHoldsTheAddress = true;
            PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>()))
                .Returns(() => MasterAnswer.Task.ContinueWith(answer => MasterHoldsTheAccount = answer.Result));
            PubSubHub.Setup(h => h.UnsubscribeAsync(It.IsAny<long>(), It.IsAny<string?>()))
                .Callback(() => MasterHoldsTheAccount = false).ReturnsAsync(true);
            AuthHub.Setup(h => h.RegisterSessionIpAsync("alpha", It.IsAny<Guid>(), It.IsAny<string>()))
                .Callback(() => MasterHoldsTheAddress = true).Returns(Task.CompletedTask);
            AuthHub.Setup(h => h.UnregisterSessionIpAsync("alpha", It.IsAny<Guid>()))
                .Callback(() => MasterHoldsTheAddress = false).Returns(Task.CompletedTask);
        }

        private void TheSessionStartsReclaimingItsAccount() =>
            Reclaim = Auth.ReclaimAsync(new Subscriber { Id = 1, Name = Auth.Account.Name });

        private Task Release = Task.CompletedTask;

        private void TheSessionLeaves_(bool handOver)
        {
            Release = Auth.ReleaseAsync(handOver);
            if (handOver)
            {
                Assert.IsFalse(Release.IsCompleted);
                PubSubHub.Verify(h => h.UnsubscribeAsync(1, "alpha"), Times.Never);
            }
        }

        private async Task TheDepartingSessionSkipsAnotherReclaim()
        {
            var skipped = Auth.ReclaimAsync(new Subscriber { Id = 1, Name = Auth.Account.Name });
            Assert.IsTrue(await skipped.WaitAsync(TimeSpan.FromSeconds(5)));
            PubSubHub.Verify(h => h.ReclaimAsync(It.IsAny<Subscriber>()), Times.Once);
        }

        private void TheClaimShouldBeReleasedForTheMove_(bool handOver) =>
            PubSubHub.Verify(h => h.UnsubscribeAsync(1, handOver ? "alpha" : null), Times.Exactly(handOver ? 1 : 2));

        private async Task TheMasterAcceptsTheReclaim()
        {
            MasterAnswer.SetResult(true);
            await Task.WhenAll(Reclaim, Release).WaitAsync(TimeSpan.FromSeconds(5));
        }

        private void TheMasterShouldHoldNeitherTheAccountNorItsAddress()
        {
            Assert.IsFalse(MasterHoldsTheAccount);
            Assert.IsFalse(MasterHoldsTheAddress);
        }

        private void TheMasterGaveTheAccountToAnotherSession() =>
            PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>())).ReturnsAsync(false);

        private async Task TheSessionReclaimsItsAccount() =>
            Answer = await Auth.ReclaimAsync(new Subscriber { Id = 1, Name = Auth.Account.Name });

        private void TheAnswerShouldBe_(bool expected) => Assert.AreEqual(expected, Answer);

        private void TheAddress_ShouldHaveBeenRegistered_Times(string address, int times) =>
            AuthHub.Verify(h => h.RegisterSessionIpAsync("alpha", It.IsAny<Guid>(), address), Times.Exactly(times));

        private void NothingShouldBeSubscribed() =>
            PubSubHub.Verify(h => h.ReclaimAsync(It.IsAny<Subscriber>()), Times.Never);
    }
}
