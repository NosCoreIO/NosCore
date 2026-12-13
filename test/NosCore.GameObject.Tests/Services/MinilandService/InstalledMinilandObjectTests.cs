//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.WebApi;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Miniland;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BazaarService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.ShopService;
using NosCore.GameObject.Services.WarehouseService;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD.Steps;
using SpecLight;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FamilyAuthority = NosCore.Data.Enumerations.Family.FamilyAuthority;

namespace NosCore.GameObject.Tests.Services.MinilandService
{
    [TestClass]
    public class InstalledMinilandObjectTests
    {
        private const short ObjectVNum = 3125;
        private const short ArmourVNum = 1;

        private TestWorld World;
        private ClientSession Session;
        private Mock<IMinilandService> Miniland;
        private bool Installed;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Miniland = World.Freeze<Mock<IMinilandService>>();
            Miniland.Setup(s => s.IsInstalled(It.IsAny<long>(), It.IsAny<InventoryItemInstance>()))
                .Returns((long _, InventoryItemInstance item) => Installed && item.Type == NoscorePocketType.Miniland);
            var items = World.CreateItemGenerator(new List<ItemDto>
            {
                new Item
                {
                    Type = NoscorePocketType.Miniland, VNum = ObjectVNum, ItemType = ItemType.Minigame,
                    IsSoldable = true, IsDroppable = true, IsTradable = true, Price = 2000
                },
                new Item
                {
                    Type = NoscorePocketType.Equipment, VNum = ArmourVNum, ItemType = ItemType.Armor,
                    EquipmentSlot = EquipmentType.Armor, IsSoldable = true, Price = 2000
                }
            });
            Session.Character.InventoryService.AddItemToPocket(
                InventoryItemInstance.Create(items.Create(ObjectVNum, 1), Session.Character.CharacterId),
                NoscorePocketType.Miniland, 0);
            Session.Character.InventoryService.AddItemToPocket(
                InventoryItemInstance.Create(items.Create(ArmourVNum, 1), Session.Character.CharacterId),
                NoscorePocketType.Wear, (short)EquipmentType.Armor);
        }

