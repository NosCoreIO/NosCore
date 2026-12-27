//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.ShellService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.ShellOptionService
{
    [TestClass]
    public class ChampionOptionServiceTests
    {
        private const short GearVNum = 4950;
        private const byte PartnerSubType = 12;

        private readonly ChampionShellService _table = new();
        private readonly ChampionOptionService _service = new(new ChampionShellService(), new RandomProvider());
        private TestWorld World;

        [TestInitialize]
        public async Task SetupAsync() => World = await TestWorld.CreateAsync();

        [TestMethod]
        [DataRow(ItemType.Weapon, (short)3)]
        [DataRow(ItemType.Weapon, (short)8)]
        [DataRow(ItemType.Armor, (short)8)]
        public void EveryOptionIsOneOfItsLevelAndOfADifferentType(ItemType type, short rare)
        {
            var gear = Gear(type, rare);
            for (var i = 0; i < 500; i++)
            {
                _service.RollFor(gear);

                var options = gear.EquipmentOptions.NotNull();
                Assert.AreNotEqual(0, options.Count);
                Assert.AreEqual(options.Count, options.Select(o => o.Type).Distinct().Count());
                foreach (var option in options)
                {
                    var range = Range(type, option.Level, option.Type);
                    Assert.IsTrue(option.Value >= range.Minimum && option.Value <= range.Maximum, $"{option.Level} {option.Type} {option.Value}");
                }
            }
        }

        [TestMethod]
        public void RarityEightAlwaysCarriesALevelFourOption()
        {
            var gear = Gear(ItemType.Weapon, 8);
            for (var i = 0; i < 100; i++)
            {
                _service.RollFor(gear);
                Assert.AreEqual(1, gear.EquipmentOptions.NotNull().Count(o => o.Level == 4));
            }
        }

        [TestMethod]
        public void NewOptionsReplaceTheShellAndItsUpgrades()
        {
            var gear = Gear(ItemType.Weapon, 7);
            gear.AppliedShellLevel = 80;
            gear.ShellRarity = 7;
            gear.ShellUpgrades = [1];

            _service.RollFor(gear);

            Assert.IsNull(gear.AppliedShellLevel);
            Assert.IsNull(gear.ShellRarity);
            Assert.IsNull(gear.ShellUpgrades);
            Assert.IsTrue(gear.HasChangedOptions);
        }

        [TestMethod]
        public void RollingTheValuesAgainKeepsTheOptions()
        {
            var gear = Gear(ItemType.Armor, 8);
            _service.RollFor(gear);
            var before = gear.EquipmentOptions.NotNull();

            var after = _service.Reroll(gear);

            CollectionAssert.AreEqual(before.Select(o => (o.Level, o.Type)).ToList(), after.Select(o => (o.Level, o.Type)).ToList());
            Assert.IsTrue(after.All(o => o.Value >= Range(ItemType.Armor, o.Level, o.Type).Minimum));
        }

        [TestMethod]
        [DataRow(false, (short)7, (byte)0)]
        [DataRow(true, (short)0, (byte)0)]
        [DataRow(true, (short)-2, (byte)0)]
        [DataRow(true, (short)7, PartnerSubType)]
        public void OrdinaryUnrankedAndPartnerGearRollsNothing(bool isHeroic, short rare, byte subType)
        {
            var gear = Gear(ItemType.Weapon, rare, isHeroic, subType);

            _service.RollFor(gear);

            Assert.IsFalse(gear.HasChangedOptions);
        }

        [TestMethod]
        [DataRow((sbyte)7, true)]
        [DataRow((sbyte)0, false)]
        public void ChampionGearIsGivenItsOptionsWithItsRarity(sbyte rare, bool hasOptions)
        {
            World.Inject<IChampionOptionService>(_service);
            World.Inject<IItemCatalog>(new ItemCatalog([GearItem(ItemType.Weapon, true, 0)]));

            var gear = (WearableInstance)World.Create<ItemGenerationService>().Create(GearVNum, 1, rare);

            Assert.AreEqual(hasOptions, gear.EquipmentOptions is { Count: > 0 });
        }

        private (int Minimum, int Maximum) Range(ItemType type, byte level, byte option) => type == ItemType.Weapon
            ? _table.GetWeaponOptions(level).Where(o => (byte)o.Type == option).Select(o => (o.Minimum, o.Maximum)).Single()
            : _table.GetArmorOptions(level).Where(o => (byte)o.Type == option).Select(o => (o.Minimum, o.Maximum)).Single();

        private WearableInstance Gear(ItemType type, short rare, bool isHeroic = true, byte subType = 0) =>
            new(GearItem(type, isHeroic, subType), NullLogger<WearableInstance>.Instance, World.LogLanguageLocalizer) { Rare = rare };

        private static Item GearItem(ItemType type, bool isHeroic, byte subType) => new()
        {
            VNum = GearVNum,
            Type = NoscorePocketType.Equipment,
            ItemType = type,
            ItemSubType = subType,
            EquipmentSlot = type == ItemType.Weapon ? EquipmentType.MainWeapon : EquipmentType.Armor,
            IsHeroic = isHeroic,
        };
    }
}
