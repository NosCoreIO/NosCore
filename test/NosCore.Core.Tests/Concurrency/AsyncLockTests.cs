//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Core.Concurrency;
using SpecLight;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.Core.Tests.Concurrency
{
    [TestClass]
    public class AsyncLockTests
    {
        private readonly AsyncLock Lock = new();
        private AsyncLock.Releaser Held;
        private Task<AsyncLock.Releaser> Waiting = Task.FromResult(default(AsyncLock.Releaser));
        private bool Cancelled;

        [TestCleanup]
        public void Cleanup() => Lock.Dispose();

        [TestMethod]
        public async Task ASecondCallerWaitsForTheFirst()
        {
            await new Spec("A second caller waits for the first")
                .GivenAsync(TheLockIsHeld)
                .When(ASecondCallerAsksForIt)
                .Then(TheSecondCallerShouldStillWait)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReleasingLetsTheNextCallerIn()
        {
            await new Spec("Releasing lets the next caller in")
                .GivenAsync(TheLockIsHeld)
                .And(ASecondCallerAsksForIt)
                .When(TheHolderReleasesIt)
                .ThenAsync(TheSecondCallerShouldGetIt)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWaitingCallerCanGiveUp()
        {
            await new Spec("A waiting caller can give up")
                .GivenAsync(TheLockIsHeld)
                .WhenAsync(ASecondCallerGivesUpWaiting)
                .Then(TheWaitShouldBeCancelled)
                .ExecuteAsync();
        }

        private async Task TheLockIsHeld() => Held = await Lock.AcquireAsync();

        private void ASecondCallerAsksForIt() => Waiting = Lock.AcquireAsync().AsTask();

        private void TheHolderReleasesIt() => Held.Dispose();

        private void TheSecondCallerShouldStillWait() => Assert.IsFalse(Waiting.IsCompleted);

        private async Task TheSecondCallerShouldGetIt()
        {
            var released = await Waiting.WaitAsync(TimeSpan.FromSeconds(5));
            released.Dispose();
        }

        private async Task ASecondCallerGivesUpWaiting()
        {
            using var cancellation = new CancellationTokenSource();
            var waiting = Lock.AcquireAsync(cancellation.Token).AsTask();
            await cancellation.CancelAsync();
            try
            {
                await waiting;
            }
            catch (OperationCanceledException)
            {
                Cancelled = true;
            }
        }

        private void TheWaitShouldBeCancelled() => Assert.IsTrue(Cancelled);
    }
}
