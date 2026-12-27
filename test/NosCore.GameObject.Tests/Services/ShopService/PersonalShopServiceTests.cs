//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Map;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Networking.SessionGroup;
using NosCore.GameObject.Services.ShopService;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ShopService
{
    [TestClass]
    public class PersonalShopServiceTests
    {
        private TestWorld World;
        private readonly MShopPacket ShopPacket = new()
        {
            Type = CreateShopPacketType.Open,
            ItemList = new List<MShopItemSubPacket?>
            {
                new() { Type = PocketType.Etc, Slot = 0, Amount = 1, Price = 10000 },
                new() { Type = PocketType.Etc, Slot = 1, Amount = 2, Price = 20000 },
                new() { Type = PocketType.Etc, Slot = 2, Amount = 3, Price = 30000 }
            },
            Name = "TEST SHOP"
        };

        private PersonalShopService Service;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();

            Session = await World.CreateSessionAsync();
            Session.Character.MapInstance.Portals = new List<Portal>
            {
                new()
                {
                    DestinationMapId = Session.Character.MapInstance.Map.MapId,
                    Type = PortalType.Open,
                    SourceMapInstanceId = Session.Character.MapInstance.MapInstanceId,
                    DestinationMapInstanceId = Session.Character.MapInstance.MapInstanceId,
                    DestinationX = 5,
                    DestinationY = 5,
                    PortalId = 1,
                    SourceMapId = Session.Character.MapInstance.Map.MapId,
                    SourceX = 0,
                    SourceY = 0
                }
            };
            Service = World.Create<PersonalShopService>();
        }

        [TestMethod]
        public async Task UserCannotCreateShopCloseToPortal()
        {
            await new Spec("User cannot create shop close to portal")
                .WhenAsync(CreatingShopAtPortal)
                .Then(ShouldReceiveOpenAwayFromPortalError)
                .And(ShopShouldNotBeCreated)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UserCannotCreateShopInTeam()
        {
            await new Spec("User cannot create shop in team")
                .Given(CharacterIsInTeam)
                .WhenAsync(CreatingShop)
                .Then(ShouldReceiveTeammateCannotShopError)
                .And(ShopShouldNotBeCreated)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UserCanCreateShopInGroup()
        {
            await new Spec("User can create shop in group")
                .Given(CharacterIsInGroup)
                .WhenAsync(CreatingShop)
                .Then(NoErrorShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UserCannotCreateShopInNonShopAllowedMap()
        {
            await new Spec("User cannot create shop in non shop allowed map")
                .Given(CharacterIsAwayFromPortal)
                .WhenAsync(CreatingShop)
                .Then(ShouldReceiveUseCommercialMapError)
                .And(ShopShouldNotBeCreated)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UserCannotCreateShopWithMissingItem()
        {
            await new Spec("User cannot create shop with missing item")
                .Given(CharacterHasOnlyOneItem)
                .WhenAsync(CreatingShop)
                .Then(ShopShouldNotBeCreated)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UserCannotCreateShopWithMissingAmount()
        {
            await new Spec("User cannot create shop with missing amount")
                .Given(CharacterHasItemsWithAmount_, 1)
                .WhenAsync(CreatingShop)
                .Then(ShouldReceiveItemsCannotBeTradedError)
                .And(ShopShouldNotBeCreated)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OfferingMoreThanIsHeldClosesTheShopWindow()
        {
            await new Spec("Offering more than is held closes the shop window")
                .Given(CharacterHasTradableItemsWithAmount_, 1)
                .WhenAsync(CreatingShop)
                .Then(TheShopWindowShouldBeClosed)
                .And(ShopShouldNotBeCreated)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWeaponWithAnOwnerCanBeSold()
        {
            await new Spec("A weapon's owner only gates its shell options, so it can still be put in a shop")
                .Given(CharacterHasAnOwned_, ItemType.Weapon)
                .WhenAsync(SellingTheEquipment)
                .Then(ShopShouldBeCreated)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABoundSpecialistCardCannotBeSold()
        {
            await new Spec("A bound specialist card cannot be put in a shop")
                .Given(CharacterHasAnOwned_, ItemType.Specialist)
                .WhenAsync(SellingTheEquipment)
                .Then(ShopShouldNotBeCreated)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATimedItemWhoseTimeHasStartedCannotBeSold()
        {
            await new Spec("A timed amulet whose usage time has started cannot be put in a shop")
                .Given(CharacterHasAnActivatedTimedAmulet)
                .WhenAsync(SellingTheEquipment)
                .Then(ShopShouldNotBeCreated)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATimedItemNotYetWornCanBeSold()
        {
            await new Spec("A timed amulet that was never worn can still be put in a shop")
                .Given(CharacterHasATimedAmulet)
                .WhenAsync(SellingTheEquipment)
                .Then(ShopShouldBeCreated)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(NoscorePocketType.Wear)]
        [DataRow(NoscorePocketType.FirstPartnerInventory)]
        [DataRow(NoscorePocketType.SecondPartnerInventory)]
        [DataRow(NoscorePocketType.ThirdPartnerInventory)]
        public async Task GearThatIsWornCannotBeSold(NoscorePocketType pocket)
        {
            await new Spec("Gear worn by the character or a partner cannot be put in a shop")
                .Given(CharacterHasAWeaponIn_, pocket)
                .WhenAsync(SellingTheGearIn_, pocket)
                .Then(TheShopWindowShouldBeClosed)
                .And(ShopShouldNotBeCreated)
                .ExecuteAsync();
        }

        private void CharacterHasAWeaponIn_(NoscorePocketType pocket)
        {
            var itemBuilder = World.CreateItemGenerator(new List<ItemDto>
            {
                new Item { Type = NoscorePocketType.Equipment, VNum = 1, IsTradable = true, IsSoldable = true, ItemType = ItemType.Weapon }
            });
            World.InventoryService.AddItemToPocket(Session.Character, InventoryItemInstance.Create(itemBuilder.Create(1, 1), 0), pocket, 0);
            Session.Character.MapInstance = World.GetBaseMap(1);
        }

        private Task SellingTheGearIn_(NoscorePocketType pocket) =>
            OpeningAsync(new MShopPacket
            {
                Type = CreateShopPacketType.Open,
                ItemList = new List<MShopItemSubPacket?> { new() { Type = (PocketType)pocket, Slot = 0, Amount = 1, Price = 1000 } },
                Name = "TEST SHOP"
            });

        private void CharacterHasATimedAmulet() => CharacterHasATimedAmulet(null);

        private void CharacterHasAnActivatedTimedAmulet() => CharacterHasATimedAmulet(Instant.FromUtc(2030, 1, 1, 0, 0));

        private void CharacterHasATimedAmulet(Instant? deleteTime)
        {
            var itemBuilder = World.CreateItemGenerator(new List<ItemDto>
            {
                new Item { Type = NoscorePocketType.Equipment, VNum = 1, IsTradable = true, IsSoldable = true, ItemType = ItemType.Jewelery, ItemValidTime = 1800 }
            });
            var item = itemBuilder.Create(1, 1);
            item.ItemDeleteTime = deleteTime;
            World.InventoryService.AddItemToPocket(Session.Character, InventoryItemInstance.Create(item, 0), NoscorePocketType.Equipment, 0);
            Session.Character.MapInstance = World.GetBaseMap(1);
        }

        private void CharacterHasAnOwned_(ItemType itemType)
        {
            var itemBuilder = World.CreateItemGenerator(new List<ItemDto>
            {
                new Item { Type = NoscorePocketType.Equipment, VNum = 1, IsTradable = true, IsSoldable = true, ItemType = itemType }
            });
            var item = itemBuilder.Create(1, 1);
            item.BoundCharacterId = Session.Character.CharacterId;
            World.InventoryService.AddItemToPocket(Session.Character, InventoryItemInstance.Create(item, 0), NoscorePocketType.Equipment, 0);
            Session.Character.MapInstance = World.GetBaseMap(1);
        }

        private Task SellingTheEquipment() =>
            OpeningAsync(new MShopPacket
            {
                Type = CreateShopPacketType.Open,
                ItemList = new List<MShopItemSubPacket?> { new() { Type = PocketType.Equipment, Slot = 0, Amount = 1, Price = 1000 } },
                Name = "TEST SHOP"
            });

        [TestMethod]
        public async Task ANegativePriceClosesTheShopWindow()
        {
            await new Spec("A negative price closes the shop window")
                .Given(CharacterHasTradableItemsWithAmount_, 3)
                .WhenAsync(CreatingShopWithANegativePrice)
                .Then(TheShopWindowShouldBeClosed)
                .And(ShopShouldNotBeCreated)
                .ExecuteAsync();
        }

        private void CharacterHasTradableItemsWithAmount_(int value)
        {
            var itemBuilder = World.CreateItemGenerator(new List<ItemDto>
            {
                new Item { Type = NoscorePocketType.Etc, VNum = 1, IsTradable = true, IsSoldable = true }
            });
            for (short slot = 0; slot < 3; slot++)
            {
                World.InventoryService.AddItemToPocket(Session.Character,
                    InventoryItemInstance.Create(itemBuilder.Create(1, (short)value), 0), NoscorePocketType.Etc, slot);
            }

            Session.Character.MapInstance = World.GetBaseMap(1);
        }

        private Task CreatingShopWithANegativePrice() =>
            OpeningAsync(new MShopPacket
            {
                Type = CreateShopPacketType.Open,
                ItemList = new List<MShopItemSubPacket?> { new() { Type = PocketType.Etc, Slot = 0, Amount = 1, Price = -1 } },
                Name = "TEST SHOP"
            });

        private void TheShopWindowShouldBeClosed() =>
            Assert.IsTrue(Session.LastPackets.OfType<ShopEndPacket>().Any());

        [TestMethod]
        public async Task AnItemThatCannotBeSoldKeepsTheShopClosed()
        {
            await new Spec("An item that cannot be sold keeps the shop closed")
                .Given(CharacterHasTradableItemsThatCannotBeSold)
                .WhenAsync(CreatingShop)
                .Then(ShouldReceiveItemsNotForSellError)
                .And(TheShopWindowShouldBeClosed)
                .And(ShopShouldNotBeCreated)
                .ExecuteAsync();
        }

        private void CharacterHasTradableItemsThatCannotBeSold()
        {
            var itemBuilder = World.CreateItemGenerator(new List<ItemDto>
            {
                new Item { Type = NoscorePocketType.Etc, VNum = 1, IsTradable = true, IsSoldable = false }
            });
            for (short slot = 0; slot < 3; slot++)
            {
                World.InventoryService.AddItemToPocket(Session.Character,
                    InventoryItemInstance.Create(itemBuilder.Create(1, 3), 0), NoscorePocketType.Etc, slot);
            }

            Session.Character.MapInstance = World.GetBaseMap(1);
        }

        private void ShouldReceiveItemsNotForSellError()
        {
            var packet = Session.LastPackets.OfType<SayiPacket>().Single();
            Assert.AreEqual(SayColorType.Red, packet.Type);
            Assert.AreEqual(Game18NConstString.ContainsItemsNotForSell, packet.Message);
        }

        [TestMethod]
        public async Task ClickingAnOpenShopListsItsItems()
        {
            await new Spec("Clicking an open shop lists its items")
                .Given(CharacterHasTradableItems)
                .AndAsync(ShopIsOpenAsync)
                .WhenAsync(AnotherPlayerClicksTheShopAsync)
                .Then(TheOtherPlayerShouldReceiveTheItemList)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UserCanCreateShop()
        {
            await new Spec("User can create shop")
                .Given(CharacterHasTradableItems)
                .WhenAsync(CreatingShop)
                .Then(ShopShouldBeCreated)
                .ExecuteAsync();
        }


        [TestMethod]
        public async Task AnOpenShopMarksItsOwnerAsInAShop()
        {
            await new Spec("An open shop marks its owner as in a shop")
                .Given(CharacterHasTradableItems)
                .WhenAsync(CreatingShop)
                .Then(TheOwnerShouldBeInAShop_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClosingTheShopTakesItsOwnerOutOfTheShop()
        {
            await new Spec("Closing the shop takes its owner out of the shop")
                .Given(CharacterHasTradableItems)
                .WhenAsync(CreatingShop)
                .AndAsync(ClosingTheShopAsync)
                .Then(TheOwnerShouldBeInAShop_, false)
                .And(ShopShouldNotBeCreated)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NoShopOpensDuringAnExchange()
        {
            await new Spec("No shop opens during an exchange")
                .Given(CharacterHasTradableItems)
                .AndAsync(CharacterIsInAnExchangeAsync)
                .WhenAsync(CreatingShop)
                .Then(ShopShouldNotBeCreated)
                .And(TheOwnerShouldBeInAShop_, false)
                .ExecuteAsync();
        }

        private async Task CharacterIsInAnExchangeAsync()
        {
            var partner = await World.CreateSessionAsync();
            Assert.IsTrue(World.Create<GameObject.Services.ExchangeService.ExchangeService>().OpenExchange(Session.Character, partner.Character));
        }

        private Task ClosingTheShopAsync() => Session.Character.CloseShopAsync();

        private void TheOwnerShouldBeInAShop_(bool inShop) =>
            Assert.AreEqual(inShop, Session.Character.InShop);

        [TestMethod]
        public async Task UserCannotCreateEmptyShop()
        {
            await new Spec("User cannot create empty shop")
                .Given(CharacterIsOnShopAllowedMap)
                .WhenAsync(CreatingEmptyShop)
                .Then(ShouldReceiveNoItemToSellError)
                .And(ShopShouldNotBeCreated)
                .ExecuteAsync();
        }

        private void CharacterIsInTeam()
        {
            Session.Character.PositionX = 7;
            Session.Character.PositionY = 7;
            Session.Character.Group = new NosCore.GameObject.Services.GroupService.Group(GroupType.Team, new Mock<ISessionGroupFactory>().Object);
        }

        private void CharacterIsInGroup()
        {
            Session.Character.PositionX = 7;
            Session.Character.PositionY = 7;
            Session.Character.Group = new NosCore.GameObject.Services.GroupService.Group(GroupType.Group, new Mock<ISessionGroupFactory>().Object);
        }

        private void CharacterIsAwayFromPortal()
        {
            Session.Character.PositionX = 7;
            Session.Character.PositionY = 7;
        }

        private void CharacterHasOnlyOneItem()
        {
            var items = new List<ItemDto>
            {
                new Item { Type = NoscorePocketType.Etc, VNum = 1 }
            };
            var itemBuilder = World.CreateItemGenerator(items);

            World.InventoryService.AddItemToPocket(Session.Character, InventoryItemInstance.Create(itemBuilder.Create(1, 1), 0));
            Session.Character.MapInstance = World.GetBaseMap(1);
        }

        private void CharacterHasItemsWithAmount_(int value)
        {
            var items = new List<ItemDto>
            {
                new Item { Type = NoscorePocketType.Etc, VNum = 1 }
            };
            var itemBuilder = World.CreateItemGenerator(items);

            World.InventoryService.AddItemToPocket(Session.Character, InventoryItemInstance.Create(itemBuilder.Create(1, (short)value), 0),
                NoscorePocketType.Etc, 0);
            World.InventoryService.AddItemToPocket(Session.Character, InventoryItemInstance.Create(itemBuilder.Create(1, (short)value), 0),
                NoscorePocketType.Etc, 1);
            World.InventoryService.AddItemToPocket(Session.Character, InventoryItemInstance.Create(itemBuilder.Create(1, (short)value), 0),
                NoscorePocketType.Etc, 2);

            Session.Character.MapInstance = World.GetBaseMap(1);
        }

        private void CharacterHasTradableItems()
        {
            var items = new List<ItemDto>
            {
                new Item { Type = NoscorePocketType.Etc, VNum = 1, IsTradable = true, IsSoldable = true }
            };
            var itemBuilder = World.CreateItemGenerator(items);

            World.InventoryService.AddItemToPocket(Session.Character, InventoryItemInstance.Create(itemBuilder.Create(1, 1), 0),
                NoscorePocketType.Etc, 0);
            World.InventoryService.AddItemToPocket(Session.Character, InventoryItemInstance.Create(itemBuilder.Create(1, 2), 0),
                NoscorePocketType.Etc, 1);
            World.InventoryService.AddItemToPocket(Session.Character, InventoryItemInstance.Create(itemBuilder.Create(1, 3), 0),
                NoscorePocketType.Etc, 2);

            Session.Character.MapInstance = World.GetBaseMap(1);
        }


        private void CharacterIsOnShopAllowedMap()
        {
            Session.Character.MapInstance = World.GetBaseMap(1);
        }

        private async Task CreatingShopAtPortal()
        {
            await OpeningAsync(ShopPacket);
        }

        private async Task CreatingShop()
        {
            await OpeningAsync(ShopPacket);
        }


        private async Task CreatingEmptyShop()
        {
            await OpeningAsync(new MShopPacket
            {
                Type = CreateShopPacketType.Open,
                ItemList = new List<MShopItemSubPacket?>(),
                Name = "TEST SHOP"
            });
        }

        private void ShouldReceiveOpenAwayFromPortalError()
        {
            var packet = (InfoiPacket?)Session.LastPackets.FirstOrDefault(s => s is InfoiPacket);
            Assert.IsTrue(packet?.Message == Game18NConstString.OpenShopAwayPortal);
        }

        private void ShouldReceiveTeammateCannotShopError()
        {
            var packet = (SayiPacket?)Session.LastPackets.FirstOrDefault(s => s is SayiPacket);
            Assert.IsTrue(packet?.VisualType == VisualType.Player && packet?.VisualId == Session.Character.CharacterId && packet?.Type == SayColorType.Red && packet?.Message == Game18NConstString.TeammateCanNotOpenShop);
        }

        private void ShouldReceiveUseCommercialMapError()
        {
            var packet = (InfoiPacket?)Session.LastPackets.FirstOrDefault(s => s is InfoiPacket);
            Assert.IsTrue(packet?.Message == Game18NConstString.UseCommercialMapToShop);
        }

        private void ShouldReceiveItemsCannotBeTradedError()
        {
            var packet = (SayiPacket?)Session.LastPackets.FirstOrDefault(s => s is SayiPacket);
            Assert.IsTrue(packet?.VisualType == VisualType.Player && packet?.VisualId == Session.Character.CharacterId && packet?.Type == SayColorType.Red && packet?.Message == Game18NConstString.SomeItemsCannotBeTraded);
        }

        private void ShouldReceiveNoItemToSellError()
        {
            var packet = (SayiPacket?)Session.LastPackets.FirstOrDefault(s => s is SayiPacket);
            Assert.IsTrue(packet?.VisualType == VisualType.Player && packet?.VisualId == Session.Character.CharacterId && packet?.Type == SayColorType.Yellow && packet?.Message == Game18NConstString.NoItemToSell);
        }

        private async Task ShopIsOpenAsync()
        {
            await OpeningAsync(ShopPacket);
        }

        private ClientSession Visitor;

        private async Task AnotherPlayerClicksTheShopAsync()
        {
            Visitor = await World.CreateSessionAsync();
            Visitor.LastPackets.Clear();
            await Session.Character.AnswerRequestAsync(Visitor);
        }

        private void TheOtherPlayerShouldReceiveTheItemList()
        {
            var packet = Visitor.LastPackets.OfType<NInvPacket>().Single();
            Assert.AreEqual(VisualType.Player, packet.VisualType);
            Assert.AreEqual(Session.Character.VisualId, packet.VisualId);
            Assert.AreEqual(Session.Character.Shop.NotNull().ShopItems.Count, packet.Items.NotNull().Count(i => i != null));
            Assert.IsTrue(Session.Character.Shop.NotNull().ShopItems.Count > 0);
        }

        private void NoErrorShouldBeSent()
        {
            var packet = (SayiPacket?)Session.LastPackets.FirstOrDefault(s => s is SayiPacket);
            Assert.IsNull(packet);
        }

        private void ShopShouldNotBeCreated()
        {
            Assert.IsNull(Session.Character.Shop);
        }

        private void ShopShouldBeCreated()
        {
            Assert.IsNotNull(Session.Character.Shop);
        }

        private async Task OpeningAsync(MShopPacket packet)
        {
            if (await Service.CheckPlaceAsync(Session))
            {
                await Service.OpenAsync(Session, packet.Name, packet.ItemList ?? []);
            }
        }
    }
}
