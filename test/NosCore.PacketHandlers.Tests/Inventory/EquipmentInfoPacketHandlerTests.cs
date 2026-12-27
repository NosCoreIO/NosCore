//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.MateService;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.Data.StaticEntities;
using NosCore.Data.Enumerations.Miniland;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.SpecialistCardService;
using NosCore.GameObject.Services.ExchangeService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemInfoService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ShopService;
using NosCore.GameObject.Services.WarehouseService;
using NosCore.PacketHandlers.Inventory;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD;
using SpecLight;

namespace NosCore.PacketHandlers.Tests.Inventory
{
    [TestClass]
    public class EquipmentInfoPacketHandlerTests : SpecBase
    {
        private readonly EInfoWeaponPacket _info = new() { ItemVNum = 1 };
        private EquipmentInfoPacketHandler _handler;

        [TestInitialize]
        public override async Task SetupAsync()
        {
            await base.SetupAsync();
            var itemInfoService = new Mock<IItemInfoService>();
            itemInfoService.Setup(s => s.GenerateInfo(It.Is<IItemInstance>(i => i.ItemVNum == 1 || i.ItemVNum == 912), It.IsAny<SpecialistLevelBoost>())).Returns(_info);
            var itemCatalog = new Mock<IItemCatalog>();
            itemCatalog.Setup(c => c.GetItem(1)).Returns(new Item { VNum = 1 });
            var personalWarehouse = new Mock<IPersonalWarehouseService>();
            personalWarehouse.Setup(w => w.GetItemAsync(Session, WarehouseType.Warehouse, 4)).ReturnsAsync(ItemProvider.Create(1, 1));
            personalWarehouse.Setup(w => w.GetItemAsync(Session, WarehouseType.PetWarehouse, 5)).ReturnsAsync(ItemProvider.Create(1, 1));
            var familyWarehouse = new Mock<IFamilyWarehouseService>();
            familyWarehouse.Setup(w => w.GetItemAsync(Session, 6)).ReturnsAsync(ItemProvider.Create(1, 1));
            _handler = new EquipmentInfoPacketHandler(itemInfoService.Object, itemCatalog.Object, ItemProvider, World.SessionRegistry,
                personalWarehouse.Object, familyWarehouse.Object, new Mock<IEquipmentStatsService>().Object);
        }

