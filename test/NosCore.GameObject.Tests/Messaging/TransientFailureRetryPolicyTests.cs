//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.InterChannelCommunication.Hubs.FamilyHub;
using System;
using System.Data.Common;
using System.Linq;
using JasperFx;
using JasperFx.CodeGeneration;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.WarehouseHub;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Services.CatchUpService;
using SpecLight;
using System.Threading.Tasks;
using Wolverine.Runtime.Handlers;

namespace NosCore.GameObject.Tests.Messaging
{
    [TestClass]
    public class TransientFailureRetryPolicyTests
    {
        private Type Request = typeof(object);
        private HandlerChain? Chain;
        private Exception Failure = new InvalidOperationException();

        [TestMethod]
        public async Task AReadIsRunAgainWhenTheDatabaseDropsIt()
        {
            await new Spec("A request that only reads is run again when the database drops it")
                .Given(TheRequestIs_, typeof(GetFriendsRequest))
                .When(ThePolicyIsApplied)
                .Then(ItIsRetried_Times, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWriteIsNotRunAgain()
        {
            await new Spec("A request that changes something is never run twice")
                .Given(TheRequestIs_, typeof(DeleteWarehouseItemRequest))
                .When(ThePolicyIsApplied)
                .Then(ItIsRetried_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AReportIsTriedForLonger()
        {
            await new Spec("Nobody waits for a report, so one that could not be stored is tried again for over an hour")
                .Given(TheRequestIs_, typeof(FamilyAddExperienceReport))
                .When(ThePolicyIsApplied)
                .Then(ItIsRetried_Times, 6)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnInterruptedCatchUpIsTriedAgainButOtherNewsIsNot()
        {
            await new Spec("A catch-up that was interrupted is tried again, other news is not")
                .Given(TheRequestIs_, typeof(ChannelMessage))
                .When(ThePolicyIsApplied)
                .Then(AnInterruptedCatchUpIsRetried_Times, 3)
                .And(ItIsRetried_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AReadThatConsumesIsNotRunAgain()
        {
            await new Spec("Redeeming a sign-in code reads like a query but uses the code up, so it is never run twice")
                .Given(TheRequestIs_, typeof(AuthGetAwaitingConnectionRequest))
                .When(ThePolicyIsApplied)
                .Then(ItIsRetried_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATransientDatabaseFailureCountsWhereverItIsWrapped()
        {
            await new Spec("A transient database failure counts even when wrapped in another exception")
                .Given(TheFailureIs_, (Exception)new InvalidOperationException("save", new FakeDbException(true)))
                .Then(ItIsTransient_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APermanentDatabaseFailureIsNotRetried()
        {
            await new Spec("A database failure that would happen again is not retried")
                .Given(TheFailureIs_, (Exception)new FakeDbException(false))
                .Then(ItIsTransient_, false)
                .ExecuteAsync();
        }

        private void TheRequestIs_(Type request) => Request = request;

        private void TheFailureIs_(Exception failure) => Failure = failure;

        private void ThePolicyIsApplied()
        {
            Chain = new HandlerChain(Request, new HandlerGraph());
            new TransientFailureRetryPolicy().Apply([Chain], new GenerationRules(), new Mock<IServiceContainer>().Object);
        }

        private void ItIsRetried_Times(int times) =>
            IsRetried(new InvalidOperationException("query", new FakeDbException(true)), times);

        private void AnInterruptedCatchUpIsRetried_Times(int times) =>
            IsRetried(new CatchUpInterruptedException(new MasterUnavailableException("GetFriendsRequest")), times);

        private void IsRetried(Exception failure, int times)
        {
            var chain = Chain ?? throw new InvalidOperationException("The policy was not applied");
            var rule = chain.Failures.FirstOrDefault(f => f.Match.Matches(failure));
            Assert.AreEqual(times, rule?.Count() ?? 0);
        }

        private void ItIsTransient_(bool transient) => Assert.AreEqual(transient, TransientFailureRetryPolicy.IsTransient(Failure));

        private sealed class FakeDbException(bool transient) : DbException
        {
            public override bool IsTransient => transient;
        }
    }
}