        [TestMethod]
        public async Task AnInstalledObjectCannotBeSoldToAShop()
        {
            await new Spec("An object installed in the miniland cannot be sold to a shop")
                .Given(TheObjectIsInstalled)
                .And(AShopIsOpen)
                .WhenAsync(SellingTheObject)
                .Then(TheObjectIsStillInTheBag)
                .And(NoGoldWasPaid)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnObjectTakenDownCanBeSoldToAShop()
        {
            await new Spec("An object that is not installed can be sold to a shop")
                .Given(AShopIsOpen)
                .WhenAsync(SellingTheObject)
                .Then(TheObjectIsGone)
                .And(GoldWasPaid)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WornEquipmentCannotBeSoldToAShop()
        {
            await new Spec("Equipment the character is wearing cannot be sold to a shop")
                .Given(AShopIsOpen)
                .WhenAsync(SellingTheWornArmour)
                .Then(TheArmourIsStillWorn)
                .And(NoGoldWasPaid)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnInstalledObjectCannotBeDropped()
        {
            await new Spec("An object installed in the miniland cannot be dropped")
                .Given(TheObjectIsInstalled)
                .WhenAsync(DroppingTheObject)
                .Then(TheObjectIsStillInTheBag)
                .And(NothingLiesOnTheMap)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnInstalledObjectCannotBeListedOnTheBazaar()
        {
            await new Spec("An object installed in the miniland cannot be listed on the bazaar")
                .Given(TheObjectIsInstalled)
                .WhenAsync(ListingTheObject)
                .Then(TheObjectIsStillInTheBag)
                .And(TheBazaarWasNotAsked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnInstalledObjectCannotBePutInAPrivateShop()
        {
            await new Spec("An object installed in the miniland cannot be put in a private shop")
                .Given(TheObjectIsInstalled)
                .WhenAsync(OpeningAShopWithTheObject)
                .Then(NoShopIsOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnInstalledObjectCannotBeDepositedInTheFamilyWarehouse()
        {
            await new Spec("An object installed in the miniland cannot be deposited in the family warehouse")
                .Given(TheObjectIsInstalled)
                .WhenAsync(DepositingTheObjectInTheFamilyWarehouse)
                .Then(TheObjectIsStillInTheBag)
                .And(TheWarehouseWasNotAsked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnInstalledObjectCannotBeDestroyed()
        {
            await new Spec("An object installed in the miniland cannot be destroyed")
                .Given(TheObjectIsInstalled)
                .WhenAsync(DestroyingTheObject)
                .Then(TheObjectIsStillInTheBag)
                .ExecuteAsync();
        }

        private Mock<IBazaarHub>? Bazaar;
        private Mock<IWarehouseTransferService>? Warehouse;

        private void TheObjectIsInstalled() => Installed = true;

        private void AShopIsOpen()
        {
            Session.WithNpcAt(100, 1, 1);
            Session.WithWindowOpenedAt(100, NpcDialogWindow.Shop);
        }

        private Task SellingTheObject() =>
            World.Create<NpcSellService>().SellAsync(Session, NoscorePocketType.Miniland, 0, 1);

        private Task SellingTheWornArmour() =>
            World.Create<NpcSellService>().SellAsync(Session, NoscorePocketType.Wear, (short)EquipmentType.Armor, 1);

        private Task DroppingTheObject() =>
            World.Create<ItemDropService>().PutAsync(Session, PocketType.Miniland, 0, 1);

        private Task ListingTheObject()
        {
            Bazaar = World.Freeze<Mock<IBazaarHub>>();
            return World.Create<BazaarTradeService>().ListAsync(Session, new CRegPacket
            {
                Inventory = (byte)PocketType.Miniland,
                Slot = 0,
                Amount = 1,
                Price = 1,
                Durability = BazaarListingDuration.OneDay
            });
        }

        private Task OpeningAShopWithTheObject() =>
            World.Create<PersonalShopService>().OpenAsync(Session, "shop",
                [new MShopItemSubPacket { Type = PocketType.Miniland, Slot = 0, Amount = 1, Price = 1 }]);

        private Task DepositingTheObjectInTheFamilyWarehouse()
        {
            Session.Character.Family = new Family
            {
                FamilyId = 9,
                WarehouseSize = 21,
                Members = [new FamilyCharacterDto { FamilyId = 9, CharacterId = Session.Character.CharacterId, Authority = FamilyAuthority.Head }]
            };
            Session.Character.OpenWarehouse(WarehouseType.FamilyWareHouse);
            Warehouse = World.Freeze<Mock<IWarehouseTransferService>>();
            return World.Create<FamilyWarehouseService>().DepositAsync(Session, PocketType.Miniland, 0, 1, 0);
        }

        private Task DestroyingTheObject() =>
            World.Create<ItemDestroyService>().DestroyAsync(Session, PocketType.Miniland, 0, RequestDeletionType.Confirmed);

        private void TheObjectIsStillInTheBag() =>
            Assert.AreEqual(ObjectVNum, Session.Character.InventoryService.LoadBySlotAndType(0, NoscorePocketType.Miniland)?.ItemInstance.ItemVNum);

        private void TheObjectIsGone() =>
            Assert.IsNull(Session.Character.InventoryService.LoadBySlotAndType(0, NoscorePocketType.Miniland));

        private void TheArmourIsStillWorn() =>
            Assert.AreEqual(ArmourVNum, Session.Character.InventoryService
                .LoadBySlotAndType((short)EquipmentType.Armor, NoscorePocketType.Wear)?.ItemInstance.ItemVNum);

        private void NoGoldWasPaid() => Assert.AreEqual(0, Session.Character.Gold);

        private void GoldWasPaid() => Assert.IsTrue(Session.Character.Gold > 0);

        private void NothingLiesOnTheMap() => Assert.AreEqual(0, Session.Character.MapInstance.MapItemCount);

        private void TheBazaarWasNotAsked() =>
            Bazaar?.Verify(s => s.AddBazaarAsync(It.IsAny<BazaarRequest>()), Times.Never);

        private void NoShopIsOpen() => Assert.IsNull(Session.Character.Shop);

        private void TheWarehouseWasNotAsked() =>
            Warehouse?.Verify(s => s.DepositAsync(It.IsAny<ClientSession>(), It.IsAny<WarehouseSlots>(), It.IsAny<PocketType>(),
                It.IsAny<short>(), It.IsAny<short>(), It.IsAny<short>()), Times.Never);
    }
}