        [TestMethod]
        public async Task RightClickingAWeaponInTheBagShowsItsDetails()
        {
            await new Spec("Right clicking a weapon in the bag shows its details")
                .Given(AWeaponIsInEquipmentSlot_, (short)0)
                .WhenAsync(AskingForInfoOn_Slot_, EquipmentInfoType.Equipment, (short)0)
                .Then(TheDetailsAreSent)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(EquipmentInfoType.Warehouse, (short)4)]
        [DataRow(EquipmentInfoType.PartnerWarehouse, (short)5)]
        [DataRow(EquipmentInfoType.FamilyWarehouse, (short)6)]
        public async Task RightClickingAnItemInAWarehouseShowsItsDetails(EquipmentInfoType warehouse, short slot)
        {
            await new Spec("Right clicking an item in a warehouse shows its details")
                .WhenAsync(AskingForInfoOn_Slot_, warehouse, slot)
                .Then(TheDetailsAreSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RightClickingAnEmptyWarehouseSlotSendsNothing()
        {
            await new Spec("Right clicking an empty warehouse slot sends nothing")
                .WhenAsync(AskingForInfoOn_Slot_, EquipmentInfoType.Warehouse, (short)5)
                .Then(NothingIsSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RightClickingAWornWeaponShowsItsDetails()
        {
            await new Spec("Right clicking a worn weapon shows its details")
                .Given(AWeaponIsWorn)
                .WhenAsync(AskingForInfoOn_Slot_, EquipmentInfoType.Worn, (short)EquipmentType.MainWeapon)
                .Then(TheDetailsAreSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RightClickingAnItemInTheCardInventoryShowsItsDetails()
        {
            await new Spec("Right clicking an item in the card inventory shows its details")
                .Given(Item_IsIn_Slot_, (short)912, NoscorePocketType.Specialist, (short)2)
                .WhenAsync(AskingForInfoOn_Slot_, EquipmentInfoType.Specialist, (short)2)
                .Then(TheDetailsAreSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RightClickingAnItemInTheCostumeInventoryShowsItsDetails()
        {
            await new Spec("Right clicking an item in the costume inventory shows its details")
                .Given(Item_IsIn_Slot_, (short)1, NoscorePocketType.Costume, (short)1)
                .WhenAsync(AskingForInfoOn_Slot_, EquipmentInfoType.Costume, (short)1)
                .Then(TheDetailsAreSent)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow((short)1, true)]
        [DataRow((short)2, false)]
        public async Task RightClickingAPartnersWeaponShowsItsDetails(short position, bool shown)
        {
            var partner = TestMates.Partner(Session.Character.CharacterId);
            Session.Character.Mates[partner.MateTransportId] = partner;
            World.InventoryService.AddItemToPocket(Session.Character,
                InventoryItemInstance.Create(ItemProvider.Create(1, 1), Session.Character.CharacterId),
                partner.EquipmentPocket, (short)EquipmentType.MainWeapon);

            await _handler.ExecuteAsync(new EquipmentInfoPacket
            {
                Type = EquipmentInfoType.PartnerEquipment, Slot = position, MateSlot = (byte)EquipmentType.MainWeapon
            }, Session);

            Assert.AreEqual(shown ? 1 : 0, Session.LastPackets.Count(p => ReferenceEquals(p, _info)));
        }

        [TestMethod]
        public async Task AnNpcShopItemIsLookedUpByItsVNum()
        {
            await new Spec("An NPC shop item is looked up by its VNum")
                .WhenAsync(AskingForInfoOn_Slot_, EquipmentInfoType.NpcShop, (short)1)
                .Then(TheDetailsAreSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnknownNpcShopItemSendsNothing()
        {
            await new Spec("An unknown NPC shop item sends nothing")
                .WhenAsync(AskingForInfoOn_Slot_, EquipmentInfoType.NpcShop, (short)30000)
                .Then(NothingIsSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEmptySlotSendsNothing()
        {
            await new Spec("An empty slot sends nothing")
                .WhenAsync(AskingForInfoOn_Slot_, EquipmentInfoType.Equipment, (short)0)
                .Then(NothingIsSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemInTheTradePartnersOfferIsFoundByItsCell()
        {
            await new Spec("An item in the trade partner's offer is found by its cell")
                .Given(ThePartnerOffersAPotionThenAWeapon)
                .WhenAsync(AskingAbout_CellOfTheOfferOf_, (short)1, PartnerId)
                .Then(TheDetailsAreSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOfferOfSomeoneElseThanTheTradePartnerSendsNothing()
        {
            await new Spec("An offer of someone else than the trade partner sends nothing")
                .Given(ThePartnerOffersAPotionThenAWeapon)
                .WhenAsync(AskingAbout_CellOfTheOfferOf_, (short)1, PartnerId + 1)
                .Then(NothingIsSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemInAPlayersShopIsFoundByItsSlot()
        {
            await new Spec("An item in a player's shop is found by its slot")
                .GivenAsync(AnotherPlayerSellsAWeaponInSlot_, (byte)3)
                .WhenAsync(AskingAboutSlot_OfTheShop, (short)3)
                .Then(TheDetailsAreSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEmptySlotOfAPlayersShopSendsNothing()
        {
            await new Spec("An empty slot of a player's shop sends nothing")
                .GivenAsync(AnotherPlayerSellsAWeaponInSlot_, (byte)3)
                .WhenAsync(AskingAboutSlot_OfTheShop, (short)2)
                .Then(NothingIsSent)
                .ExecuteAsync();
        }

        private const long PartnerId = 77;
        private long _sellerId;

        private void ThePartnerOffersAPotionThenAWeapon()
        {
            var own = ExchangeData.Pair(Session.Character.VisualId, PartnerId).Initiator;
            own.Partner.ExchangeItems = new OrderedDictionary<InventoryItemInstance, short>
            {
                [InventoryItemInstance.Create(ItemProvider.Create(1012, 1), PartnerId)] = 1,
                [InventoryItemInstance.Create(ItemProvider.Create(1, 1), PartnerId)] = 1,
            };
            Session.Character.Exchange = own;
        }

        private Task AskingAbout_CellOfTheOfferOf_(short cell, long partnerId) =>
            _handler.ExecuteAsync(new EquipmentInfoPacket { Type = EquipmentInfoType.Exchange, Slot = cell, ShopOwnerId = partnerId }, Session);

        private async Task AnotherPlayerSellsAWeaponInSlot_(byte slot)
        {
            var seller = await World.CreateSessionAsync();
            _sellerId = seller.Character.VisualId;
            var shop = new Shop();
            shop.ShopItems[0] = new ShopItem { Slot = slot, ItemInstance = ItemProvider.Create(1, 1), Price = 10, Amount = 1 };
            seller.Character.Shop = shop;
        }

        private Task AskingAboutSlot_OfTheShop(short slot) =>
            _handler.ExecuteAsync(new EquipmentInfoPacket
            {
                Type = EquipmentInfoType.PersonalShop, Slot = slot, ShopOwnerId = _sellerId
            }, Session);

        private void AWeaponIsInEquipmentSlot_(short slot) =>
            World.InventoryService.AddItemToPocket(Session.Character,
                InventoryItemInstance.Create(ItemProvider.Create(1, 1), Session.Character.CharacterId),
                NoscorePocketType.Equipment, slot);

        private void Item_IsIn_Slot_(short vnum, NoscorePocketType pocket, short slot) =>
            World.InventoryService.AddItemToPocket(Session.Character,
                InventoryItemInstance.Create(ItemProvider.Create(vnum, 1), Session.Character.CharacterId), pocket, slot);

        private void AWeaponIsWorn() =>
            World.InventoryService.AddItemToPocket(Session.Character,
                InventoryItemInstance.Create(ItemProvider.Create(1, 1), Session.Character.CharacterId),
                NoscorePocketType.Wear, (short)EquipmentType.MainWeapon);

        private Task AskingForInfoOn_Slot_(EquipmentInfoType type, short slot) =>
            _handler.ExecuteAsync(new EquipmentInfoPacket { Type = type, Slot = slot }, Session);

        private void TheDetailsAreSent() => Assert.AreSame(_info, GetLastPacket<EInfoWeaponPacket>());

        private void NothingIsSent() => Assert.IsFalse(Session.LastPackets.Any());
    }
}
