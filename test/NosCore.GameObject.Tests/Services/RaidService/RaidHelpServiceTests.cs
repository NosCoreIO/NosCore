//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.RaidService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.RaidService
{
    [TestClass]
    public class RaidHelpServiceTests
    {
        private TestWorld World;
        private PlayerComponentBundle _player;
        private readonly bool[] _recorded = new bool[2];

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _player = (await World.CreateSessionAsync()).Character;
        }

        [TestMethod]
        public async Task AHelpCountsOnceADayPerRaid()
        {
            await new Spec("Helping in the same raid twice on one day counts the first time only")
                .When(TheCharacterHelpsInRaid_ThenRaid_, 0, 0)
                .Then(TheHelpsCounted_And_, true, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task HelpsInTwoRaidsBothCount()
        {
            await new Spec("Helping in two different raids on one day counts both")
                .When(TheCharacterHelpsInRaid_ThenRaid_, 0, 1)
                .Then(TheHelpsCounted_And_, true, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHelpCountsAgainTheNextDay()
        {
            await new Spec("Helping in the same raid the next day counts again")
                .When(TheCharacterHelpsInRaid_ADayApart, 0)
                .Then(TheHelpsCounted_And_, true, true)
                .ExecuteAsync();
        }

        private void TheCharacterHelpsInRaid_ThenRaid_(int first, int second)
        {
            var service = World.Create<RaidHelpService>();
            _recorded[0] = service.TryRecord(_player, (short)first);
            _recorded[1] = service.TryRecord(_player, (short)second);
        }

        private void TheCharacterHelpsInRaid_ADayApart(int raid)
        {
            var service = World.Create<RaidHelpService>();
            _recorded[0] = service.TryRecord(_player, (short)raid);
            World.Clock.AdvanceDays(1);
            _recorded[1] = service.TryRecord(_player, (short)raid);
        }

        private void TheHelpsCounted_And_(bool first, bool second)
        {
            Assert.AreEqual(first, _recorded[0]);
            Assert.AreEqual(second, _recorded[1]);
        }
    }
}
