//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Tests.Shared;

namespace NosCore.PacketHandlers.Tests
{
    [TestClass]
    public static class TestWorldLifetime
    {
        [GlobalTestInitialize]
        public static void Begin(TestContext _) => TestWorld.BeginTest();

        [GlobalTestCleanup]
        public static Task EndAsync(TestContext _) => TestWorld.EndTestAsync();
    }
}
