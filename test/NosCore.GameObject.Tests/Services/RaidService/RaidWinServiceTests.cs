//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.GameObject.Services.RaidService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.RaidService
{
    [TestClass]
    public class RaidWinServiceTests
    {
        private const long CharacterId = 7;
        private const short Draco = 16;
        private const byte PerDay = 5;
        private TestWorld World;
        private RaidWinService _wins;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _wins = World.Create<RaidWinService>();
        }

        [TestMethod]
        public async Task ACharacterWhoNeverWonHasEveryWinLeft()
        {
            Assert.AreEqual(PerDay, await _wins.WinsLeftAsync(CharacterId, Draco, PerDay));
        }

        [TestMethod]
        public async Task EachWinUsesOneOfTheDay()
        {
            Assert.AreEqual(4, await _wins.CountWinAsync(CharacterId, Draco, PerDay));
            Assert.AreEqual(3, await _wins.CountWinAsync(CharacterId, Draco, PerDay));
            Assert.AreEqual(3, await _wins.WinsLeftAsync(CharacterId, Draco, PerDay));
        }

        [TestMethod]
        public async Task TheLastWinLeavesNone()
        {
            for (var i = 0; i < PerDay; i++)
            {
                await _wins.CountWinAsync(CharacterId, Draco, PerDay);
            }

            Assert.AreEqual(0, await _wins.WinsLeftAsync(CharacterId, Draco, PerDay));
        }

        [TestMethod]
        public async Task AnotherRaidKeepsItsOwnCount()
        {
            await _wins.CountWinAsync(CharacterId, Draco, PerDay);

            Assert.AreEqual(PerDay, await _wins.WinsLeftAsync(CharacterId, 17, PerDay));
        }

        [TestMethod]
        public async Task TheCountStartsAgainTheNextDay()
        {
            await _wins.CountWinAsync(CharacterId, Draco, PerDay);
            await _wins.CountWinAsync(CharacterId, Draco, PerDay);

            World.Clock.Advance(Duration.FromDays(1));

            Assert.AreEqual(PerDay, await _wins.WinsLeftAsync(CharacterId, Draco, PerDay));
            Assert.AreEqual(4, await _wins.CountWinAsync(CharacterId, Draco, PerDay));
        }
    }
}
