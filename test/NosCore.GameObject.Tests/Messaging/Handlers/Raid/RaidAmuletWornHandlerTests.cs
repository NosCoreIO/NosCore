//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Raid;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.RaidService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Raid
{
    [TestClass]
    public class RaidAmuletWornHandlerTests
    {
        private const short Amulet = 4504;
        private const short Boss = 2049;
        private const short RaidId = 17;

        private TestWorld World;
        private ClientSession _session;
        private Mock<IScriptedInstanceService> _instances;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _instances = World.Freeze<Mock<IScriptedInstanceService>>();
            World.Freeze<Mock<IItemCatalog>>().Setup(c => c.GetItem(It.IsAny<short>()))
                .Returns((short vNum) => new Item
                {
                    VNum = vNum,
                    EquipmentSlot = vNum == Amulet ? EquipmentType.Amulet : EquipmentType.Hat
                });
            World.Inject<IRaidWinService>(World.Create<RaidWinService>());
        }

        [TestMethod]
        public async Task PuttingOnARaidsAmuletTellsTheWinsLeftToday()
        {
            TheAmuletOpens(InstanceDefinitionBuilder.Named(RaidId, "raid", "raid").LimitedToWinsPerDay(5, Game18NConstString.GlacerusIceCold));
            await World.Create<RaidWinService>().CountWinAsync(_session.Character.CharacterId, RaidId, 5);

            await WearAsync(Amulet);

            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = _session.Character.CharacterId,
                Type = SayColorType.Yellow,
                Message = Game18NConstString.DailyEntriesLimitInfo,
                ArgumentType = 16,
                Game18NArguments = { (short)Game18NConstString.GlacerusIceCold, (byte)4 }
            }, _session.LastPackets.OfType<SayiPacket>().Single());
        }

        [TestMethod]
        public async Task TheAmuletOfARaidWithoutADailyLimitSaysNothing()
        {
            TheAmuletOpens(InstanceDefinitionBuilder.Named(RaidId, "raid", "raid"));

            await WearAsync(Amulet);

            Assert.IsFalse(_session.LastPackets.OfType<SayiPacket>().Any());
        }

        [TestMethod]
        public async Task OtherGearDoesNotLookForARaid()
        {
            await WearAsync(1);

            _instances.Verify(s => s.GetRaidByAmuletAsync(It.IsAny<short>()), Times.Never);
        }

        private void TheAmuletOpens(InstanceDefinitionBuilder raid)
        {
            var definition = raid.WithBoss(Boss).Build();
            _instances.Setup(s => s.GetRaidByAmuletAsync(Amulet)).ReturnsAsync(new ScriptedInstance
            {
                Logic = Mock.Of<IInstanceScript>(s => s.Definition == definition)
            });
        }

        private Task WearAsync(short vNum) => World.Create<RaidAmuletWornHandler>().Handle(new ItemWornEvent(_session.Character, vNum));
    }
}
