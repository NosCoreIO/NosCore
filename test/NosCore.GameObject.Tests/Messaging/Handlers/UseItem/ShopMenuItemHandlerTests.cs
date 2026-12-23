//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class ShopMenuItemHandlerTests
    {
        private const short ScrollVNum = 1218;
        private TestWorld World;
        private ClientSession _session;
        private ShopMenuItemHandler _handler;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _handler = new ShopMenuItemHandler(World.NpcDialogService, World.NpcServiceCatalog);
        }

        [TestMethod]
        public async Task TheScrollOpensItsMenuAndIsKept()
        {
            var scroll = Scroll(TestWorld.ProtectionScrollShopType);

            await _handler.HandleRoutedAsync(ItemUse.By(_session, scroll));

            PacketAssert.AreEqual(new GuriPacket
            {
                Type = GuriPacketType.ShopTypeMenu,
                Argument = (uint)VisualType.Player,
                EntityId = _session.Character.VisualId,
                Value = TestWorld.ProtectionScrollShopType,
                SecondValue = 0,
            }, _session.LastPackets.OfType<GuriPacket>().Single());
            Assert.AreEqual(TestWorld.ProtectionScrollShopType,
                World.NpcDialogService.FindOpenShopType(_session.Character, NpcDialogWindow.ShopMenu));
            Assert.AreEqual(1, _session.Character.Inventory.CountItem(ScrollVNum));
        }

        [TestMethod]
        public async Task AListWithoutServicesOpensNothing()
        {
            await _handler.HandleRoutedAsync(ItemUse.By(_session, Scroll(99)));

            Assert.IsFalse(_session.LastPackets.OfType<GuriPacket>().Any());
            Assert.IsFalse(World.NpcDialogService.IsOpen(_session.Character, NpcDialogWindow.ShopMenu));
        }

        [TestMethod]
        public async Task AnUpgradeItemWithAnEffectIsNotAMenu()
        {
            var other = Scroll(TestWorld.ProtectionScrollShopType, ItemEffectType.Teleport);

            await _handler.HandleRoutedAsync(ItemUse.By(_session, other));

            Assert.IsFalse(_session.LastPackets.OfType<GuriPacket>().Any());
        }

        [TestMethod]
        public async Task NoMenuOpensDuringATrade()
        {
            _session.Character.Occupation = OccupationState.Trading;

            await _handler.HandleRoutedAsync(ItemUse.By(_session, Scroll(TestWorld.ProtectionScrollShopType)));

            Assert.IsFalse(_session.LastPackets.OfType<GuriPacket>().Any());
        }

        private InventoryItemInstance Scroll(int menu, ItemEffectType effect = ItemEffectType.NoEffect)
        {
            var item = new Item
            {
                VNum = ScrollVNum, Type = NoscorePocketType.Etc, ItemType = ItemType.Upgrade, Effect = effect, EffectValue = menu
            };
            return _session.Character.Hold(new ItemInstance(item) { Amount = 1 }, NoscorePocketType.Etc, 0);
        }
    }
}
