//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.ShellService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.UpgradeService
{
    [TestClass]
    public class ShellEngravingOperationTests
    {
        private const WeaponShellOptionType Damage = WeaponShellOptionType.EnhancedDamage;
        private const byte ShellLevel = 80;

        private ShellBench _bench;
        private IReadOnlyList<IPacket> _result;

        [TestInitialize]
        public async Task SetupAsync()
        {
            _bench = await ShellBench.CreateAsync();
            _bench.World.Inject<IShellService>(new ShellService());
            _bench.World.Inject<IChampionOptionService>(new ChampionOptionService(new ChampionShellService(), _bench.Random.Object));
            _bench.World.Inject<IShellOptionService>(_bench.World.Create<GameObject.Services.ShellOptionService.ShellOptionService>());
        }

        [TestMethod]
        [DataRow(0d, false)]
        [DataRow(0.999, true)]
        public async Task ThePenRollsTheValuesAgainInsideTheRangeOfTheShellsLevel(double roll, bool highest)
        {
            WithShell().Rolling(roll);

            await EngraveAsync();

            var range = new ShellService().GetWeaponOptions(1).Single(o => o.Type == Damage);
            var option = _bench.Gear.EquipmentOptions.NotNull().Single();
            Assert.AreEqual(new ShellService().GetValue(highest ? range.Maximum : range.Minimum, ShellLevel), option.Value);
            Assert.AreEqual((byte)Damage, option.Type);
            Assert.IsTrue(_bench.Gear.HasChangedOptions);
            CollectionAssert.AreEqual(new[] { (short)Damage }, _bench.Gear.ShellUpgrades);
            Assert.AreEqual(99, _bench.Count(MaterialType.ShellEngravingPen));
            Assert.AreEqual(Game18NConstString.TheShellEngravingIsComplete, Message());
            Assert.AreEqual(OptionWindowState.Result, _result.OfType<SuSucPacket>().Single().State);
        }

        [TestMethod]
        public async Task GearThatIsNotChampionGearIsRefused()
        {
            WithShell(isHeroic: false);

            await EngraveAsync();

            RefusedWith(Game18NConstString.TheShellEngravingCanOnlyBe);
        }

        [TestMethod]
        public async Task GearBoundToSomeoneElseIsRefused()
        {
            WithShell();
            _bench.Gear.BoundCharacterId = _bench.CharacterId + 1;

            await EngraveAsync();

            RefusedWith(Game18NConstString.ThatIsSomeoneElseSExclusive);
        }

        [TestMethod]
        public async Task TheOptionsChampionGearRolledByItselfStayInTheirOwnRange()
        {
            WithShell();
            _bench.Gear.AppliedShellLevel = null;
            _bench.Random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns((int _, int end) => end - 1);

            await EngraveAsync();

            Assert.AreEqual(new ChampionShellService().GetWeaponOptions(1).Single(o => o.Type == Damage).Maximum,
                _bench.Gear.EquipmentOptions.NotNull().Single().Value);
            Assert.AreEqual(Game18NConstString.TheShellEngravingIsComplete, Message());
        }

        private ShellBench WithShell(bool isHeroic = true)
        {
            _bench.WithGear([Damage], isHeroic, new EquipmentOptionDto { Level = 1, Type = (byte)Damage, Value = 1 }).WithMaterials().Rolling(0.5);
            _bench.Gear.AppliedShellLevel = ShellLevel;
            return _bench;
        }

        private async Task EngraveAsync() =>
            _result = await _bench.World.Create<ShellEngravingOperation>().ExecuteAsync(_bench.Session, new UpgradePacket
            {
                UpgradeType = UpgradePacketType.EngraveShell, InventoryType = PocketType.Equipment, Slot = ShellBench.GearSlot
            });

        private Game18NConstString Message() => _result.OfType<MsgiPacket>().Single().Message;

        private void RefusedWith(Game18NConstString message)
        {
            Assert.AreEqual(message, Message());
            Assert.AreEqual(1, _bench.Gear.EquipmentOptions.NotNull().Single().Value);
            Assert.AreEqual(100, _bench.Count(MaterialType.ShellEngravingPen));
        }
    }
}
