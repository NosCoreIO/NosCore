//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.FairyUpgradeService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.UpgradeService
{
    [TestClass]
    public class FairyEnchantmentOperationTests
    {
        private const double RollsAnS = 0.999;
        private const double RollsTheLowestC = 0;

        private FairyBench _bench;
        private IReadOnlyList<IPacket> _result;

        [TestInitialize]
        public async Task SetupAsync() => _bench = await FairyBench.CreateAsync();

        [TestMethod]
        public async Task TheNewSetIsShownAndTheFairyKeepsItsOwn()
        {
            _bench.WithFairy(3).WithMaterials().Rolling(RollsTheLowestC);

            await EnchantAsync<FairyEnchantmentOperation>();

            CollectionAssert.AreEqual(new[] { 30, 20, 10 }, Values(_bench.Fairy.OptionsNewestFirst()));
            var shown = _result.OfType<PaSucPacket>().Single();
            Assert.AreEqual((OptionWindowState.Result, (byte?)3), (shown.State, shown.OptionCount));
            CollectionAssert.AreEqual(new[] { (3, 1, OptionTrend.Lower), (2, 210, OptionTrend.Higher), (1, 200, OptionTrend.Higher) },
                shown.Options.NotNull().Select(o => ((int)o.Type, o.Value, o.Trend.NotNull())).ToArray());
            Assert.IsFalse(_result.OfType<ShopEndPacket>().Any());
            Assert.AreEqual((98, 99, 990_000L), (_bench.Count(2689), _bench.Count(13201), _bench.Session.Character.Gold));
        }

        [TestMethod]
        public async Task AFairyRollsAtMostTwoOptionsOfARank()
        {
            _bench.WithFairy(9).WithMaterials().Rolling(RollsAnS);

            await EnchantAsync<FairyEnchantmentOperation>();

            var ranks = _bench.Fairy.RolledOptions.NotNull().GroupBy(o => (FairyOptionRank)o.Level).ToDictionary(g => g.Key, g => g.Count());
            Assert.AreEqual((2, 2, 2, 3),
                (ranks[FairyOptionRank.S], ranks[FairyOptionRank.A], ranks[FairyOptionRank.B], ranks[FairyOptionRank.C]));
        }

        [TestMethod]
        public async Task ALockedOptionAndTheChosenOneStay()
        {
            _bench.WithFairy(3).WithMaterials().Rolling(RollsTheLowestC);
            _bench.Fairy.EquipmentOptions.NotNull()[0].IsLocked = true;

            await EnchantAsync<SelectiveFairyEnchantmentOperation>(keptOption: 1);

            CollectionAssert.AreEqual(new[] { 10, 210, 30 }, _bench.Fairy.RolledOptions.NotNull().Select(o => o.Value).ToArray());
            Assert.AreEqual((100, 99), (_bench.Count(13201), _bench.Count(13253)));
        }

        [TestMethod]
        public async Task AFairyWithoutALevelIsRefused()
        {
            _bench.WithFairy(0).WithMaterials().Rolling(0);

            await EnchantAsync<FairyEnchantmentOperation>();

            Assert.AreEqual(Game18NConstString.YouCanTryWithPlus1Fairy, _result.OfType<MsgiPacket>().Single().Message);
            Assert.AreEqual(100, _bench.Count(13201));
        }

        private static int[] Values(IEnumerable<Data.Dto.EquipmentOptionDto> options) => options.Select(o => o.Value).ToArray();

        private async Task EnchantAsync<T>(byte keptOption = 0) where T : class, IUpgradeOperation =>
            _result = await _bench.World.Create<T>().ExecuteAsync(_bench.Session, new UpgradePacket
            {
                UpgradeType = UpgradePacketType.EnchantFairy, InventoryType = PocketType.Equipment, Slot = FairyBench.FairySlot,
                KeptOption = keptOption
            });
    }
}
