//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Database;
using NosCore.Database.Entities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.Persistence.Tests
{
    [TestClass]
    public class HeldMapGuardTests
    {
        private readonly Mock<ILogger<HeldMapGuard>> Logger = new();
        private PostgresDatabase _database;
        private DbContextOptions<NosCoreContext> Guarded;
        private ClientSession Player;

        [TestInitialize]
        public async Task SetupAsync()
        {
            _database = await PostgresDatabase.CreateAsync();
            var world = await TestWorld.CreateAsync(_database);
            Player = await world.CreateSessionAsync();
            Logger.Setup(l => l.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
            Guarded = new DbContextOptionsBuilder<NosCoreContext>(_database.Options)
                .AddInterceptors(new HeldMapGuard(Logger.Object, world.LogLanguageLocalizer)).Options;
        }

        [TestCleanup]
        public async Task CleanupAsync()
        {
            if (_database is { } database)
            {
                await database.DisposeAsync();
            }
        }

        [TestMethod]
        public async Task AReadThatHoldsTheMapIsReported()
        {
            await new Spec("A read that holds the map is reported")
                .WhenAsync(AHandlerReadsTheDatabaseOnItsMap)
                .Then(ReportsShouldBe, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AReadOffTheMapIsNotReported()
        {
            await new Spec("A read off the map is not reported")
                .WhenAsync(AHandlerStepsAwayToReadTheDatabase)
                .Then(ReportsShouldBe, 0)
                .ExecuteAsync();
        }

        private Task AHandlerReadsTheDatabaseOnItsMap() =>
            Player.Character.MapInstance.Executor.RunHandlerAsync(ReadAsync);

        private Task AHandlerStepsAwayToReadTheDatabase() =>
            Player.Character.MapInstance.Executor.RunHandlerAsync(() => MapExecutor.StepAwayAsync(ReadAsync));

        private async Task ReadAsync()
        {
            await using var context = new NosCoreContext(Guarded);
            await context.Set<Character>().AnyAsync();
        }

        private void ReportsShouldBe(int count) =>
            Assert.AreEqual(count, Logger.Invocations.Count(i => i.Method.Name == nameof(ILogger.Log)));
    }
}
