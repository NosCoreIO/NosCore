//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.RaidService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.RaidService
{
    [TestClass]
    public class RaidWinServiceTests
    {
        private const short Draco = 16;
        private const byte PerDay = 5;
        private TestWorld World;
        private PlayerComponentBundle _player;
        private RaidWinService _wins;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _player = (await World.CreateSessionAsync()).Character;
            _wins = World.Create<RaidWinService>();
        }

        [TestMethod]
        public void ACharacterWhoNeverWonHasEveryWinLeft()
        {
            Assert.AreEqual(PerDay, _wins.WinsLeft(_player, Draco, PerDay));
        }

        [TestMethod]
        public void EachWinUsesOneOfTheDay()
        {
            Assert.AreEqual(4, _wins.CountWin(_player, Draco, PerDay));
            Assert.AreEqual(3, _wins.CountWin(_player, Draco, PerDay));
            Assert.AreEqual(3, _wins.WinsLeft(_player, Draco, PerDay));
        }

        [TestMethod]
        public void TheLastWinLeavesNone()
        {
            for (var i = 0; i < PerDay; i++)
            {
                _wins.CountWin(_player, Draco, PerDay);
            }

            Assert.AreEqual(0, _wins.WinsLeft(_player, Draco, PerDay));
        }

        [TestMethod]
        public void AnotherRaidKeepsItsOwnCount()
        {
            _wins.CountWin(_player, Draco, PerDay);

            Assert.AreEqual(PerDay, _wins.WinsLeft(_player, 17, PerDay));
        }

        [TestMethod]
        public void TheCountStartsAgainTheNextDay()
        {
            _wins.CountWin(_player, Draco, PerDay);
            _wins.CountWin(_player, Draco, PerDay);

            World.Clock.Advance(Duration.FromDays(1));

            Assert.AreEqual(PerDay, _wins.WinsLeft(_player, Draco, PerDay));
            Assert.AreEqual(4, _wins.CountWin(_player, Draco, PerDay));
        }
    }
}
