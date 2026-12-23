//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.PacketHandlers.Upgrades;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Tests.Shared;

namespace NosCore.PacketHandlers.Tests.Upgrades
{
    [TestClass]
    public class FairyChoicePacketHandlerTests
    {
        private FairyBench _bench;

        [TestInitialize]
        public async Task SetupAsync() => _bench = await FairyBench.CreateAsync();

        [TestMethod]
        [DataRow(EnchantmentChoice.After, 77, 1)]
        [DataRow(EnchantmentChoice.Before, 10, 0)]
        public async Task TheChosenSetStays(EnchantmentChoice choice, int value, int refreshes)
        {
            _bench.WithFairy(1);
            var rolled = _bench.Fairy.EquipmentOptions.NotNull()[0].CopyFor(_bench.Fairy.Id);
            rolled.Value = 77;
            _bench.Fairy.RolledOptions = [rolled];

            await ChooseAsync(choice);
            await ChooseAsync(EnchantmentChoice.After);

            Assert.AreEqual(value, _bench.Fairy.EquipmentOptions.NotNull().Single().Value);
            Assert.AreEqual(refreshes, _bench.Session.LastPackets.OfType<PaSucPacket>().Count(p => p.State == OptionWindowState.Current));
        }

        [TestMethod]
        public async Task ThePickedOptionIsLockedForOneEffectLock()
        {
            _bench.WithFairy(3);
            var effectLock = _bench.HoldTool(ItemEffectType.FairyEffectLock);
            var handler = _bench.World.Create<PrfixPacketHandler>();

            await handler.ExecuteAsync(new PrfixPacket { Slot = FairyBench.FairySlot, OptionIndex = 1 }, _bench.Session);
            await handler.ExecuteAsync(new PrfixPacket { Slot = FairyBench.FairySlot, OptionIndex = 0 }, _bench.Session);

            CollectionAssert.AreEqual(new[] { false, true, false }, _bench.Fairy.OptionsNewestFirst().Select(o => o.IsLocked).ToArray());
            Assert.AreEqual(0, _bench.Count(effectLock.ItemInstance.ItemVNum));
        }

        [TestMethod]
        public async Task NothingIsLockedWithoutAnEffectLock()
        {
            _bench.WithFairy(3);

            await _bench.World.Create<PrfixPacketHandler>()
                .ExecuteAsync(new PrfixPacket { Slot = FairyBench.FairySlot, OptionIndex = 1 }, _bench.Session);

            Assert.IsFalse(_bench.Fairy.EquipmentOptions.NotNull().Any(o => o.IsLocked));
        }

        private Task ChooseAsync(EnchantmentChoice choice) => _bench.World.Create<PrgbPacketHandler>()
            .ExecuteAsync(new PrgbPacket { Pocket = PocketType.Equipment, Slot = FairyBench.FairySlot, Choice = choice }, _bench.Session);
    }
}
