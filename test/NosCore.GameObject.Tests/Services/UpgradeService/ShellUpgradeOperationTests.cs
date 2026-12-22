//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.ShellUpgradeService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ShellUpgradeOptionService;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.UpgradeService
{
    [TestClass]
    public class ShellUpgradeOperationTests
    {
        private const WeaponShellOptionType C = WeaponShellOptionType.EnhancedDamage;
        private const WeaponShellOptionType OtherC = WeaponShellOptionType.Blackout;
        private const WeaponShellOptionType B = WeaponShellOptionType.Freeze;
        private const WeaponShellOptionType A = WeaponShellOptionType.DeadlyBlackout;
        private const WeaponShellOptionType S = WeaponShellOptionType.IncreasedDamage;

        private static readonly EquipmentOptionDto[] FullShell = [Option(1, C), Option(1, OtherC), Option(2, B), Option(3, A), Option(4, S)];
        private static readonly ShellUpgradeService Rules = new();

        private ShellBench _bench;
        private IReadOnlyList<IPacket> _result;

        [TestInitialize]
        public async Task SetupAsync() => _bench = await ShellBench.CreateAsync();

        [TestMethod]
        public async Task ASuccessRaisesAnEffectAndBindsTheGear()
        {
            _bench.WithGear([], options: FullShell).WithMaterials().Rolling(0);

            await SendAsync<ShellUpgradeOperation>();

            UpgradesAre(C);
            Assert.AreEqual(_bench.CharacterId, _bench.Gear.BoundCharacterId);
            Assert.AreEqual(100_000_000 - Rules.GetGoldCost(0), _bench.Session.Character.Gold);
            Assert.AreEqual(100 - Rules.GetMaterialCost(0, ShellUpgradeMaterial.SimpleShellPowder), _bench.Count(MaterialType.SimpleShellPowder));
            PacketAssert.AreEqual(new ScComplPacket
            {
                OptionLevel = 1, OptionType = (byte)C, OptionValue = 100, UpgradeCount = -1,
                Message = Game18NConstString.SuccessTheShellOnHasBeen, ItemVNum = ShellBench.GearVNum, Level = 1
            }, _result.OfType<ScComplPacket>().Single());
        }

        [TestMethod]
        [DataRow(new WeaponShellOptionType[0], 100, new[] { C, OtherC, B })]
        [DataRow(new[] { C }, 100, new[] { C, B })]
        [DataRow(new[] { C, C }, 65, new[] { B, A })]
        [DataRow(new[] { C, C, B }, 65, new[] { B, A })]
        [DataRow(new[] { C, C, B, B }, 25, new[] { A, S })]
        public void OneEffectOfEachGradeRisesTwiceAtMost(WeaponShellOptionType[] upgrades, int share, WeaponShellOptionType[] open)
        {
            _bench.WithGear(upgrades, options: FullShell);
            var options = _bench.World.Create<ShellUpgradeOptionService>();

            CollectionAssert.AreEquivalent(open.Select(o => (byte)o).ToList(),
                options.GetOpenOptions(_bench.Gear).Select(o => o.Option.Type).ToList());
            Assert.AreEqual((byte)share, options.GenerateSuSuc(_bench.Gear).SuccessShare);
        }

        [TestMethod]
        [DataRow(-0.001, 3)]
        [DataRow(0.001, 1)]
        public async Task TheEffectsAlreadyRaisedLowerTheChance(double aside, int level)
        {
            _bench.WithGear([C, C], options: FullShell).WithMaterials().Rolling(Rules.GetSuccessRate(2) * 0.65 / 100 + aside);

            await SendAsync<ShellUpgradeOperation>();

            Assert.AreEqual(level, _bench.Gear.ShellLevel());
        }

        [TestMethod]
        public async Task AMajorFailureTakesTheLastUpgradeBack()
        {
            _bench.WithGear([C, B, C, A], options: FullShell).WithMaterials().Rolling((Rules.GetSuccessRate(4) + 1) / 100);

            await SendAsync<ShellUpgradeOperation>();

            UpgradesAre(C, B, C);
            Assert.AreEqual(Game18NConstString.MajorFailureTheUpgradeLevelHas, Message().Message);
        }

        [TestMethod]
        public async Task APlainFailureOnlyCostsTheMaterials()
        {
            _bench.WithGear([C, B], options: FullShell).WithMaterials().Rolling(0.999);

            await SendAsync<ShellUpgradeOperation>();

            UpgradesAre(C, B);
            Assert.AreEqual(Game18NConstString.TheUpgradeHasFailedAndThe, Message().Message);
            Assert.AreEqual(99, _bench.Count(MaterialType.ShellStabiliser));
        }

        [TestMethod]
        public async Task TheProtectionScrollKeepsTheLevel()
        {
            _bench.WithGear([C, B, C, A], options: FullShell).WithMaterials().Rolling((Rules.GetSuccessRate(4) + 1) / 100);

            await SendAsync<ProtectedShellUpgradeOperation>();

            Assert.AreEqual(4, _bench.Gear.ShellLevel());
            Assert.AreEqual(99, _bench.Count(MaterialType.ShellProtectionScroll));
            PacketAssert.AreEqual(I18NPackets.Msgi(MessageType.Default, Game18NConstString.MajorFailureHoweverThePreventedThe, 2,
                3000 + (int)MaterialType.ShellProtectionScroll), Message());
        }

        [TestMethod]
        [DataRow(0.4, 100, Game18NConstString.TheShellUpgradeFailedButNone)]
        [DataRow(0.6, 95, Game18NConstString.MajorFailureHoweverThePreventedThe)]
        public async Task ThePowerfulScrollHalvesTheGoldAndMaySpareTheMaterials(double secondRoll, int powderLeft, Game18NConstString message)
        {
            _bench.WithGear([C, B, C, A], options: FullShell).WithMaterials().Rolling((Rules.GetSuccessRate(4) + 4) / 100, secondRoll);

            await SendAsync<PowerfulProtectedShellUpgradeOperation>();

            Assert.AreEqual(4, _bench.Gear.ShellLevel());
            Assert.AreEqual(message, Message().Message);
            Assert.AreEqual(powderLeft, _bench.Count(MaterialType.ImprovedShellPowder));
            Assert.AreEqual(99, _bench.Count(MaterialType.PowerfulShellProtectionScroll));
            Assert.AreEqual(100_000_000 - Rules.GetGoldCost(4) / 2, _bench.Session.Character.Gold);
        }

        [TestMethod]
        public async Task TheDivineScrollNeverFails()
        {
            _bench.WithGear([C, B, C, A, B, A, S], options: FullShell).WithMaterials().Rolling(0.999);

            await SendAsync<DivineShellUpgradeOperation>();

            UpgradesAre(C, B, C, A, B, A, S, S);
            Assert.AreEqual(99, _bench.Count(MaterialType.LegendaryShellPowder));
        }

        [TestMethod]
        [DataRow(false, 0, Game18NConstString.TheShellUpgradeCanOnlyBe)]
        [DataRow(true, 2, Game18NConstString.TheShellCannotBeUpgradedAs)]
        public async Task GearThatCannotRiseIsRefusedForFree(bool isHeroic, int level, Game18NConstString message)
        {
            _bench.WithGear(Enumerable.Repeat(C, level).ToArray(), isHeroic, Option(1, C)).WithMaterials().Rolling(0);

            await SendAsync<ShellUpgradeOperation>();

            Assert.AreEqual(level, _bench.Gear.ShellLevel());
            Assert.AreEqual(message, Message().Message);
            Assert.AreEqual(100_000_000, _bench.Session.Character.Gold);
        }

        [TestMethod]
        public void TheUpgradesAddToTheValueAndTheClientGetsTheCount()
        {
            _bench.WithGear([C, B, C], options: FullShell);
            var options = _bench.World.Create<ShellUpgradeOptionService>();

            Assert.AreEqual(100 + 2 * Rules.GetGain(C), options.GetRaisedOptions(_bench.Gear).Single(o => o.Type == (byte)C).Value);
            Assert.AreEqual(100, _bench.Gear.EquipmentOptions.NotNull()[0].Value);
            CollectionAssert.AreEqual(new short?[] { -2, 0, 1, 0, 0 }, options.Describe(_bench.Gear).Select(o => o.UpgradeCount).ToList());
            Assert.AreEqual((short)83, options.GetShownLevel(_bench.Gear));
        }

        private static EquipmentOptionDto Option(byte level, WeaponShellOptionType type) => new() { Level = level, Type = (byte)type, Value = 100 };

        private async Task SendAsync<T>() where T : ShellUpgradeOperationBase =>
            _result = await _bench.World.Create<T>().ExecuteAsync(_bench.Session, new UpgradePacket
            {
                UpgradeType = UpgradePacketType.UpgradeShell, InventoryType = PocketType.Equipment, Slot = ShellBench.GearSlot
            });

        private MsgiPacket Message() => _result.OfType<MsgiPacket>().Single();

        private void UpgradesAre(params WeaponShellOptionType[] upgrades) =>
            CollectionAssert.AreEqual(upgrades.Select(u => (short)u).ToList(), _bench.Gear.ShellUpgrades);
    }
}
