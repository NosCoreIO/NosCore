//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Services.MailService;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.MailService
{
    [TestClass]
    public class MissedMailMonitorTests
    {
        private TestWorld World;
        private Mock<IMailService> Mails;
        private Mock<ILogger<MissedMailMonitor>> Logger;
        private MissedMailMonitor Monitor;
        private int Baseline;
        private int Sweeps;
        private TaskCompletionSource SweepDone = NewSweep();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Mails = World.Freeze<Mock<IMailService>>();
            Logger = World.Freeze<Mock<ILogger<MissedMailMonitor>>>();
            Mails.Setup(s => s.ShowMissedAsync()).Returns(() =>
            {
                Interlocked.Increment(ref Sweeps);
                SweepDone.TrySetResult();
                return Task.CompletedTask;
            });
            Monitor = World.Create<MissedMailMonitor>();
        }

        [TestCleanup]
        public async Task CleanupAsync()
        {
            await Monitor.StopAsync(CancellationToken.None);
            Monitor.Dispose();
        }

        [TestMethod]
        public async Task NothingIsSweptBeforeAMinutePasses()
        {
            await new Spec("Nothing is swept before a minute passes")
                .GivenAsync(TheMonitorIsRunning)
                .When(FiftyNineSecondsPass)
                .Then(SweepsShouldBe, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MissedMailsAreShownEveryMinute()
        {
            await new Spec("Missed mails are shown every minute")
                .GivenAsync(TheMonitorIsRunning)
                .WhenAsync(AMinutePasses)
                .AndAsync(AMinutePasses)
                .Then(SweepsShouldBe, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedSweepIsLoggedAndTheNextOneStillRuns()
        {
            await new Spec("A failed sweep is logged and the next one still runs")
                .Given(TheFirstSweepFails)
                .AndAsync(TheMonitorIsRunning)
                .WhenAsync(AMinutePasses)
                .AndAsync(AMinutePasses)
                .Then(AnErrorShouldBeLogged)
                .And(SweepsShouldBe, 2)
                .ExecuteAsync();
        }

        private static TaskCompletionSource NewSweep() => new(TaskCreationOptions.RunContinuationsAsynchronously);

        private void TheFirstSweepFails()
        {
            var calls = 0;
            Mails.Setup(s => s.ShowMissedAsync()).Returns(() =>
            {
                Interlocked.Increment(ref Sweeps);
                SweepDone.TrySetResult();
                return Interlocked.Increment(ref calls) == 1
                    ? Task.FromException(new InvalidOperationException())
                    : Task.CompletedTask;
            });
        }

        private async Task TheMonitorIsRunning()
        {
            Baseline = World.Clock.ArmedTimers;
            await Monitor.StartAsync(CancellationToken.None);
            await World.Clock.WhenArmedAsync(Baseline);
        }

        private void FiftyNineSecondsPass() => World.Clock.AdvanceSeconds(59);

        private async Task AMinutePasses()
        {
            SweepDone = NewSweep();
            World.Clock.AdvanceMinutes(1);
            await SweepDone.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await World.Clock.WhenArmedAsync(Baseline);
        }

        private void SweepsShouldBe(int sweeps) => Assert.AreEqual(sweeps, Volatile.Read(ref Sweeps));

        private void AnErrorShouldBeLogged() =>
            Logger.Verify(x => x.Log(
                    LogLevel.Error,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, _) => true),
                    It.IsAny<InvalidOperationException>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
                Times.Once);
    }
}
