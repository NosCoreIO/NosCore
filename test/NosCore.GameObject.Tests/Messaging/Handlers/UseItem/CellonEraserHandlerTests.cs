//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Tests.Services.ShellOptionService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class CellonEraserHandlerTests
    {
        private const short EraserVNum = 9581;
        private TestWorld World;
        private ClientSession _session;
        private InventoryItemInstance _eraser;
        private InventoryItemInstance _target;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _eraser = ShellTestBench.Consumable(_session, 0, EraserVNum, ItemEffectType.CellonEraser, 1);
        }

        [TestMethod]
        public async Task EveryCellonOptionLeavesTheWornRing()
        {
            await new Spec("Dropped on a worn ring, the eraser takes every option off and is used up")
                .Given(TheTargetIsA_With_Options, ItemType.Jewelery, 2)
                .WhenAsync(DroppingTheEraser)
                .Then(OptionsLeftShouldBe_, 0)
                .And(ErasersLeftShouldBe_, 0)
                .And(TheyAreTold_, Game18NConstString.AllOptionsRemoved)
                .And(TheirStatsAreSentAgain)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARingWithoutOptionsKeepsTheEraser()
        {
            await new Spec("A ring without options leaves the eraser in the bag")
                .Given(TheTargetIsA_With_Options, ItemType.Jewelery, 0)
                .WhenAsync(DroppingTheEraser)
                .Then(ErasersLeftShouldBe_, 1)
                .And(TheyAreTold_, Game18NConstString.NoOptionsOnItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWeaponKeepsItsShellOptions()
        {
            await new Spec("The eraser does nothing to a weapon's shell options")
                .Given(TheTargetIsA_With_Options, ItemType.Weapon, 2)
                .WhenAsync(DroppingTheEraser)
                .Then(OptionsLeftShouldBe_, 2)
                .And(ErasersLeftShouldBe_, 1)
                .ExecuteAsync();
        }

        private void TheTargetIsA_With_Options(ItemType type, int options)
        {
            _target = _session.Character.Hold(new WearableInstance(new Item
            {
                VNum = 300, Type = NoscorePocketType.Equipment, ItemType = type, EquipmentSlot = EquipmentType.Ring,
            }, new Mock<ILogger<WearableInstance>>().Object, TestLocalizers.Log) { Amount = 1 }, NoscorePocketType.Wear, (short)EquipmentType.Ring);
            if (options > 0)
            {
                ShellTestBench.GiveOptions(_target, (1, 3, 2), (2, 9, 5));
            }
        }

        private Task DroppingTheEraser()
        {
            var use = ItemUse.By(_session, _eraser);
            use.Packet.TargetType = PocketType.Wear;
            use.Packet.TargetSlot = _target.Slot;
            return World.Create<CellonEraserHandler>().HandleRoutedAsync(use);
        }

        private void OptionsLeftShouldBe_(int left) =>
            Assert.AreEqual(left, ((WearableInstance)_target.ItemInstance).EquipmentOptions?.Count ?? 0);

        private void ErasersLeftShouldBe_(int left) => Assert.AreEqual(left, _session.Character.Inventory.CountItem(EraserVNum));

        private void TheyAreTold_(Game18NConstString line) =>
            Assert.AreEqual(line, _session.LastPackets.OfType<MsgiPacket>().Single().Message);

        private void TheirStatsAreSentAgain() => Assert.IsTrue(_session.LastPackets.OfType<ScPacket>().Any());
    }
}
