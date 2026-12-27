//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.QuestService.Rewards;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.QuestService
{
    [TestClass]
    public class QuestGoldServiceTests
    {
        private TestWorld _world;
        private ClientSession _session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            _world = await TestWorld.CreateAsync();
            _session = await _world.CreateSessionAsync();
            _session.Character.Gold = 0;
        }

        [TestMethod]
        public async Task GoldThatArrivesDuringASaveAndARewardAreBothKept()
        {
            const int times = 20_000;
            var rewards = _world.Create<IQuestGoldService>();
            var arrivals = Task.Run(() =>
            {
                for (var i = 0; i < times; i++)
                {
                    _session.Character.TryAddGold(1);
                }
            });

            for (var i = 0; i < times; i++)
            {
                await rewards.PayAsync(_session.Character, 1);
            }

            await arrivals;

            Assert.AreEqual(2L * times, _session.Character.Gold);
        }

        [TestMethod]
        public async Task ARewardStopsAtTheMostGoldAPlayerMayCarry()
        {
            var most = _world.WorldConfiguration.Value.MaxGoldAmount;
            _session.Character.Gold = most - 10;

            Assert.AreEqual(10, await _world.Create<IQuestGoldService>().PayAsync(_session.Character, 25));

            Assert.AreEqual(most, _session.Character.Gold);
            Assert.AreEqual(Game18NConstString.MaxGoldReached, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
        }
    }
}
