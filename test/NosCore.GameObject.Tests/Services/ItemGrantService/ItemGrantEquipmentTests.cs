//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.RarityPointService;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ItemGrantService;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ItemGrantService
{
    [TestClass]
    public class ItemGrantEquipmentTests
    {
        private const short BootsVNum = 2001;
        private const short ArmorVNum = 2002;
        private const short HatVNum = 2003;
        private const short BoxVNum = 2004;
        private const short ColoredVNum = 2005;
        private const short BasicUpgradeVNum = 2006;
        private const short NecklaceVNum = 2007;

        private static readonly List<ItemDto> Items = new()
        {
            new Item
            {
                VNum = BootsVNum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Fashion, EquipmentSlot = EquipmentType.Boots,
                FireResistance = 2, WaterResistance = 3, LightResistance = 4, DarkResistance = 5
            },
            new Item { VNum = ArmorVNum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Armor, EquipmentSlot = EquipmentType.Armor },
            new Item { VNum = HatVNum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Fashion, EquipmentSlot = EquipmentType.Hat },
            new Item { VNum = BoxVNum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Box, Effect = ItemEffectType.BoxEffect },
            new Item
            {
                VNum = ColoredVNum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Fashion, EquipmentSlot = EquipmentType.CostumeHat,
                IsColored = true
            },
            new Item
            {
                VNum = BasicUpgradeVNum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon,
                EquipmentSlot = EquipmentType.MainWeapon, BasicUpgrade = 4
            },
            new Item { VNum = NecklaceVNum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Jewelery, EquipmentSlot = EquipmentType.Necklace },
        };

        private TestWorld World;
        private ClientSession Session;
        private GameObject.Services.ItemGrantService.ItemGrantService Service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            var catalog = new ItemCatalog(Items);
            Service = new GameObject.Services.ItemGrantService.ItemGrantService(
                NullLogger<GameObject.Services.ItemGrantService.ItemGrantService>.Instance,
                catalog,
                World.WorldConfiguration,
                new ItemGenerationService(catalog, NullLoggerFactory.Instance, World.LogLanguageLocalizer,
                    new RarityPointService(), new NosCore.GameObject.Services.BattleService.RandomProvider()),
                World.LogLanguageLocalizer,
                new RarityPointService(), new NosCore.GameObject.Services.BattleService.RandomProvider());
        }

        private IItemInstance Granted(short vnum, short? designOrAmount, byte? upgrade)
        {
            var result = Service.Grant(Session.Character, vnum, designOrAmount, upgrade);
            var granted = result.Value as ItemGranted;
            Assert.IsNotNull(granted, $"expected the item to be granted, got {result.Value}");
            return granted.Items.Single().ItemInstance;
        }

        [TestMethod]
        public void BootsGainEachResistanceTimesTheirUpgrade()
        {
            var boots = (WearableInstance)Granted(BootsVNum, null, 3);

            Assert.AreEqual(3, boots.Upgrade);
            Assert.AreEqual((short)6, boots.FireResistance);
            Assert.AreEqual((short)9, boots.WaterResistance);
            Assert.AreEqual((short)12, boots.LightResistance);
            Assert.AreEqual((short)15, boots.DarkResistance);
        }

        [TestMethod]
        public void AnArmorTakesTheFirstValueAsItsRarity()
        {
            var armor = Granted(ArmorVNum, 5, 2);

            Assert.AreEqual((sbyte)5, armor.Rare);
            Assert.AreEqual((byte)2, armor.Upgrade);
        }

        [TestMethod]
        public void AnItemOutsideTheRarityGroupIgnoresTheFirstValue()
        {
            var necklace = Granted(NecklaceVNum, 5, null);

            Assert.AreEqual((sbyte)0, necklace.Rare);
        }

        [TestMethod]
        public void AZeroUpgradeFallsBackToTheItemsBasicUpgrade()
        {
            Assert.AreEqual((byte)4, Granted(BasicUpgradeVNum, null, 0).Upgrade);
        }

        [TestMethod]
        public void ABoxTakesTheSecondValueAsItsRarity()
        {
            var box = Granted(BoxVNum, 2, 6);

            Assert.AreEqual((sbyte)6, box.Rare);
            Assert.AreEqual((short)2, box.Design);
        }

        [TestMethod]
        public void AColouredItemTakesTheFirstValueAsItsDesignAndIgnoresTheRarity()
        {
            var costume = Granted(ColoredVNum, 7, 6);

            Assert.AreEqual((short)7, costume.Design);
            Assert.AreEqual((sbyte)0, costume.Rare);
        }

        [TestMethod]
        public void AFullBagReportsNotEnoughSpace()
        {
            ItemGrantOutcome? outcome = null;
            for (var i = 0; i < 200 && outcome == null; i++)
            {
                outcome = Service.Grant(Session.Character, HatVNum, null, null).Value as ItemGrantOutcome?;
            }

            Assert.AreEqual(ItemGrantOutcome.NotEnoughSpace, outcome);
        }
    }
}
