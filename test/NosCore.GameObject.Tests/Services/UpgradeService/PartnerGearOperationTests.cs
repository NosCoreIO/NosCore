//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.PartnerGearExchangeService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.UpgradeService
{
    [TestClass]
    public class PartnerGearOperationTests
    {
        private const short Sword = 18;
        private const short StarterSword = 4756;
        private const short Crossbow = 73;
        private const short ChampionArmour = 4633;
        private const short PartnerSword = 990;
        private const short PartnerBow = 991;
        private const short PartnerChampionArmour = 4782;
        private const short Sand = 1027;

        private TestWorld World;
        private ClientSession _session;
        private ItemGenerationService _items;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            var items = new List<ItemDto>
            {
                Gear(Sword, EquipmentType.MainWeapon, AttackType.Melee, 1, level: 20),
                Gear(StarterSword, EquipmentType.MainWeapon, AttackType.Melee, 4, level: 20, changesHands: false),
                Gear(Crossbow, EquipmentType.SecondaryWeapon, AttackType.Ranged, 2, level: 30),
                Gear(ChampionArmour, EquipmentType.Armor, AttackType.Melee, 3, level: 65, isHeroic: true),
                Gear(PartnerSword, EquipmentType.MainWeapon, AttackType.Melee, 12),
                Gear(PartnerBow, EquipmentType.MainWeapon, AttackType.Ranged, 12),
                Gear(997, EquipmentType.Armor, AttackType.Melee, 4),
                Gear(PartnerChampionArmour, EquipmentType.Armor, AttackType.Melee, 4, isHeroic: true),
                new Item { VNum = Sand, Type = NoscorePocketType.Main, Material = MaterialType.RiverSand },
            };
            World.Inject<IItemCatalog>(new ItemCatalog(items));
            World.Inject<IPartnerGearExchangeService>(new PartnerGearExchangeService());
            _items = World.CreateItemGenerator(items);
            _session.Character.Gold = 100_000;
            _session.Character.Hold(_items.Create(Sand, 99), NoscorePocketType.Main, 0);
        }

        [TestMethod]
        public async Task AWeaponBecomesThePartnersAndKeepsItsLevelAndValues()
        {
            var sword = Hold(Sword);
            sword.Rare = 3;
            sword.Upgrade = 5;
            sword.DamageMinimum = 7;

            var packets = await ExchangeAsync();

            Assert.AreEqual((PartnerSword, (short?)Sword), (sword.ItemVNum, sword.HoldingVNum));
            Assert.AreEqual((100_000L - 8_000, 79), (_session.Character.Gold, _session.Character.Inventory.CountItem(Sand)));
            PacketAssert.AreEqual(new PdtiPacket
            {
                Type = PdtiPacketType.ConvertIntoPartnerEquipment, Vnum = PartnerSword, RecipeAmount = 1, Slot = 27, ItemUpgrade = 5, Rare = 3,
            }, packets.OfType<PdtiPacket>().Single());
            var window = (EInfoWeaponPacket)World.Create<GameObject.Services.ItemInfoService.ItemInfoService>().GenerateInfo(sword).NotNull();
            Assert.AreEqual((PartnerSword, Sword, (byte)20, (short)47, (short)60),
                (window.ItemVNum, window.Unknown, window.LevelMinimum, window.DamageMinimum, window.DamageMaximum));
        }

        [TestMethod]
        public async Task ASecondaryWeaponBecomesAWeaponOfItsAttackType()
        {
            var crossbow = Hold(Crossbow);

            await ExchangeAsync();

            Assert.AreEqual(PartnerBow, crossbow.ItemVNum);
        }

        [TestMethod]
        public async Task ChampionArmourBecomesChampionArmour()
        {
            var armour = Hold(ChampionArmour);

            await ExchangeAsync();

            Assert.AreEqual(PartnerChampionArmour, armour.ItemVNum);
            var window = (EInfoArmorPacket)World.Create<GameObject.Services.ItemInfoService.ItemInfoService>().GenerateInfo(armour).NotNull();
            Assert.AreEqual((ChampionArmour, (byte)65, (short)30), (window.Unknown, window.LevelMinimum, window.CloseDefence));
        }

        [TestMethod]
        public async Task AnExchangedPieceComesBackFromTheDatabaseAsItWas()
        {
            var sword = Hold(Sword);
            await ExchangeAsync();

            var loaded = (WearableInstance)_items.Convert(sword);

            Assert.AreEqual((PartnerSword, Sword), (loaded.Item.VNum, loaded.MadeFrom.NotNull().VNum));
        }

        [TestMethod]
        [DataRow(Sword, true)]
        [DataRow(StarterSword, false)]
        public async Task AnExchangedPieceIsTradedSoldAndDroppedOnlyWhereItsGearWas(short vnum, bool allowed)
        {
            var sword = Hold(vnum);
            await ExchangeAsync();
            Assert.AreEqual(PartnerSword, sword.ItemVNum);

            var loaded = _items.Convert(sword);

            Assert.AreEqual((allowed, allowed, allowed), (loaded.CanChangeHands(), loaded.IsSoldable(), loaded.IsDroppable()));
        }

        [TestMethod]
        public async Task GearWithOptionsIsRefused()
        {
            var sword = Hold(Sword);
            sword.EquipmentOptions = [new EquipmentOptionDto()];

            await AssertRefusedAsync(sword, Game18NConstString.NoOptionsOnPartnerItems);
        }

        [TestMethod]
        public async Task GearWithRunesIsRefused()
        {
            var sword = Hold(Sword);
            sword.Runes = [new CarvedRune(default, 1, false)];

            await AssertRefusedAsync(sword, Game18NConstString.YouCantTradeRuneWeaponsForPartnerEquipment);
        }

        [TestMethod]
        public async Task APartnersPieceIsNotExchangedAgain()
        {
            Hold(PartnerSword);

            Assert.IsEmpty(await ExchangeAsync());
            Assert.AreEqual(100_000L, _session.Character.Gold);
        }

        [TestMethod]
        public async Task ItCostsNothingWithoutEnoughSand()
        {
            var armour = Hold(ChampionArmour);
            World.InventoryService.RemoveItemAmountByVNum(_session.Character, Sand, 50);

            var packets = await ExchangeAsync();

            Assert.AreEqual(Game18NConstString.NotEnoughIngredients, packets.OfType<InfoiPacket>().Single().Message);
            Assert.AreEqual((ChampionArmour, 100_000L), (armour.ItemVNum, _session.Character.Gold));
        }

        private async Task AssertRefusedAsync(WearableInstance gear, Game18NConstString reason)
        {
            var packets = await ExchangeAsync();

            Assert.AreEqual(reason, packets.OfType<MsgiPacket>().Single().Message);
            Assert.AreEqual((Sword, 100_000L), (gear.ItemVNum, _session.Character.Gold));
        }

        private WearableInstance Hold(short vnum)
        {
            var gear = (WearableInstance)_items.Create(vnum);
            _session.Character.Hold(gear, NoscorePocketType.Equipment, 0);
            return gear;
        }

        private Task<IReadOnlyList<IPacket>> ExchangeAsync() =>
            World.Create<PartnerGearOperation>().ExecuteAsync(_session, new UpgradePacket
            {
                UpgradeType = UpgradePacketType.ItemToPart, InventoryType = PocketType.Equipment, Slot = 0,
            });

        private static Item Gear(short vnum, EquipmentType slot, AttackType attackType, byte subType, byte level = 0, bool isHeroic = false,
            bool changesHands = true) => new()
        {
            VNum = vnum, Type = NoscorePocketType.Equipment, EquipmentSlot = slot, AttackType = attackType, ItemSubType = subType,
            ItemType = slot == EquipmentType.Armor ? ItemType.Armor : ItemType.Weapon, LevelMinimum = level, IsHeroic = isHeroic,
            DamageMinimum = (short)(level > 0 ? 40 : 0), DamageMaximum = (short)(level > 0 ? 60 : 0), CloseDefence = (short)(level > 0 ? 30 : 0),
            IsTradable = changesHands, IsSoldable = changesHands, IsDroppable = changesHands,
        };
    }
}
