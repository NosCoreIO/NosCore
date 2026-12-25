//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Services.CharacterRankingService;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.CharacterRankingService
{
    [TestClass]
    public class CharacterRankingMonitorTests
    {
        private TestWorld World;
        private Mock<ILogger<CharacterRankingMonitor>> Logger;
        private CharacterRankingMonitor Monitor;
        private readonly SemaphoreSlim Checked = new(0);
        private bool FirstCheckFails;
        private int Checks;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Logger = World.Freeze<Mock<ILogger<CharacterRankingMonitor>>>();
            World.Freeze<Mock<ICharacterRankingBuildService>>().Setup(s => s.BuildIfDueAsync()).Returns(() =>
            {
                var failed = Interlocked.Increment(ref Checks) == 1 && FirstCheckFails;
                Checked.Release();
                return failed ? Task.FromException(new InvalidOperationException()) : Task.CompletedTask;
            });
            Monitor = World.Create<CharacterRankingMonitor>();
        }

        [TestCleanup]
        public async Task CleanupAsync()
        {
            await Monitor.StopAsync(CancellationToken.None);
            Monitor.Dispose();
            Checked.Dispose();
        }

        [TestMethod]
        public async Task TheRankingsAreCheckedAtTheStartAndEveryMinute()
        {
            await new Spec("The rankings are checked at the start and every minute")
                .GivenAsync(TheMonitorIsRunning)
                .WhenAsync(AMinutePasses)
                .AndAsync(AMinutePasses)
                .Then(ChecksShouldBe, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedBuildIsLoggedAndTriedAgain()
        {
            FirstCheckFails = true;
            await new Spec("A failed build is logged and tried again a minute later")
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
