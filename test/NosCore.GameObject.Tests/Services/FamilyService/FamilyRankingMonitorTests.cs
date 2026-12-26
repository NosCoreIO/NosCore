//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.FamilyService
{
    [TestClass]
    public class FamilyRankingMonitorTests
    {
        private TestWorld World;
        private Mock<ILogger<FamilyRankingMonitor>> Logger;
        private FamilyRankingMonitor Monitor;
        private readonly SemaphoreSlim Checked = new(0);
        private bool FirstCheckFails;
        private int Checks;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Logger = World.Freeze<Mock<ILogger<FamilyRankingMonitor>>>();
            World.Freeze<Mock<IFamilyProgressionService>>().Setup(s => s.CloseRankingMonthIfDueAsync(It.IsAny<Instant>())).Returns(() =>
            {
                var failed = Interlocked.Increment(ref Checks) == 1 && FirstCheckFails;
                Checked.Release();
                return failed ? Task.FromException(new InvalidOperationException()) : Task.CompletedTask;
            });
            Monitor = World.Create<FamilyRankingMonitor>();
        }

        [TestCleanup]
        public async Task CleanupAsync()
        {
            await Monitor.StopAsync(CancellationToken.None);
            Monitor.Dispose();
            Checked.Dispose();
        }

        [TestMethod]
        public async Task TheMonthIsCheckedAtTheStartAndEveryMinute()
        {
            await new Spec("The month is checked at the start and every minute")
                .GivenAsync(TheMonitorIsRunning)
                .WhenAsync(AMinutePasses)
                .AndAsync(AMinutePasses)
                .Then(ChecksShouldBe, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedCheckIsLoggedAndTriedAgain()
        {
            FirstCheckFails = true;
            await new Spec("A failed check is logged and tried again a minute later")
                .GivenAsync(TheMonitorIsRunning)
                .WhenAsync(AMinutePasses)
                .Then(AnErrorShouldBeLogged)
                .And(ChecksShouldBe, 2)
                .ExecuteAsync();
        }

        private async Task TheMonitorIsRunning()
        {
            await Monitor.StartAsync(CancellationToken.None);
            await ACheckEnds();
        }

        private async Task AMinutePasses()
        {
            World.Clock.AdvanceMinutes(1);
            await ACheckEnds();
        }

        private async Task ACheckEnds() => Assert.IsTrue(await Checked.WaitAsync(TimeSpan.FromSeconds(10)));

        private void ChecksShouldBe(int checks) => Assert.AreEqual(checks, Volatile.Read(ref Checks));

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
