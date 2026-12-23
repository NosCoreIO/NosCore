//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.MapInstanceGenerationService;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Ecs.Extensions
{
    [TestClass]
    public class MapItemBundleExtensionsTests
    {
        private TestWorld World;
        private ClientSession _session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
        }

        private InPacket ListedItem() =>
            _session.Character.MapInstance.GetMapItems(RegionType.EN).OfType<InPacket>()
                .Single(p => p.VisualType == VisualType.Object);

        [TestMethod]
        public void AnItemOnTheGroundIsListedWithItsOwnerAndAmount()
        {
            var item = World.MapItemProvider.NotNull().Create(_session.Character.MapInstance,
                World.GenerateItemProvider().Create(1012, 7), 3, 4, _session.Character.CharacterId);

            PacketAssert.AreEqual(new InPacket
            {
                VisualType = VisualType.Object,
                VisualId = item.VisualId,
                VNum = "1012",
                PositionX = 3,
                PositionY = 4,
                InItemSubPacket = new InItemSubPacket { Amount = 7, IsQuestRelative = false, Owner = _session.Character.CharacterId }
            }, ListedItem());
        }

        [TestMethod]
        public void AnItemNobodyOwnsIsListedWithNoOwner()
        {
            World.MapItemProvider.NotNull().Create(_session.Character.MapInstance,
                World.GenerateItemProvider().Create(1012, 1), 3, 4);

            Assert.AreEqual(-1, ListedItem().InItemSubPacket.NotNull().Owner);
        }
    }
}
