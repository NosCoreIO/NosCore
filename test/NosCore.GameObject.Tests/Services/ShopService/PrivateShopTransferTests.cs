//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Database.Mapping;
using NosCore.Algorithm.DignityService;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Services.ShopService;
using NosCore.GameObject.Services.TransferService;
using NosCore.Packets;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Shop;
using Moq;
using NosCore.Algorithm.ShellService;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Services.UpgradeService;
using EquipmentOption = NosCore.Database.Entities.EquipmentOption;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Tests.Services.ShopService
{
    [TestClass]
    public class PrivateShopTransferTests
    {
        private TestWorld World;
        private const short ItemVNum = 1;
        private const long UnitPrice = 100;
        private const short WeaponVNum = 2;

        private ClientSession _owner;
        private ClientSession _buyer;
        private ClientSession _secondBuyer;
        private ClientSession _visitor;
        private ItemGenerationService _items;
        private IPersonalShopService _shops;
        private readonly Dictionary<short, Guid> _ownerInstances = new();
        private Exception _buyFailure;
        private IDao<EquipmentOptionDto, Guid> _optionDao;
        private Guid _weaponId;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _owner = await World.CreateSessionAsync();
            _buyer = await World.CreateSessionAsync();
            _secondBuyer = await World.CreateSessionAsync();
            _items = World.CreateItemGenerator(new List<ItemDto>
            {
                new Item { Type = NoscorePocketType.Etc, VNum = ItemVNum, IsTradable = true, IsSoldable = true },
                new Item { Type = NoscorePocketType.Equipment, VNum = WeaponVNum, ItemType = ItemType.Weapon, IsTradable = true, IsSoldable = true }
            });
            _shops = World.Create<PersonalShopService>();

            _owner.Character.MapInstance = World.GetBaseMap(1);
            _owner.Character.PositionX = 7;
            _owner.Character.PositionY = 7;
            foreach (var (slot, amount) in new (short, short)[] { (0, 1), (1, 3) })
            {
                var item = _items.Create(ItemVNum, amount);
                item.Id = Guid.NewGuid();
                World.InventoryService.AddItemToPocket(_owner.Character,
                    InventoryItemInstance.Create(item, _owner.Character.CharacterId), NoscorePocketType.Etc, slot);
                _ownerInstances[slot] = item.Id;
            }

            _optionDao = new Dao<EquipmentOption, EquipmentOptionDto, Guid>(
                NullLogger<Dao<EquipmentOption, EquipmentOptionDto, Guid>>.Instance, TestLocalizers.DaoLog, World.DbContextBuilder, EntityMapper.Instance);

            _buyer.Character.Gold = 10_000;
            _secondBuyer.Character.Gold = 10_000;
        }

        [TestMethod]
        public async Task OpeningAShopWithTheSameInventorySlotTwiceIsRejected()
        {
            await new Spec("Opening a shop with the same inventory slot twice is rejected")
                .WhenAsync(TheOwnerOpensAShopListingSlot_Twice, (short)1)
                .Then(TheOwnerShouldHaveNoShop)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingAWholeStackGivesTheBuyerItsOwnInstance()
        {
            await new Spec("Buying a whole stack gives the buyer its own instance")
                .GivenAsync(TheOwnerOpensTheShop)
                .WhenAsync(TheBuyerBuys_FromShopSlot_, (short)3, (short)1)
                .Then(TheBuyerShouldHold_, 3)
                .And(TheOwnerShouldHold_, 1)
                .And(TheBuyerShouldHave_Gold, 9_700L)
                .And(TheOwnerShouldHave_Gold, 300L)
                .And(NoInstanceShouldBeSharedBetweenOwnerAndBuyer)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABuyerOfLowDignityPaysWhatTheOwnerReceives()
        {
            await new Spec("A buyer of low dignity pays what the owner receives")
                .GivenAsync(TheOwnerOpensTheShop)
                .And(TheBuyerHasADignityOf_, (short)-300)
                .WhenAsync(TheBuyerBuys_FromShopSlot_, (short)3, (short)1)
                .Then(TheBuyerShouldHave_Gold, 9_700L)
                .And(TheOwnerShouldHave_Gold, 300L)
                .ExecuteAsync();
        }

        private void TheBuyerHasADignityOf_(short dignity) => _buyer.Character.Dignity = dignity;

        [TestMethod]
        public async Task TheOwnerSeesTheRunningTotalAndTheStockLeft()
        {
            await new Spec("The owner sees the running total and the stock left")
                .GivenAsync(TheOwnerOpensTheShop)
                .WhenAsync(TheBuyerBuys_FromShopSlot_, (short)2, (short)1)
                .Then(TheOwnerShouldSeeATotalOf_With_SoldFromSlot_And_Left, 200L, 2L, (short)1, 1L)
                .ExecuteAsync();
        }

        private void TheOwnerShouldSeeATotalOf_With_SoldFromSlot_And_Left(long total, long sold, short slot, long left)
        {
            PacketAssert.AreEqual(new SellListPacket
            {
                ValueSold = total,
                SellListSubPacket = [new SellListSubPacket { Slot = slot, Amount = sold, SellAmount = left }],
            }, _owner.LastPackets.OfType<SellListPacket>().Single());
        }

        [TestMethod]
        public async Task BuyingEquipmentKeepsItsOptions()
        {
            await new Spec("Buying equipment keeps its options")
                .GivenAsync(TheOwnerOpensAShopWithAWeaponWithAnOptionOfValue_, 7)
                .WhenAsync(TheBuyerBuysTheWeapon)
                .Then(TheBuyersWeaponShouldHaveAnOptionOfValue_, 7)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASaleThatCannotBeWrittenIsRefused()
        {
            await new Spec("A sale that cannot be written for both characters is refused")
                .GivenAsync(TheOwnerOpensAShopWithAWeaponWithAnOptionOfValue_, 7)
                .WhenAsync(TheBuyerBuysTheWeaponButTheSaleCannotBeWritten)
                .Then(TheBuyerShouldHave_Gold, 10_000L)
                .And(TheOwnerShouldHave_Gold, 0L)
                .And(TheOwnerShouldStillHoldTheWeapon)
                .And(TheBuyerShouldHoldNoWeapon)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWeaponTheOwnerGivesUpWhileItsSaleIsWrittenIsNotSoldAsWell()
        {
            await new Spec("A weapon the owner gives up while the buyer waits for the owner is not sold as well")
                .GivenAsync(TheOwnerOpensAShopWithAWeaponWithAnOptionOfValue_, 7)
                .WhenAsync(TheBuyerBuysTheWeaponWhileTheOwnerGivesItUp)
                .Then(TheBuyerShouldHoldNoWeapon)
                .And(TheBuyerShouldHave_Gold, 10_000L)
                .And(TheOwnerShouldHave_Gold, 0L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASaleGoesThroughWhenABlowClosesTheShopMeanwhile()
        {
            await new Spec("A sale being stored goes through when a blow closes the shop, and the closed shop is not shown again")
                .GivenAsync(TheOwnerOpensTheShop)
                .And(TheShopClosesWhileTheSaleIsStored)
                .WhenAsync(TheBuyerBuys_FromShopSlot_, (short)3, (short)1)
                .Then(TheBuyerShouldHold_, 3)
                .And(TheOwnerShouldHave_Gold, 300L)
                .And(TheOwnerShouldHaveNoShop)
                .And(TheBuyerShouldNotBeShownTheShop)
                .ExecuteAsync();
        }

        private void TheShopClosesWhileTheSaleIsStored()
        {
            World.Freeze<Mock<ISaveService>>().Setup(s => s.SaveTogetherAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<PlayerComponentBundle>()))
                .Returns(async () =>
                {
                    await TheOwnerClosesTheShop();
                    return true;
                });
        }

        private void TheBuyerShouldNotBeShownTheShop() => Assert.IsFalse(_buyer.LastPackets.OfType<NInvPacket>().Any());

        [TestMethod]
        public async Task BuyingPartOfAStackLeavesTheRestWithTheOwner()
        {
            await new Spec("Buying part of a stack leaves the rest with the owner")
                .GivenAsync(TheOwnerOpensTheShop)
                .WhenAsync(TheBuyerBuys_FromShopSlot_, (short)2, (short)1)
                .Then(TheBuyerShouldHold_, 2)
                .And(TheOwnerShouldHold_, 2)
                .And(TheOwnerSlot_ShouldHold_, (short)1, (short)1)
                .And(NoInstanceShouldBeSharedBetweenOwnerAndBuyer)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABuyerShortOfGoldIsRefused()
        {
            await new Spec("A buyer who cannot pay for what they ask is refused and keeps their gold")
                .GivenAsync(TheOwnerOpensTheShop)
                .And(TheBuyerHas_Gold, 299L)
                .WhenAsync(TheBuyerBuys_FromShopSlot_, (short)3, (short)1)
                .Then(TheBuyerShouldHold_, 0)
                .And(TheBuyerShouldHave_Gold, 299L)
                .And(TheOwnerShouldHold_, 4)
                .And(TheBuyerShouldBeToldTheyLackGold)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheOwnerCannotBuyFromTheirOwnShop()
        {
            await new Spec("The owner clicking their own shop buys nothing")
                .GivenAsync(TheOwnerOpensTheShop)
                .WhenAsync(TheOwnerBuys_FromTheirShopSlot_, (short)1, (short)0)
                .Then(TheOwnerShouldHold_, 4)
                .And(TheOwnerShouldHave_Gold, 0L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingNoneBuysNothing()
        {
            await new Spec("Asking for no item buys nothing")
                .GivenAsync(TheOwnerOpensTheShop)
                .WhenAsync(TheBuyerBuys_FromShopSlot_, (short)0, (short)1)
                .Then(TheBuyerShouldHold_, 0)
                .And(TheBuyerShouldHave_Gold, 10_000L)
                .And(TheOwnerShouldHold_, 4)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingAnItemTheOwnerNoLongerHoldsIsRejected()
        {
            await new Spec("Buying an item the owner no longer holds is rejected")
                .GivenAsync(TheOwnerOpensTheShop)
                .And(TheOwnerNoLongerHoldsSlot_, (short)1)
                .WhenAsync(TheBuyerBuys_FromShopSlot_, (short)3, (short)1)
                .Then(TheBuyerShouldHold_, 0)
                .And(TheBuyerShouldHave_Gold, 10_000L)
                .And(TheOwnerShouldHave_Gold, 0L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingMoreThanTheOwnerStillHoldsIsRejected()
        {
            await new Spec("Buying more than the owner still holds is rejected")
                .GivenAsync(TheOwnerOpensTheShop)
                .And(TheOwnersSlot_NowHolds_, (short)1, (short)1)
                .WhenAsync(TheBuyerBuys_FromShopSlot_, (short)2, (short)1)
                .Then(TheBuyerShouldHold_, 0)
                .And(TheBuyerShouldHave_Gold, 10_000L)
                .And(TheOwnerSlot_ShouldHold_, (short)1, (short)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingFromAShopClosedSinceItWasOpenedIsRejected()
        {
            await new Spec("Buying from a shop closed since it was opened is rejected")
                .GivenAsync(TheOwnerOpensTheShop)
                .AndAsync(TheBuyerKeepsTheShopAndTheOwnerClosesIt)
                .WhenAsync(TheBuyerBuysFromTheKeptShop)
                .Then(TheBuyerShouldHold_, 0)
                .And(TheBuyerShouldBeTold_, Game18NConstString.ItemAlreadySold)
                .And(TheBuyerShouldHave_Gold, 10_000L)
                .And(TheOwnerShouldHold_, 4)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClosingTheShopStopsAnsweringClicks()
        {
            await new Spec("Closing the shop stops answering clicks")
                .GivenAsync(TheOwnerOpensTheShop)
                .AndAsync(TheOwnerClosesTheShop)
                .AndAsync(TheOwnerOpensTheShop)
                .WhenAsync(AVisitorClicksTheOwner)
                .Then(TheVisitorShouldReceive_ItemLists, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChangingMapClosesTheShop()
        {
            await new Spec("Changing map closes the shop")
                .GivenAsync(TheOwnerOpensTheShop)
                .WhenAsync(TheOwnerChangesMap)
                .Then(TheOwnerShouldHaveNoShop)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AskingForMoreThanIsLeftShowsWhatIsLeft()
        {
            await new Spec("A buyer whose list is older than the last sale is told, and shown what is left")
                .GivenAsync(TheOwnerOpensTheShop)
                .AndAsync(AnotherBuyerBuys_FromShopSlot_, (short)2, (short)1)
                .WhenAsync(TheBuyerBuys_FromShopSlot_, (short)3, (short)1)
                .Then(TheBuyerShouldHold_, 0)
                .And(TheBuyerShouldBeTold_, Game18NConstString.RemainingItemInsuficiant)
                .And(TheBuyerShouldSee_LeftOnSlot_, (short)1, (short)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AskingForWhatIsSoldOutShowsWhatIsLeft()
        {
            await new Spec("A buyer asking for something sold meanwhile is told so, and shown what is left")
                .GivenAsync(TheOwnerOpensTheShop)
                .AndAsync(AnotherBuyerBuys_FromShopSlot_, (short)3, (short)1)
                .WhenAsync(TheBuyerBuys_FromShopSlot_, (short)3, (short)1)
                .Then(TheBuyerShouldHold_, 0)
                .And(TheBuyerShouldBeTold_, Game18NConstString.ItemAlreadySold)
                .And(TheBuyerShouldSee_LeftOnSlot_, (short)1, (short)0)
                .And(TheBuyerShouldNoLongerSeeSlot_, (short)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TwoBuyersRacingForTheSameStackOnlyOneGetsIt()
        {
            await new Spec("Two buyers racing for the same stack only one gets it")
                .GivenAsync(TheOwnerOpensTheShop)
                .WhenAsync(TwoBuyersBuy_FromShopSlot_AtOnce, (short)3, (short)1)
                .Then(ExactlyOneBuyerShouldHold_, 3)
                .And(TheOwnerShouldHold_, 1)
                .And(TheOwnerShouldHave_Gold, 300L)
                .And(TheBuyersShouldHaveSpent_, 300L)
                .ExecuteAsync();
        }

        private Task Open(MShopPacket packet) => _shops.OpenAsync(_owner, packet.Name, packet.ItemList ?? []);

        private MShopPacket ShopPacket(params (short Slot, short Amount)[] items) => new()
        {
            Type = CreateShopPacketType.Open,
            ItemList = items.Select(i => (MShopItemSubPacket?)new MShopItemSubPacket
            {
                Type = PocketType.Etc, Slot = i.Slot, Amount = i.Amount, Price = UnitPrice
            }).ToList(),
            Name = "shop"
        };

        private async Task TheOwnerOpensAShopWithAWeaponWithAnOptionOfValue_(int value)
        {
            var weapon = _items.Create(WeaponVNum, 1);
            weapon.Id = Guid.NewGuid();
            _weaponId = weapon.Id;
            World.InventoryService.AddItemToPocket(_owner.Character,
                InventoryItemInstance.Create(weapon, _owner.Character.CharacterId), NoscorePocketType.Equipment, 0);
            await _optionDao.TryInsertOrUpdateAsync(new EquipmentOptionDto
            {
                Id = Guid.NewGuid(), WearableInstanceId = weapon.Id, Level = 1, Type = 1, Value = value
            }).OrThrowAsync();
            await Open(new MShopPacket
            {
                Type = CreateShopPacketType.Open,
                ItemList = new List<MShopItemSubPacket?>
                {
                    new() { Type = PocketType.Equipment, Slot = 0, Amount = 1, Price = UnitPrice }
                },
                Name = "shop"
            });
        }

        private ShopPurchaseService Purchases()
        {
            World.Inject<IItemGenerationService>(_items);
            return World.Create<ShopPurchaseService>();
        }

        private Task TheBuyerBuysTheWeapon() =>
            Purchases().BuyAsync(_buyer.Character, _owner.Character.Shop.NotNull(), 0, 1);

        private Task TheBuyerBuysTheWeaponButTheSaleCannotBeWritten()
        {
            World.Freeze<Mock<ITransferService>>().Setup(t => t.TransferAsync(It.IsAny<PlayerComponentBundle>(),
                    It.IsAny<TransferOffer>(), It.IsAny<PlayerComponentBundle>(), It.IsAny<TransferOffer>()))
                .ReturnsAsync((List<KeyValuePair<long, IvnPacket>>?)null);
            return Purchases().BuyAsync(_buyer.Character, _owner.Character.Shop.NotNull(), 0, 1);
        }

        private async Task TheBuyerBuysTheWeaponWhileTheOwnerGivesItUp()
        {
            Task purchase;
            using (await _owner.PacketLock.AcquireAsync())
            {
                purchase = Purchases().BuyAsync(_buyer.Character, _owner.Character.Shop.NotNull(), 0, 1);
                Assert.IsTrue(_owner.Character.Inventory.TryConsume(_owner.Character.Inventory[_weaponId], 1));
            }

            await purchase;
        }

        private void TheOwnerShouldStillHoldTheWeapon() =>
            Assert.IsTrue(_owner.Character.Inventory.ContainsKey(_weaponId));

        private void TheBuyerShouldHoldNoWeapon() =>
            Assert.IsFalse(_buyer.Character.Inventory.Values.Any(i => i.ItemInstance.ItemVNum == WeaponVNum));

        private void TheBuyersWeaponShouldHaveAnOptionOfValue_(int value)
        {
            var weapon = _buyer.Character.Inventory.Values.Single(i => i.ItemInstance.ItemVNum == WeaponVNum);
            Assert.AreNotEqual(_weaponId, weapon.ItemInstanceId);
            Assert.AreEqual(value, ((IItemWithOptions)weapon.ItemInstance).EquipmentOptions.NotNull().Single().Value);
        }

        private Task TheOwnerOpensTheShop() =>
            Open(ShopPacket((0, 1), (1, 3)));

        private Task TheOwnerOpensAShopListingSlot_Twice(short slot) =>
            Open(ShopPacket((slot, 1), (slot, 2)));

        private Task TheOwnerClosesTheShop() =>
            _owner.Character.CloseShopAsync();

        private async Task TheBuyerBuys_FromShopSlot_(short amount, short slot)
        {
            try
            {
                await Purchases().BuyAsync(_buyer.Character, _owner.Character.Shop.NotNull(), slot, amount);
            }
            catch (Exception e)
            {
                _buyFailure = e;
            }
        }

        private Task AnotherBuyerBuys_FromShopSlot_(short amount, short slot) =>
            Purchases().BuyAsync(_secondBuyer.Character, _owner.Character.Shop.NotNull(), slot, amount);

        private void TheBuyerShouldBeTold_(Game18NConstString message) =>
            PacketAssert.AreEqual(new SMemoiPacket { Type = SMemoType.FailPlayer, Message = message },
                _buyer.LastPackets.OfType<SMemoiPacket>().Single());

        private void TheBuyerShouldSee_LeftOnSlot_(short amount, short slot)
        {
            var shown = _buyer.LastPackets.OfType<NInvPacket>().Single().Items.NotNull();
            Assert.AreEqual(amount, shown.Single(i => i?.Slot == slot).NotNull().RareAmount);
        }

        private void TheBuyerShouldNoLongerSeeSlot_(short slot) =>
            Assert.IsFalse(_buyer.LastPackets.OfType<NInvPacket>().Single().Items.NotNull().Any(i => i?.Slot == slot));

        private void TheBuyerHas_Gold(long gold) => _buyer.Character.Gold = gold;

        private Task TheOwnerBuys_FromTheirShopSlot_(short amount, short slot) =>
            Purchases().BuyAsync(_owner.Character, _owner.Character.Shop.NotNull(), slot, amount);

        private void TheBuyerShouldBeToldTheyLackGold() =>
            PacketAssert.AreEqual(new SMemoiPacket { Type = SMemoType.FailNpc, Message = Game18NConstString.NotEnoughGold5 },
                _buyer.LastPackets.OfType<SMemoiPacket>().Last());

        private NosCore.GameObject.Services.ShopService.Shop? _keptShop;

        private async Task TheBuyerKeepsTheShopAndTheOwnerClosesIt()
        {
            _keptShop = _owner.Character.Shop;
            await TheOwnerClosesTheShop();
        }

        private async Task TheBuyerBuysFromTheKeptShop()
        {
            try
            {
                await Purchases().BuyAsync(_buyer.Character, _keptShop.NotNull(), 1, 3);
            }
            catch (Exception e)
            {
                _buyFailure = e;
            }
        }

        private void TheOwnerNoLongerHoldsSlot_(short slot) =>
            _owner.Character.Inventory.Remove(_ownerInstances[slot]);

        private void TheOwnersSlot_NowHolds_(short slot, short amount) =>
            _owner.Character.Inventory[_ownerInstances[slot]].ItemInstance.Amount = amount;

        private Task AVisitorClicksTheOwner()
        {
            _visitor = _secondBuyer;
            _visitor.LastPackets.Clear();
            return _owner.Character.AnswerRequestAsync(_visitor);
        }

        private Task TheOwnerChangesMap() =>
            World.MapChangeService.ChangeMapInstanceAsync(_owner,
                World.GetBaseMap(0).MapInstanceId);

        private async Task TwoBuyersBuy_FromShopSlot_AtOnce(short amount, short slot)
        {
            var shop = _owner.Character.Shop.NotNull();
            using var barrier = new Barrier(2);
            Task Buy(ClientSession session) => Task.Run(async () =>
            {
                barrier.SignalAndWait();
                try
                {
                    await Purchases().BuyAsync(session.Character, shop, slot, amount);
                }
                catch (Exception e)
                {
                    _buyFailure = e;
                }
            });
            await Task.WhenAll(Buy(_buyer), Buy(_secondBuyer));
        }

        private static int Held(ClientSession session) => session.Character.Inventory.CountItem(ItemVNum);

        private void TheOwnerShouldHaveNoShop() => Assert.IsNull(_owner.Character.Shop);

        private void TheBuyerShouldHold_(int amount)
        {
            Assert.IsNull(_buyFailure, _buyFailure?.ToString());
            Assert.AreEqual(amount, Held(_buyer));
        }

        private void TheOwnerShouldHold_(int amount) => Assert.AreEqual(amount, Held(_owner));

        private void TheOwnerSlot_ShouldHold_(short slot, short amount) =>
            Assert.AreEqual(amount, _owner.Character.Inventory.LoadBySlotAndType(slot, NoscorePocketType.Etc)?.ItemInstance.Amount);

        private void TheBuyerShouldHave_Gold(long gold) => Assert.AreEqual(gold, _buyer.Character.Gold);

        private void TheOwnerShouldHave_Gold(long gold) => Assert.AreEqual(gold, _owner.Character.Gold);

        private void NoInstanceShouldBeSharedBetweenOwnerAndBuyer()
        {
            var ownerIds = _owner.Character.Inventory.Values.Select(i => i.ItemInstanceId).ToHashSet();
            var ownerObjects = _owner.Character.Inventory.Values.Select(i => i.ItemInstance).ToList();
            Assert.IsTrue(_buyer.Character.Inventory.Values.All(i =>
                !ownerIds.Contains(i.ItemInstanceId) && ownerObjects.All(o => !ReferenceEquals(o, i.ItemInstance))));
            Assert.IsTrue(_buyer.Character.Inventory.Values.All(i => !_ownerInstances.ContainsValue(i.ItemInstanceId)));
        }

        private void TheVisitorShouldReceive_ItemLists(int count) =>
            Assert.AreEqual(count, _visitor.LastPackets.OfType<NInvPacket>().Count());

        private void ExactlyOneBuyerShouldHold_(int amount)
        {
            Assert.IsNull(_buyFailure, _buyFailure?.ToString());
            var held = new[] { Held(_buyer), Held(_secondBuyer) }.OrderBy(h => h).ToArray();
            CollectionAssert.AreEqual(new[] { 0, amount }, held);
        }

        private void TheBuyersShouldHaveSpent_(long gold) =>
            Assert.AreEqual(gold, 20_000 - _buyer.Character.Gold - _secondBuyer.Character.Gold);
    }
}
