//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Services.WorldEntryService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.WorldEntryService
{
    [TestClass]
    public class WorldEntryStepTests
    {
        // Two steps on one order would run in whatever order the container lists them.
        [TestMethod]
        public async Task NoTwoWorldEntryStepsShareAnOrder()
        {
            var world = await TestWorld.CreateAsync();
            var create = typeof(TestWorld).GetMethod(nameof(TestWorld.Create)).NotNull();

            var shared = typeof(IWorldEntryStep).Assembly.GetTypes()
                .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IWorldEntryStep).IsAssignableFrom(t))
                .Select(t => (IWorldEntryStep)create.MakeGenericMethod(t).Invoke(world, null).NotNull())
                .GroupBy(s => s.Order)
                .Where(g => g.Count() > 1)
                .Select(g => $"{g.Key}: {string.Join(", ", g.Select(s => s.GetType().Name))}")
                .ToList();

            Assert.AreEqual(0, shared.Count, string.Join("; ", shared));
        }
    }
}
