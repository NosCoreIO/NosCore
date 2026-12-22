//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class ShellToolHandlerTests
    {
        private const WeaponShellOptionType C = WeaponShellOptionType.EnhancedDamage;
        private const WeaponShellOptionType B = WeaponShellOptionType.Freeze;

        private ShellBench _bench;

        [TestInitialize]
        public async Task SetupAsync() => _bench = await ShellBench.CreateAsync();

        [TestMethod]
        public async Task TheSolventTakesTheLastUpgradeBackOnce()
        {
            _bench.WithGear([C, B], options: [Option(1, C), Option(2, B)]);

            await UseAsync<ShellSolventHandler>(ItemEffectType.ShellSolvent);

            CollectionAssert.AreEqual(new[] { (short)C }, _bench.Gear.ShellUpgrades);
            var shown = _bench.Session.LastPackets.OfType<ScComplPacket>().Single();
            Assert.AreEqual((Game18NConstString.TheShellUpgradeLevelOnHas, (byte)B, (byte)1), (shown.Message, shown.OptionType, shown.Level));
            Assert.IsNull(_bench.Session.Character.Inventory.LoadBySlotAndType(ShellBench.ToolSlot, NoscorePocketType.Main));

            await UseAsync<ShellSolventHandler>(ItemEffectType.ShellSolvent);

            ToolIsSpent(false, Game18NConstString.CannotBeUsedAsAShell);
        }

        [TestMethod]
        [DataRow(2, true, Game18NConstString.TheShellUpgradeLevelHasBeen)]
        [DataRow(0, false, Game18NConstString.TheShellUpgradePurifierCannotBe)]
        public async Task ThePurifierTakesEveryUpgradeBack(int level, bool spent, Game18NConstString message)
        {
            _bench.WithGear(Enumerable.Repeat(C, level).ToArray(), options: Option(1, C));

            await UseAsync<ShellPurifierHandler>(ItemEffectType.ShellPurifier);

            Assert.AreEqual(0, _bench.Gear.ShellLevel());
            Assert.AreEqual(1, _bench.Gear.EquipmentOptions.NotNull().Count);
            ToolIsSpent(spent, message);
        }

        private static EquipmentOptionDto Option(byte level, WeaponShellOptionType type) => new() { Level = level, Type = (byte)type, Value = 100 };

        private async Task UseAsync<T>(ItemEffectType effect) where T : class
        {
            var tool = _bench.HoldTool(effect);
            var evt = new ItemUsedEvent(_bench.Session, tool, new UseItemPacket
            {
                VisualType = VisualType.Player, VisualId = _bench.CharacterId, Type = PocketType.Main, Slot = tool.Slot,
                Mode = 1, TargetType = PocketType.Equipment, TargetSlot = ShellBench.GearSlot
            });
            await _bench.World.Create<T>().HandleRoutedAsync(evt);
        }

        private void ToolIsSpent(bool spent, Game18NConstString message)
        {
            Assert.AreEqual(message, _bench.Session.LastPackets.OfType<MsgiPacket>().Single().Message);
            Assert.AreEqual(spent, _bench.Session.Character.Inventory.LoadBySlotAndType(ShellBench.ToolSlot, NoscorePocketType.Main) == null);
        }
    }
}
