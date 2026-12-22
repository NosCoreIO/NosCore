//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.DignityService;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapInstanceAccessService;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.GameObject.Services.ShopService;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD;
using SpecLight;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests
{
    [TestClass]
    public class ShopTests : SpecBase
    {
        private IMapInstanceAccessorService InstanceProvider;
        private ItemGenerationService ItemBuilder;

        [TestInitialize]
        public override async Task SetupAsync()
        {
            await base.SetupAsync();
            World.WorldConfiguration.Value.BackpackSize = 3;
            InstanceProvider = World.MapInstanceAccessorService;
        }

        [TestMethod]
        public async Task BuyingFromNonExistentSlotShouldFail()
        {
            await new Spec("Buying from non existent slot should fail")
                .Given(CharacterHasGold_, 9999999999L)
                .WhenAsync(AttemptingToBuyFromWrongSlotAsync)
                .Then(NoPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingMoreThanShopQuantityShouldFail()
        {
            await new Spec("Buying more than shop quantity should fail")
                .Given(CharacterHasGold_, 9999999999L)
                .WhenAsync(AttemptingToBuyMoreThanAvailableAsync)
                .Then(NoPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingWithoutEnoughGoldShouldFail()
        {
            await new Spec("Buying without enough gold should fail")
                .Given(CharacterHasGold_, 500000L)
                .WhenAsync(AttemptingToBuy_ItemsAsync, 99)
                .Then(ShouldReceiveNotEnoughGoldMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingFromAPlayerWhoCannotCarryMoreGoldShouldFail()
        {
            await new Spec("Buying from a player who cannot carry more gold should fail")
                .Given(CharacterHasGold_, 9999999999L)
                .WhenAsync(AttemptingToBuyFromAShopOwnerAtTheGoldCapAsync)
                .Then(ShouldReceiveShopOwnerTooRichMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingWithoutEnoughReputationShouldFail()
        {
            await new Spec("Buying without enough reputation should fail")
                .Given(CharacterHasReputation_, 500000L)
                .WhenAsync(AttemptingToBuyReputationItemAsync)
                .Then(ShouldReceiveReputationError)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingWithoutInventorySpaceShouldFail()
        {
            await new Spec("Buying without inventory space should fail")
                .Given(CharacterHasGoldButFullInventory)
                .WhenAsync(AttemptingToBuyWithFullInventoryAsync)
                .Then(ShouldReceiveNotEnoughSpaceMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SuccessfulPurchaseShouldUpdateGoldAndInventory()
        {
            await new Spec("Successful purchase should update gold and inventory")
                .Given(CharacterHasGoldAndPartialInventory)
                .WhenAsync(Buying998ItemsAt1GoldEachAsync)
                .Then(AllInventorySlotsShouldHave_Items, 999)
                .And(GoldShouldBeDeducted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EachPieceOfEquipmentBoughtTakesItsOwnSlot()
        {
            await new Spec("Each piece of equipment bought takes its own slot")
                .Given(CharacterHasGold_, 5000L)
                .WhenAsync(Buying_WeaponsAt1000GoldEachAsync, 2)
                .Then(TheEquipmentPocketShouldHold_SingleWeapons, 2)
                .And(GoldShouldBeUnchangedAt_, 3000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EquipmentThatDoesNotFitIsNotSoldAtAll()
        {
            await new Spec("Equipment that does not fit is not sold at all")
                .Given(CharacterHasGold_, 5000L)
                .WhenAsync(Buying_WeaponsAt1000GoldEachAsync, 4)
                .Then(ShouldReceiveNotEnoughSpaceMessage)
                .And(TheEquipmentPocketShouldHold_SingleWeapons, 0)
                .And(GoldShouldBeUnchangedAt_, 5000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SuccessfulReputationPurchaseShouldUpdateReputation()
        {
            await new Spec("Successful reputation purchase should update reputation")
                .Given(CharacterHasReputationAndPartialInventory)
                .WhenAsync(Buying998ItemsAt1ReputationEachAsync)
                .Then(AllInventorySlotsShouldHave_Items, 999)
                .And(ReputationShouldBeDeducted)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(0, 7)]
        [DataRow(2, 6)]
        [DataRow(50, 3)]
        [DataRow(70, 2)]
        [DataRow(99, 1)]
        public async Task EquipmentBoughtWithReputationGetsARolledRarity(int roll, int rarity)
        {
            await new Spec("Equipment bought with reputation gets a rolled rarity")
                .Given(TheRarityRollIs_, roll)
                .WhenAsync(BuyingAWeaponFor_ReputationAndGoldAsync, 1000L, 0L)
                .Then(TheBoughtWeaponShouldHaveRarity_, rarity)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EquipmentBoughtWithGoldKeepsNoRarity()
        {
            await new Spec("Equipment bought with gold keeps no rarity")
                .Given(TheRarityRollIs_, 0)
                .WhenAsync(BuyingAWeaponFor_ReputationAndGoldAsync, 0L, 1000L)
                .Then(TheBoughtWeaponShouldHaveRarity_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingRejectsWhenPriceTimesAmountWouldOverflowLong()
        {
            await new Spec("Buying at extreme unit price * amount rejects silently instead of wrapping to a negative total")
                .Given(CharacterHasGold_, 9_999_999_999L)
                .WhenAsync(AttemptingToBuyTwoOfExtremePricedItemAsync)
                .Then(NoPacketShouldBeSent)
                .And(GoldShouldBeUnchangedAt_, 9_999_999_999L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingRejectsWhenReputPriceTimesAmountWouldOverflowLong()
        {
            await new Spec("Buying at extreme unit reput price * amount rejects silently")
                .Given(CharacterHasReputation_, 9_999_999_999L)
                .WhenAsync(AttemptingToBuyTwoOfExtremeReputPricedItemAsync)
                .Then(NoPacketShouldBeSent)
                .ExecuteAsync();
        }

        private async Task AttemptingToBuyTwoOfExtremePricedItemAsync()
        {
            var itemBuilder = CreateItemBuilder(price: long.MaxValue);
            var shop = CreateShop(itemBuilder, amount: 5);
            await Purchases(itemBuilder).BuyAsync(Session.Character, shop, 0, 2);
        }

        private async Task AttemptingToBuyTwoOfExtremeReputPricedItemAsync()
        {
            var itemBuilder = CreateItemBuilder(price: 0, reputPrice: long.MaxValue);
            var shop = CreateShop(itemBuilder, amount: 5);
            await Purchases(itemBuilder).BuyAsync(Session.Character, shop, 0, 2);
        }

        private void GoldShouldBeUnchangedAt_(long expected)
        {
            Assert.AreEqual(expected, Session.Character.Gold);
        }

        private ShopPurchaseService Purchases(IItemGenerationService items) => new(World.InventoryService, World.WorldConfiguration, items,
            World.Create<DignityService>(), World.Create<IShellOptionService>(), World.ItemInstanceDao, new Moq.Mock<NosCore.GameObject.Services.MinilandService.IMinilandService>().Object,
            World.Random.Object, World.ActionLog.Object);

        private Shop CreateShop(ItemGenerationService itemBuilder, short amount = -1, long? price = null, byte slot = 0)
        {
            var list = new ConcurrentDictionary<int, ShopItem>();
            var shopItem = new ShopItem
            {
                Slot = slot,
                ItemInstance = itemBuilder.Create(1, amount),
                Type = 0
            };
            if (amount > 0)
            {
                shopItem.Amount = amount;
            }
            if (price.HasValue)
            {
                shopItem.Price = price.Value;
            }
            list.TryAdd(slot, shopItem);
            return new Shop { ShopItems = list };
        }

        private ItemGenerationService CreateItemBuilder(long price = 500000, long reputPrice = 0)
        {
            var items = new List<ItemDto>
            {
                new Item { Type = NoscorePocketType.Etc, VNum = 1, IsSoldable = true, Price = price, ReputPrice = reputPrice }
            };
            return World.CreateItemGenerator(items);
        }

        private void CharacterHasGold_(long gold)
        {
            CharacterHasGold(gold);
        }

        private void CharacterHasReputation_(long reput)
        {
            Session.Character.Reputation = reput;
        }

        private async Task AttemptingToBuyFromWrongSlotAsync()
        {
            var itemBuilder = CreateItemBuilder();
            var shop = CreateShop(itemBuilder);
            await Purchases(itemBuilder).BuyAsync(Session.Character, shop, 1, 99);
        }


        private async Task AttemptingToBuyMoreThanAvailableAsync()
        {
            var itemBuilder = CreateItemBuilder();
            var list = new ConcurrentDictionary<int, ShopItem>();
            list.TryAdd(0, new ShopItem
            {
                Slot = 0,
                ItemInstance = itemBuilder.Create(1, -1),
                Type = 0,
                Amount = 98
            });
            var shop = new Shop { ShopItems = list };
            await Purchases(itemBuilder).BuyAsync(Session.Character, shop, 0, 99);
        }

        private async Task AttemptingToBuy_ItemsAsync(int value)
        {
            var itemBuilder = CreateItemBuilder();
            var shop = CreateShop(itemBuilder);

            await Purchases(itemBuilder).BuyAsync(Session.Character, shop, 0, 99);
        }

        private async Task AttemptingToBuyFromAShopOwnerAtTheGoldCapAsync()
        {
            var itemBuilder = CreateItemBuilder();
            var shop = CreateShop(itemBuilder, 1, 1000);
            var owner = (await World.CreateSessionAsync()).Character;
            owner.Gold = World.WorldConfiguration.Value.MaxGoldAmount;
            shop.OwnerCharacter = owner;
            Session.LastPackets.Clear();
            await Purchases(itemBuilder).BuyAsync(Session.Character, shop, 0, 1);
        }

        private void ShouldReceiveShopOwnerTooRichMessage()
        {
            var packet = GetLastPacket<SMemoiPacket>();
            Assert.IsNotNull(packet);
            Assert.AreEqual(SMemoType.FailPlayer, packet.Type);
            Assert.AreEqual(Game18NConstString.TradeFailedMaxMoney, packet.Message);
        }

        private void ShouldReceiveNotEnoughGoldMessage()
        {
            var packet = GetLastPacket<SMemoiPacket>();
            Assert.IsNotNull(packet);
            Assert.AreEqual(Game18NConstString.NotEnoughGold5, packet.Message);
        }

        private async Task AttemptingToBuyReputationItemAsync()
        {
            var itemBuilder = CreateItemBuilder(0, 500000);
            var shop = CreateShop(itemBuilder);
            await Purchases(itemBuilder).BuyAsync(Session.Character, shop, 0, 99);
        }

        private void ShouldReceiveReputationError()
        {
            var packet = GetLastPacket<SMemoiPacket>();
            Assert.IsNotNull(packet);
            Assert.AreEqual(Game18NConstString.ReputationNotHighEnough, packet.Message);
        }

        private void CharacterHasGoldButFullInventory()
        {
            CharacterHasGold(500000);
            ItemBuilder = CreateItemBuilder(1);
            
            World.InventoryService.AddItemToPocket(Session.Character,
                InventoryItemInstance.Create(ItemBuilder.Create(1, 999), Session.Character.CharacterId),
                NoscorePocketType.Etc, 0);
            World.InventoryService.AddItemToPocket(Session.Character,
                InventoryItemInstance.Create(ItemBuilder.Create(1, 999), Session.Character.CharacterId),
                NoscorePocketType.Etc, 1);
            World.InventoryService.AddItemToPocket(Session.Character,
                InventoryItemInstance.Create(ItemBuilder.Create(1, 999), Session.Character.CharacterId),
                NoscorePocketType.Etc, 2);
        }

        private async Task AttemptingToBuyWithFullInventoryAsync()
        {
            var shop = CreateShop(ItemBuilder, -1, 1);
            await Purchases(ItemBuilder).BuyAsync(Session.Character, shop, 0, 999);
        }

        private void ShouldReceiveNotEnoughSpaceMessage()
        {
            ShouldReceiveMessage(Game18NConstString.NotEnoughSpace);
        }

        private void CharacterHasGoldAndPartialInventory()
        {
            CharacterHasGold(500000);
            ItemBuilder = CreateItemBuilder(1);
            
            World.InventoryService.AddItemToPocket(Session.Character,
                InventoryItemInstance.Create(ItemBuilder.Create(1, 999), Session.Character.CharacterId),
                NoscorePocketType.Etc, 0);
            World.InventoryService.AddItemToPocket(Session.Character,
                InventoryItemInstance.Create(ItemBuilder.Create(1, 999), Session.Character.CharacterId),
                NoscorePocketType.Etc, 1);
            World.InventoryService.AddItemToPocket(Session.Character,
                InventoryItemInstance.Create(ItemBuilder.Create(1, 1), Session.Character.CharacterId),
                NoscorePocketType.Etc, 2);
        }

        private async Task Buying998ItemsAt1GoldEachAsync()
        {
            var shop = CreateShop(ItemBuilder);
            await Purchases(ItemBuilder).BuyAsync(Session.Character, shop, 0, 998);
        }

        private void AllInventorySlotsShouldHave_Items(int value)
        {
            Assert.IsTrue(Session.Character.Inventory.All(s => s.Value.ItemInstance?.Amount == 999));
        }

        private void GoldShouldBeDeducted()
        {
            Assert.AreEqual(499002, Session.Character.Gold);
        }

        private void CharacterHasReputationAndPartialInventory()
        {
            Session.Character.Reputation = 500000;
            ItemBuilder = CreateItemBuilder(0, 1);
            
            World.InventoryService.AddItemToPocket(Session.Character,
                InventoryItemInstance.Create(ItemBuilder.Create(1, 999), Session.Character.CharacterId),
                NoscorePocketType.Etc, 0);
            World.InventoryService.AddItemToPocket(Session.Character,
                InventoryItemInstance.Create(ItemBuilder.Create(1, 999), Session.Character.CharacterId),
                NoscorePocketType.Etc, 1);
            World.InventoryService.AddItemToPocket(Session.Character,
                InventoryItemInstance.Create(ItemBuilder.Create(1, 1), Session.Character.CharacterId),
                NoscorePocketType.Etc, 2);
        }

        private async Task Buying998ItemsAt1ReputationEachAsync()
        {
            var list = new ConcurrentDictionary<int, ShopItem>();
            list.TryAdd(0, new ShopItem { Slot = 0, ItemInstance = ItemBuilder.Create(1), Type = 0 });
            var shop = new Shop { ShopItems = list };
            await Purchases(ItemBuilder).BuyAsync(Session.Character, shop, 0, 998);
        }

        private async Task Buying_WeaponsAt1000GoldEachAsync(int amount)
        {
            var itemBuilder = World.CreateItemGenerator(new List<ItemDto>
                {
                    new Item { Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon, VNum = 1, IsSoldable = true, Price = 1000 }
                });
            var shop = CreateShop(itemBuilder);
            await Purchases(itemBuilder).BuyAsync(Session.Character, shop, 0, (short)amount);
        }

        private void TheEquipmentPocketShouldHold_SingleWeapons(int count)
        {
            var weapons = Session.Character.Inventory.Values
                .Where(i => i.Type == NoscorePocketType.Equipment).ToList();
            Assert.AreEqual(count, weapons.Count);
            Assert.IsTrue(weapons.All(w => w.ItemInstance.Amount == 1));
        }

        private void TheRarityRollIs_(int roll)
        {
            World.Random.Setup(r => r.Next(0, 100)).Returns(roll);
        }

        private async Task BuyingAWeaponFor_ReputationAndGoldAsync(long reputPrice, long price)
        {
            Session.Character.Reputation = 5000;
            CharacterHasGold(5000);
            var itemBuilder = World.CreateItemGenerator(new List<ItemDto>
                {
                    new Item
                    {
                        Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon, VNum = 1, IsSoldable = true,
                        Price = price, ReputPrice = reputPrice
                    }
                });
            var shop = CreateShop(itemBuilder);
            await Purchases(itemBuilder).BuyAsync(Session.Character, shop, 0, 1);
        }

        private void TheBoughtWeaponShouldHaveRarity_(int rarity)
        {
            var weapon = Session.Character.Inventory.Values.Single(i => i.Type == NoscorePocketType.Equipment);
            Assert.AreEqual((sbyte)rarity, weapon.ItemInstance.Rare);
        }

        private void ReputationShouldBeDeducted()
        {
            Assert.AreEqual(499002, Session.Character.Reputation);
        }
    }
}
