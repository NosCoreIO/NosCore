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
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.UpgradeService
{
    [TestClass]
    public class FairyUpgradeOperationTests
    {
        private FairyBench _bench;
        private IReadOnlyList<IPacket> _result;

        [TestInitialize]
        public async Task SetupAsync() => _bench = await FairyBench.CreateAsync();

        [TestMethod]
        public async Task ASuccessAddsALevelAndAnOptionAndBindsTheFairy()
        {
            _bench.WithFairy(0).WithMaterials().Rolling(0.64, 0, 0.5, 0);
            _bench.Fairy.RolledOptions = [];

            await UpgradeAsync<FairyUpgradeOperation>();

            Assert.AreEqual((byte)1, _bench.Fairy.Upgrade);
            Assert.AreEqual(_bench.CharacterId, _bench.Fairy.BoundCharacterId);
            var option = _bench.Fairy.EquipmentOptions.NotNull().Single();
            Assert.AreEqual(((byte)1, (byte)FairyOptionType.HpIncreased, (byte)FairyOptionRank.C, 400),
                (option.Position, option.Type, option.Level, option.Value));
            Assert.IsTrue(_bench.Fairy.HasChangedOptions);
            Assert.IsNull(_bench.Fairy.RolledOptions);
            PacketAssert.AreEqual(new PaComplPacket
            {
                OptionLevel = 2, OptionType = 1, OptionValue = 400, Message = Game18NConstString.PercentageHasLeveledUp,
                ItemVNum = _bench.Fairy.ItemVNum, Level = 1
            }, _result.OfType<PaComplPacket>().Single());
            Assert.AreEqual((85, 99, 100, 750_000L), (_bench.Count(2689), _bench.Count(2701), _bench.Count(2707), _bench.Session.Character.Gold));
        }

        [TestMethod]
        public async Task TheLastLevelsTakeAPowerfulShard()
        {
            _bench.WithFairy(6).WithMaterials().Rolling(0.99);

            await UpgradeAsync<FairyUpgradeOperation>();

            Assert.AreEqual((100, 99), (_bench.Count(2701), _bench.Count(2707)));
        }

        [TestMethod]
        [DataRow(3, 0.31, true, Game18NConstString.UpgradeFailedAndFairyOvercharged)]
        [DataRow(3, 0.51, false, Game18NConstString.UpdateHasFailed)]
        [DataRow(0, 0.99, false, Game18NConstString.UpdateHasFailed)]
        public async Task AFailureKeepsTheLevelAndMayOvercharge(int level, double roll, bool overcharged, Game18NConstString message)
        {
            _bench.WithFairy((byte)level).WithMaterials().Rolling(roll);

            await UpgradeAsync<FairyUpgradeOperation>();

            Assert.AreEqual((level, overcharged), (_bench.Fairy.Upgrade, _bench.Fairy.IsOvercharged));
            Assert.AreEqual(message, Message().Message);
            Assert.AreEqual(100, _bench.Count(FairyBench.ScrollVNum));
        }

        [TestMethod]
        public async Task AProtectionScrollKeepsTheFairyFromOvercharging()
        {
            _bench.WithFairy(3).WithMaterials().Rolling(0.31);

            await UpgradeAsync<ProtectedFairyUpgradeOperation>();

            Assert.IsFalse(_bench.Fairy.IsOvercharged);
            Assert.AreEqual(99, _bench.Count(FairyBench.ScrollVNum));
            Assert.AreEqual(Game18NConstString.UpgradeFailedButNotOvercharged, Message().Message);
            Assert.AreEqual(FairyBench.ScrollVNum.ToString(), Message().Game18NArguments.Single().ToString());
        }

        [TestMethod]
        public async Task AnOverchargedFairyIsRefusedAndNothingIsSpent()
        {
            _bench.WithFairy(4).WithMaterials().Rolling(0);
            _bench.Fairy.IsOvercharged = true;

            await UpgradeAsync<FairyUpgradeOperation>();

            Assert.AreEqual(Game18NConstString.FairyOverchargedUseItem, Message().Message);
            Assert.AreEqual(FairyBench.GoldenToolVNum.ToString(), Message().Game18NArguments.Single().ToString());
            NothingIsSpent(4);
        }

        [TestMethod]
        public async Task AFairyAtTheLastLevelIsRefused()
        {
            _bench.WithFairy(9).WithMaterials().Rolling(0);

            await UpgradeAsync<FairyUpgradeOperation>();

            Assert.AreEqual(Game18NConstString.ThisFairyAlreadyMax, Message().Message);
            NothingIsSpent(9);
        }

        [TestMethod]
        public async Task SomeoneElsesFairyIsRefused()
        {
            _bench.WithFairy(2).WithMaterials().Rolling(0);
            _bench.Fairy.BoundCharacterId = 999;

            await UpgradeAsync<FairyUpgradeOperation>();

            Assert.AreEqual(Game18NConstString.FairyBoundToSomeoneElseLevelling, Message().Message);
            NothingIsSpent(2);
        }

        [TestMethod]
        public async Task MissingMaterialsRefuseTheUpgrade()
        {
            _bench.WithFairy(1).WithMaterials(14).Rolling(0);

            await UpgradeAsync<FairyUpgradeOperation>();

            Assert.AreEqual(Game18NConstString.NotEnoughIngredients, _result.OfType<InfoiPacket>().Single().Message);
            Assert.AreEqual((byte)1, _bench.Fairy.Upgrade);
        }

        private void NothingIsSpent(byte level)
        {
            Assert.AreEqual((100, 1_000_000L, level), (_bench.Count(2689), _bench.Session.Character.Gold, _bench.Fairy.Upgrade));
        }

        private MsgiPacket Message() => _result.OfType<MsgiPacket>().Single();

        private async Task UpgradeAsync<T>() where T : class, IUpgradeOperation =>
            _result = await _bench.World.Create<T>().ExecuteAsync(_bench.Session, new UpgradePacket
            {
                UpgradeType = UpgradePacketType.UpgradeFairy, InventoryType = PocketType.Equipment, Slot = FairyBench.FairySlot
            });
    }
}
