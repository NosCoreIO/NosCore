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
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Networking.ClientSession;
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
            PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>())).ReturnsAsync(true);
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
                .And(TheReclaimShouldCarryTheAddress_, Address)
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
                .And(TheReclaimShouldCarryTheAddress_, Address)
                .And(TheAddress_ShouldHaveBeenRegistered_Times, Address, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task AnExpiredReclaimCanOnlyBeRepeatedOnceAndWhileStillSignedIn(bool left)
        {
            await TheSessionHasClaimedItsAccountFrom_(Address);
            PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>(), Address)).Returns(async () =>
            {
                if (left)
                {
                    await Auth.ReleaseAsync();
                }

                return (bool?)null;
            });

            await TheSessionReclaimsItsAccount();

            Assert.AreEqual(left, Answer);
            PubSubHub.Verify(h => h.ReclaimAsync(It.IsAny<Subscriber>(), Address), Times.Exactly(left ? 1 : 2));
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
        public async Task LeavingReleasesAClaimThatArrivesWhileRemovingTheAddress()
        {
            var claim = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var cleanup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            PubSubHub.Setup(h => h.SubscribeAsync(It.IsAny<Subscriber>())).Returns(claim.Task);
            AuthHub.Setup(h => h.UnregisterSessionIpAsync("alpha", It.IsAny<Guid>())).Returns(cleanup.Task);

            var signingIn = Auth.ClaimAsync(1, Auth.Account);
            var leaving = Auth.ReleaseAsync();
            claim.SetResult(true);
            Assert.IsTrue(await signingIn);
            cleanup.SetResult();
            await leaving;

            PubSubHub.Verify(h => h.UnsubscribeAsync(1, It.IsAny<Guid>()), Times.Once);
        }

        [TestMethod]
        public async Task AFailedLateUnsubscribeMakesTheChannelRetryItsBinding()
        {
            await TheSessionHasClaimedItsAccountFrom_(Address);
            TheMasterTracksWhatItHolds();
            TheSessionStartsReclaimingItsAccount();
            await TheSessionLeaves();
            var timeout = new MasterUnavailableException("unsubscribe", new TimeoutException());
            PubSubHub.Setup(h => h.UnsubscribeAsync(1, It.IsAny<Guid>())).ThrowsAsync(timeout);

            var failure = await Assert.ThrowsExactlyAsync<MasterUnavailableException>(TheMasterAcceptsTheReclaim);

            Assert.AreSame(timeout, failure);
            Assert.IsTrue(MasterHoldsTheAccount);
        }

        [TestMethod]
        public async Task ASessionLeavingWhileItReclaimsLeavesNothingClaimed()
        {
            await new Spec("A session leaving while it reclaims leaves nothing claimed")
                .GivenAsync(TheSessionHasClaimedItsAccountFrom_, Address)
                .And(TheMasterTracksWhatItHolds)
                .And(TheSessionStartsReclaimingItsAccount)
                .AndAsync(TheSessionLeaves)
                .WhenAsync(TheMasterAcceptsTheReclaim)
                .Then(TheMasterShouldHoldNeitherTheAccountNorItsAddress)
                .ExecuteAsync();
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
            PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()))
                .Returns(async (Subscriber _, string? address) =>
                {
                    MasterHoldsTheAccount = await MasterAnswer.Task;
                    MasterHoldsTheAddress = MasterHoldsTheAccount && address == Address;
                    return MasterHoldsTheAccount;
                });
            PubSubHub.Setup(h => h.UnsubscribeAsync(It.IsAny<long>(), It.IsAny<Guid>()))
                .Callback(() => MasterHoldsTheAccount = false).ReturnsAsync(true);
            AuthHub.Setup(h => h.RegisterSessionIpAsync("alpha", It.IsAny<Guid>(), It.IsAny<string>()))
                .Callback(() => MasterHoldsTheAddress = true).Returns(Task.CompletedTask);
            AuthHub.Setup(h => h.UnregisterSessionIpAsync("alpha", It.IsAny<Guid>()))
                .Callback(() => MasterHoldsTheAddress = false).Returns(Task.CompletedTask);
        }

        private void TheSessionStartsReclaimingItsAccount() =>
            Reclaim = Auth.ReclaimAsync(new Subscriber { Id = 1, Name = Auth.Account.Name });

        private Task TheSessionLeaves() => Auth.ReleaseAsync();

        private async Task TheMasterAcceptsTheReclaim()
        {
            MasterAnswer.SetResult(true);
            await Reclaim;
        }

        private void TheMasterShouldHoldNeitherTheAccountNorItsAddress()
        {
            Assert.IsFalse(MasterHoldsTheAccount);
            Assert.IsFalse(MasterHoldsTheAddress);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task AFailedAddressCleanupDoesNotKeepALateClaim(bool afterRestart)
        {
            await TheSessionHasClaimedItsAccountFrom_(Address);
            var channel = new Mock<IChannelHub>();
            channel.Setup(h => h.IsRegisteredAsync()).ReturnsAsync(true);
            async Task<bool> AcceptAfterRelease()
            {
                await Auth.ReleaseAsync();
                AuthHub.Setup(h => h.UnregisterSessionIpAsync("alpha", It.IsAny<Guid>()))
                    .ThrowsAsync(new MasterUnavailableException("cleanup", new TimeoutException()));
                return true;
            }

            var request = new Subscriber { Id = 1, Name = Auth.Account.Name };
            if (afterRestart)
            {
                PubSubHub.Setup(h => h.SubscribeAsync(request, Address)).ReturnsAsync(false);
                PubSubHub.Setup(h => h.ReclaimAsync(request, Address)).Returns(async () => await AcceptAfterRelease());
            }
            else
            {
                PubSubHub.Setup(h => h.SubscribeAsync(request, Address)).Returns(AcceptAfterRelease);
            }

            Assert.IsTrue(await Auth.PublishCharacterAsync(request, channel.Object, TimeProvider.System));

            PubSubHub.Verify(h => h.UnsubscribeAsync(1, It.IsAny<Guid>()), Times.Exactly(2));
        }

        private void TheMasterGaveTheAccountToAnotherSession() =>
            PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>())).ReturnsAsync(false);

        private async Task TheSessionReclaimsItsAccount() =>
            Answer = await Auth.ReclaimAsync(new Subscriber { Id = 1, Name = Auth.Account.Name });

        private void TheAnswerShouldBe_(bool expected) => Assert.AreEqual(expected, Answer);

        private void TheAddress_ShouldHaveBeenRegistered_Times(string address, int times) =>
            AuthHub.Verify(h => h.RegisterSessionIpAsync("alpha", It.IsAny<Guid>(), address), Times.Exactly(times));

        private void TheReclaimShouldCarryTheAddress_(string address) =>
            PubSubHub.Verify(h => h.ReclaimAsync(It.IsAny<Subscriber>(), address), Times.Once);

        private void NothingShouldBeSubscribed() =>
            PubSubHub.Verify(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()), Times.Never);
    }
}
