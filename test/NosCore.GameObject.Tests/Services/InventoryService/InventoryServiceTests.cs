//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.RarityPointService;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging.Abstractions;
using SpecLight;
using System;
using System.Collections.Generic;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using System.Linq;

namespace NosCore.GameObject.Tests.Services.InventoryService
{
    [TestClass]
    public class InventoryServiceTests
    {
        private GameObject.Services.ItemGenerationService.ItemGenerationService ItemProvider;
        private IInventoryService Inventory { get; set; }
        private readonly List<StaticBonusDto> StaticBonuses = new();

        [TestInitialize]
        public void Setup()
        {
            var items = new List<ItemDto>
            {
                new Item {Type = NoscorePocketType.Main, VNum = 1012},
                new Item {Type = NoscorePocketType.Main, VNum = 1013},
                new Item {Type = NoscorePocketType.Equipment, VNum = 1, ItemType = ItemType.Weapon},
                new Item {Type = NoscorePocketType.Equipment, VNum = 2, ItemType = ItemType.Weapon},
                new Item {Type = NoscorePocketType.Equipment, VNum = 912, ItemType = ItemType.Specialist},
                new Item {Type = NoscorePocketType.Equipment, VNum = 924, ItemType = ItemType.Fashion},
                new Item {Type = NoscorePocketType.Equipment, VNum = 4500, ItemType = ItemType.Box, ItemSubType = 2}
            };
            ItemProvider = new GameObject.Services.ItemGenerationService.ItemGenerationService(new ItemCatalog(items), NullLoggerFactory.Instance, TestLocalizers.Log, new RarityPointService(), new NosCore.GameObject.Services.BattleService.RandomProvider());
            Inventory = new GameObject.Services.InventoryService.InventoryService(new ItemCatalog(items), Options.Create(new WorldConfiguration { Database = new(), MasterCommunication = new(), BackpackSize = 3, MaxItemAmount = 999 }),
                NullLogger<NosCore.GameObject.Services.InventoryService.InventoryService>.Instance, TestLocalizers.Log, () => StaticBonuses);
        }

        [TestMethod]
        public void ABackpackBonusWidensTheMainPocketsAsSoonAsItIsHeld()
        {
            StaticBonuses.Add(new StaticBonusDto { StaticBonusType = StaticBonusType.BackPack });

            Assert.AreEqual((15, 15, 15), (Inventory.GetMaxSlots(NoscorePocketType.Main),
                Inventory.GetMaxSlots(NoscorePocketType.Equipment), Inventory.GetMaxSlots(NoscorePocketType.Etc)));
            Assert.AreEqual(45, Inventory.GetMaxSlots(NoscorePocketType.Specialist));
        }

        [TestMethod]
        public void AnExpiredBonusNoLongerWidensThePockets()
        {
            StaticBonuses.Add(new StaticBonusDto { StaticBonusType = StaticBonusType.InventoryTicketUpgrade });
            Assert.AreEqual(63, Inventory.GetMaxSlots(NoscorePocketType.Main));

            StaticBonuses.Clear();

            Assert.AreEqual(3, Inventory.GetMaxSlots(NoscorePocketType.Main));
        }

        [TestMethod]
        public void AnItemThatDoesNotFitWholeIsLeftWholeInsteadOfSplit()
        {
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012, 998), 0));
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1013, 999), 0));
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1013, 999), 0));
            var item = ItemProvider.Create(1012, 5);

            var (placed, left, changed) = Inventory.AddAsMuchAsFits(item, 0);

            Assert.AreEqual((0, 5), ((int)placed, (int)left));
            Assert.AreEqual(5, item.Amount, "what did not fit stays in the item");
            Assert.AreEqual(0, changed.Count);
            Assert.AreEqual(998, Inventory.Values.Single(i => i.ItemInstance.ItemVNum == 1012).ItemInstance.Amount);
        }

        [TestMethod]
        public void AnItemThatJoinsAHeldStackCountsEverythingItPlaced()
        {
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012, 998), 0));
            var item = ItemProvider.Create(1012, 5);

            var (placed, left, _) = Inventory.AddAsMuchAsFits(item, 0);

            Assert.AreEqual((5, 0), ((int)placed, (int)left));
            Assert.AreEqual(1003, Inventory.Values.Where(i => i.ItemInstance.ItemVNum == 1012).Sum(i => i.ItemInstance.Amount));
        }

        [TestMethod]
        public void ALimitedItemDoesNotJoinAnOrdinaryStack()
        {
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012, 5), 0));
            var limited = ItemProvider.Create(1012, 3);
            limited.IsLimited = true;

            Inventory.AddItemToPocket(InventoryItemInstance.Create(limited, 0));

            var stacks = Inventory.Values.Where(i => i.ItemInstance.ItemVNum == 1012).ToList();
            Assert.AreEqual(2, stacks.Count);
            Assert.AreEqual(5, stacks.Single(i => !i.ItemInstance.IsLimited).ItemInstance.Amount);
            Assert.AreEqual(3, stacks.Single(i => i.ItemInstance.IsLimited).ItemInstance.Amount);
        }

        [TestMethod]
        public void MovingALimitedStackOntoAnOrdinaryOneSwapsThemInsteadOfMerging()
        {
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012, 5), 0), NoscorePocketType.Main, 0);
            var limited = ItemProvider.Create(1012, 3);
            limited.IsLimited = true;
            Inventory.AddItemToPocket(InventoryItemInstance.Create(limited, 0), NoscorePocketType.Main, 1);

            Inventory.TryMoveItem(NoscorePocketType.Main, 1, 3, 0, out _, out _);

            Assert.AreEqual(true, Inventory.LoadBySlotAndType(0, NoscorePocketType.Main)?.ItemInstance.IsLimited);
            Assert.AreEqual((short)3, Inventory.LoadBySlotAndType(0, NoscorePocketType.Main)?.ItemInstance.Amount);
            Assert.AreEqual(false, Inventory.LoadBySlotAndType(1, NoscorePocketType.Main)?.ItemInstance.IsLimited);
            Assert.AreEqual((short)5, Inventory.LoadBySlotAndType(1, NoscorePocketType.Main)?.ItemInstance.Amount);
        }

        [TestMethod]
        public void AnOrdinaryStacksRoomIsNotCountedForALimitedItem()
        {
            OneFreeMainSlotLeft();
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1013, 1), 0));
            var limited = ItemProvider.Create(1013, 1);
            limited.IsLimited = true;

            Assert.IsTrue(Inventory.HasRoomFor(ItemProvider.Create(1013, 1)));
            Assert.IsFalse(Inventory.HasRoomFor(limited));
        }

        [TestMethod]
        public void AnOrdinaryStacksRoomIsNotCountedForALimitedItemInATrade()
        {
            OneFreeMainSlotLeft();
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1013, 1), 0));
            var limited = ItemProvider.Create(1013, 1);
            limited.IsLimited = true;

            Assert.IsTrue(Inventory.EnoughPlace([ItemProvider.Create(1013, 1)], NoscorePocketType.Main));
            Assert.IsFalse(Inventory.EnoughPlace([limited], NoscorePocketType.Main));
        }

        [TestMethod]
        public void AnItemThatExactlyFillsAHeldStackNeedsNoFreeSlotInATrade()
        {
            OneFreeMainSlotLeft();
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1013, 998), 0));

            Assert.IsTrue(Inventory.EnoughPlace([ItemProvider.Create(1013, 1)], NoscorePocketType.Main));
            Assert.IsFalse(Inventory.EnoughPlace([ItemProvider.Create(1013, 2)], NoscorePocketType.Main));
        }

        [TestMethod]
        public void HeldStacksTakeTheirShareOfATradeBeforeFreeSlotsAreCounted()
        {
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1013, 499), 0), NoscorePocketType.Main, 0);
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1013, 500), 0), NoscorePocketType.Main, 1);
            OneFreeMainSlotLeft();
            var limited = ItemProvider.Create(1013, 1);
            limited.IsLimited = true;

            Assert.IsTrue(Inventory.EnoughPlace([ItemProvider.Create(1013, 999), limited], NoscorePocketType.Main));
            Assert.IsFalse(Inventory.EnoughPlace([ItemProvider.Create(1013, 999), ItemProvider.Create(1013, 1), limited], NoscorePocketType.Main));
        }

        [TestMethod]
        public void ALimitedAndAnOrdinaryWeaponNeedOneSlotEachInATrade()
        {
            var maxSlots = ((GameObject.Services.InventoryService.InventoryService)Inventory).GetMaxSlots(NoscorePocketType.Equipment);
            while (Inventory.CountItemInAnPocket(NoscorePocketType.Equipment) < maxSlots - 2)
            {
                Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(2, 1), 0));
            }
            var limited = ItemProvider.Create(1, 1);
            limited.IsLimited = true;

            Assert.IsTrue(Inventory.EnoughPlace([ItemProvider.Create(1, 1), limited], NoscorePocketType.Equipment));
            Assert.IsFalse(Inventory.EnoughPlace([ItemProvider.Create(1, 1), limited, ItemProvider.Create(1, 1)], NoscorePocketType.Equipment));
        }

        [TestMethod]
        public void CreatingItemShouldAddToInventory()
        {
            new Spec("Creating item should add to inventory")
                .When(AddingItemToPocket)
                .Then(ItemShouldBeInInventory)
                .Execute();
        }

        [TestMethod]
        public void TwoDifferentItemsNeedTwoFreeSlots()
        {
            new Spec("Two different items do not fit in the last free slot together")
                .Given(OneFreeMainSlotLeft)
                .Then(ThereIsRoomFor_And_, (short)1013, (short)1013)
                .And(ThereIsNoRoomFor_And_, (short)1013, (short)1012)
                .Execute();
        }

        [TestMethod]
        public void ABoxGoesIntoTheEquipmentPocket()
        {
            new Spec("A box such as a card holder goes into the equipment pocket")
                .When(AddingABox)
                .Then(TheBoxShouldBeInTheEquipmentPocket)
                .Execute();
        }

        [TestMethod]
        public void CreatingItemAndStackingShouldIncreaseAmount()
        {
            new Spec("Creating item and stacking should increase amount")
                .Given(ItemAlreadyInPocket)
                .When(AddingSameItemAgain)
                .Then(AmountShouldBeTwo)
                .Execute();
        }

        [TestMethod]
        public void CreatingItemWhenSlotIsMaxShouldCreateNewStack()
        {
            new Spec("Creating item when slot is max should create new stack")
                .Given(FullStackInPocket)
                .When(AddingOneMoreItem)
                .Then(NewStackShouldHaveOneItem)
                .Execute();
        }

        [TestMethod]
        public void CreatingItemWhenSlotFilledShouldSplit()
        {
            new Spec("Creating item when slot filled should split")
                .Given(AlmostFullStackInPocket)
                .When(AddingItemsThatOverflow)
                .Then(ShouldSplitIntoTwoStacks)
                .Execute();
        }

        [TestMethod]
        public void CreatingItemShouldFillMultipleSlots()
        {
            new Spec("Creating item should fill multiple slots")
                .Given(ThreeAlmostFullStacks)
                .When(AddingItemsToFillAll)
                .Then(AllStacksShouldBeFull)
                .Execute();
        }

        [TestMethod]
        public void CreatingMoreItemsThanInventoryPlaceShouldFail()
        {
            new Spec("Creating more items than inventory place should fail")
                .Given(ThreeAlmostFullStacks)
                .When(AddingTooManyItems)
                .Then(StacksShouldRemainUnchanged)
                .Execute();
        }

        [TestMethod]
        public void CreatingStackOnSpecificItemShouldStackCorrectly()
        {
            new Spec("Creating stack on specific item should stack correctly")
                .Given(MixedItemsInInventory)
                .When(AddingItemThatStacksOnSecond)
                .Then(SecondStackShouldIncrease)
                .Execute();
        }

        [TestMethod]
        public void CreatingDoesntStackOnWrongItem()
        {
            new Spec("Creating doesnt stack on wrong item")
                .Given(MixedItemsInInventory)
                .When(AddingDifferentItem)
                .Then(FirstStackShouldRemainUnchanged)
                .Execute();
        }

        [TestMethod]
        public void LoadingItemOnNonEmptySlotShouldReturnItem()
        {
            new Spec("Loading item on non empty slot should return item")
                .Given(ItemInSlotZero)
                .Then(LoadShouldReturnItem)
                .Execute();
        }

        [TestMethod]
        public void LoadingNonExistingItemShouldReturnNull()
        {
            new Spec("Loading non existing item should return null")
                .Given(ItemInSlotZero)
                .Then(LoadSlotOneShouldReturnNull)
                .Execute();
        }

        [TestMethod]
        public void DeletingFromTypeAndSlotShouldRemoveItem()
        {
            new Spec("Deleting from type and slot should remove item")
                .Given(TwoStacksInInventory)
                .When(DeletingFromSlotZero)
                .Then(OnlyOneItemShouldRemain)
                .Execute();
        }

        [TestMethod]
        public void DeletingByIdShouldRemoveItem()
        {
            new Spec("Deleting by id should remove item")
                .Given(TwoStacksInInventoryForDelete)
                .When(DeletingByInstanceId)
                .Then(OnlyOneItemShouldRemain)
                .Execute();
        }

        [TestMethod]
        public void MovingFullSlotShouldMoveAll()
        {
            new Spec("Moving full slot should move all")
                .Given(FullStackForMove)
                .When(MovingFullStack)
                .Then(OriginShouldBeNullDestinationShouldHaveAll)
                .Execute();
        }

        [TestMethod]
        public void MovingHalfSlotShouldSplit()
        {
            new Spec("Moving half slot should split")
                .Given(FullStackForMove)
                .When(MovingHalfStack)
                .Then(BothShouldHaveItems)
                .Execute();
        }

        [TestMethod]
        public void MovingHalfAndMergingShouldCombine()
        {
            new Spec("Moving half and merging should combine")
                .Given(FullStackForMove)
                .When(MovingHalfThenRemaining)
                .Then(AllShouldBeInDestination)
                .Execute();
        }

        [TestMethod]
        public void MovingWithOverflowShouldCapAtMax()
        {
            new Spec("Moving with overflow should cap at max")
                .Given(TwoStacksForOverflowTest)
                .When(MovingWithOverflow)
                .Then(OriginShouldHaveOverflow)
                .Execute();
        }

        [TestMethod]
        public void MovingFashionToFashionPocketShouldSucceed()
        {
            new Spec("Moving fashion to fashion pocket should succeed")
                .Given(FashionItemInEquipment)
                .When(MovingToCostumePocket)
                .Then(ItemShouldBeInCostume)
                .Execute();
        }

        [TestMethod]
        public void MovingFashionToSpecialistPocketShouldFail()
        {
            new Spec("Moving fashion to specialist pocket should fail")
                .Given(FashionItemInEquipment)
                .When(MovingFashionToSpecialist)
                .Then(MoveShouldReturnNull)
                .Execute();
        }

        [TestMethod]
        public void MovingSpecialistToFashionPocketShouldFail()
        {
            new Spec("Moving specialist to fashion pocket should fail")
                .Given(SpecialistItemInEquipment)
                .When(MovingSpecialistToCostume)
                .Then(MoveShouldReturnNull)
                .Execute();
        }

        [TestMethod]
        public void MovingSpecialistToSpecialistPocketShouldSucceed()
        {
            new Spec("Moving specialist to specialist pocket should succeed")
                .Given(SpecialistItemInEquipment)
                .When(MovingToSpecialistPocket)
                .Then(ItemShouldBeInSpecialist)
                .Execute();
        }

        [TestMethod]
        public void MovingWeaponToWearPocketShouldSucceed()
        {
            new Spec("Moving weapon to wear pocket should succeed")
                .Given(WeaponInEquipment)
                .When(MovingToWear)
                .Then(ItemShouldBeInWear)
                .Execute();
        }

        [TestMethod]
        public void SwappingWithEmptyShouldMove()
        {
            new Spec("Swapping with empty should move")
                .Given(WeaponInEquipment)
                .When(SwappingToEmptyWearSlot)
                .Then(WeaponShouldBeInWearSlotOriginEmpty)
                .Execute();
        }

        [TestMethod]
        public void SwappingWithNotEmptyShouldExchange()
        {
            new Spec("Swapping with not empty should exchange")
                .Given(TwoWeaponsInEquipment)
                .When(SwappingWeapons)
                .Then(WeaponsShouldBeExchanged)
                .Execute();
        }

        private InventoryItemInstance ItemForDelete;
        private InventoryItemInstance ItemToMove;
        private InventoryItemInstance FashionItem;
        private InventoryItemInstance SpecialistItem;
        private InventoryItemInstance WeaponItem;
        private InventoryItemInstance WeaponItem2;
        private InventoryItemInstance? OriginItem;
        private InventoryItemInstance? DestItem;
        private InventoryItemInstance? MovedItem;

        private void AddingItemToPocket()
        {
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012), 0));
        }

        private void ItemShouldBeInInventory()
        {
            var item = Inventory.Values.First();
            Assert.IsTrue((item.ItemInstance?.Amount == 1) && (item.ItemInstance.ItemVNum == 1012) &&
                (item.Type == NoscorePocketType.Main));
        }

        private void ItemAlreadyInPocket()
        {
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012), 0));
        }

        private void AddingSameItemAgain()
        {
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012), 0));
        }

        private void AmountShouldBeTwo()
        {
            var item = Inventory.Values.First();
            Assert.IsTrue((item.ItemInstance?.Amount == 2) && (item.ItemInstance.ItemVNum == 1012));
        }

        private void FullStackInPocket()
        {
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012, 999), 0));
        }

        private void AddingOneMoreItem()
        {
            AddedItems = Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012), 0));
        }

        private void NewStackShouldHaveOneItem()
        {
            Assert.IsTrue(AddedItems.NotNull()[0].ItemInstance?.Amount == 1);
        }

        private void AlmostFullStackInPocket()
        {
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012, 990), 0));
        }

        private IList<InventoryItemInstance>? AddedItems;

        private void AddingABox() =>
            AddedItems = Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(4500), 0));

        private void TheBoxShouldBeInTheEquipmentPocket()
        {
            Assert.AreEqual(1, AddedItems.NotNull().Count);
            Assert.AreEqual(NoscorePocketType.Equipment, AddedItems.NotNull()[0].Type);
            Assert.IsInstanceOfType<BoxInstance>(AddedItems.NotNull()[0].ItemInstance);
        }

        private void AddingItemsThatOverflow()
        {
            AddedItems = Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012, 29), 0));
        }

        private void ShouldSplitIntoTwoStacks()
        {
            Assert.IsTrue((AddedItems.NotNull()[0].ItemInstance?.Amount == 999) && (AddedItems.NotNull().Last().ItemInstance?.Amount == 20));
        }

        private void ThreeAlmostFullStacks()
        {
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012, 990), 0), NoscorePocketType.Main, 0);
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012, 990), 0), NoscorePocketType.Main, 1);
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012, 990), 0), NoscorePocketType.Main, 2);
        }

        private void AddingItemsToFillAll()
        {
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012, 27), 0));
        }

        private void AllStacksShouldBeFull()
        {
            var items = Inventory.Values.ToList();
            Assert.IsTrue(items.All(item => item.ItemInstance.Amount == 999) && (items.Count == 3));
        }

        private void AddingTooManyItems()
        {
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012, 99), 0));
        }

        private void StacksShouldRemainUnchanged()
        {
            Assert.IsTrue(Inventory.Values.All(item => item.ItemInstance?.Amount == 990));
        }

        private void MixedItemsInInventory()
        {
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012, 990), 0));
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1013, 990), 0));
        }

        private void AddingItemThatStacksOnSecond()
        {
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1013), 0));
        }

        private void SecondStackShouldIncrease()
        {
            Assert.IsTrue(Inventory.Values.First(item => item.Slot == 1).ItemInstance.Amount == 991);
        }

        private void AddingDifferentItem()
        {
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1013, 19), 0));
        }

        private void FirstStackShouldRemainUnchanged()
        {
            Assert.IsTrue(Inventory.Values.First(item => item.Slot == 0).ItemInstance?.Amount == 990);
        }

        private void ItemInSlotZero()
        {
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012, 990), 0));
        }

        private void LoadShouldReturnItem()
        {
            var item = Inventory.LoadBySlotAndType(0, NoscorePocketType.Main).NotNull();
            Assert.IsTrue((item.ItemInstance?.ItemVNum == 1012) && (item.ItemInstance?.Amount == 990));
        }

        private void LoadSlotOneShouldReturnNull()
        {
            var item = Inventory.LoadBySlotAndType(1, NoscorePocketType.Main);
            Assert.IsNull(item);
        }

        private void TwoStacksInInventory()
        {
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012, 990), 0));
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012, 990), 0));
        }

        private void DeletingFromSlotZero()
        {
            Inventory.DeleteFromTypeAndSlot(NoscorePocketType.Main, 0);
        }

        private void OnlyOneItemShouldRemain()
        {
            Assert.IsTrue(Inventory.Count == 1);
        }

        private void TwoStacksInInventoryForDelete()
        {
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012, 990), 0));
            var items = Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012, 990), 0)).NotNull();
            ItemForDelete = items[0];
        }

        private void DeletingByInstanceId()
        {
            Inventory.DeleteById(ItemForDelete.ItemInstanceId);
        }

        private void FullStackForMove()
        {
            var items = Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012, 999), 0)).NotNull();
            ItemToMove = items[0];
        }

        private void MovingFullStack()
        {
            Inventory.TryMoveItem(ItemToMove.Type, ItemToMove.Slot, 999, 1, out OriginItem, out DestItem);
        }

        private void OriginShouldBeNullDestinationShouldHaveAll()
        {
            Assert.IsTrue(OriginItem == null);
            Assert.IsTrue((DestItem?.ItemInstance?.Amount == 999) && (DestItem.Slot == 1));
        }

        private void MovingHalfStack()
        {
            Inventory.TryMoveItem(ItemToMove.Type, ItemToMove.Slot, 499, 1, out OriginItem, out DestItem);
        }

        private void BothShouldHaveItems()
        {
            Assert.IsTrue((OriginItem?.ItemInstance?.Amount == 500) && (OriginItem.Slot == 0));
            Assert.IsTrue((DestItem?.ItemInstance?.Amount == 499) && (DestItem.Slot == 1));
        }

        private void MovingHalfThenRemaining()
        {
            Inventory.TryMoveItem(ItemToMove.Type, ItemToMove.Slot, 499, 1, out _, out _);
            Inventory.TryMoveItem(ItemToMove.Type, 0, 500, 1, out OriginItem, out DestItem);
        }

        private void AllShouldBeInDestination()
        {
            Assert.IsTrue(OriginItem == null);
            Assert.IsTrue((DestItem?.ItemInstance?.Amount == 999) && (DestItem.Slot == 1));
        }

        private void TwoStacksForOverflowTest()
        {
            var items = Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012, 999), 0)).NotNull();
            ItemToMove = items[0];
            Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012, 500), 0));
        }

        private void MovingWithOverflow()
        {
            Inventory.TryMoveItem(ItemToMove.Type, ItemToMove.Slot, 600, 1, out OriginItem, out DestItem);
        }

        private void OriginShouldHaveOverflow()
        {
            Assert.IsTrue((OriginItem?.ItemInstance?.Amount == 500) && (OriginItem.Slot == 0));
            Assert.IsTrue((DestItem?.ItemInstance?.Amount == 999) && (DestItem.Slot == 1));
        }

        private void FashionItemInEquipment()
        {
            var items = Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(924), 0)).NotNull();
            FashionItem = items[0];
        }

        private void MovingToCostumePocket()
        {
            MovedItem = Inventory.MoveInPocket(FashionItem.Slot, FashionItem.Type, NoscorePocketType.Costume);
        }

        private void ItemShouldBeInCostume()
        {
            Assert.IsTrue(MovedItem?.Type == NoscorePocketType.Costume);
        }

        private void MovingFashionToSpecialist()
        {
            MovedItem = Inventory.MoveInPocket(FashionItem.Slot, FashionItem.Type, NoscorePocketType.Specialist);
        }

        private void MoveShouldReturnNull()
        {
            Assert.IsNull(MovedItem);
        }

        private void SpecialistItemInEquipment()
        {
            var items = Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(912), 0)).NotNull();
            SpecialistItem = items[0];
        }

        private void MovingSpecialistToCostume()
        {
            MovedItem = Inventory.MoveInPocket(SpecialistItem.Slot, SpecialistItem.Type, NoscorePocketType.Costume);
        }

        private void MovingToSpecialistPocket()
        {
            MovedItem = Inventory.MoveInPocket(SpecialistItem.Slot, SpecialistItem.Type, NoscorePocketType.Specialist);
        }

        private void ItemShouldBeInSpecialist()
        {
            Assert.IsTrue(MovedItem?.Type == NoscorePocketType.Specialist);
        }

        private void WeaponInEquipment()
        {
            var items = Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1), 0)).NotNull();
            WeaponItem = items[0];
        }

        private void MovingToWear()
        {
            MovedItem = Inventory.MoveInPocket(WeaponItem.Slot, WeaponItem.Type, NoscorePocketType.Wear);
        }

        private void ItemShouldBeInWear()
        {
            Assert.IsTrue(MovedItem?.Type == NoscorePocketType.Wear);
        }

        private void SwappingToEmptyWearSlot()
        {
            MovedItem = Inventory.MoveInPocket(WeaponItem.Slot, WeaponItem.Type, NoscorePocketType.Wear,
                (short)EquipmentType.MainWeapon, true);
        }

        private void WeaponShouldBeInWearSlotOriginEmpty()
        {
            Assert.IsTrue((MovedItem?.Type == NoscorePocketType.Wear) &&
                (Inventory.LoadBySlotAndType(0, NoscorePocketType.Equipment) == null));
        }

        private void TwoWeaponsInEquipment()
        {
            var items = Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(2), 0)).NotNull();
            WeaponItem = items[0];
            var items2 = Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1), 0)).NotNull();
            WeaponItem2 = items2[0];
        }

        private void SwappingWeapons()
        {
            MovedItem = Inventory.MoveInPocket(WeaponItem.Slot, WeaponItem.Type, NoscorePocketType.Wear,
                (short)EquipmentType.MainWeapon, true);
            MovedItem = Inventory.MoveInPocket(WeaponItem2.Slot, WeaponItem2.Type, NoscorePocketType.Wear,
                (short)EquipmentType.MainWeapon, true);
        }

        private void WeaponsShouldBeExchanged()
        {
            Assert.IsTrue((WeaponItem?.Type == NoscorePocketType.Equipment) && (WeaponItem.Slot == 1) &&
                (MovedItem?.Type == NoscorePocketType.Wear) &&
                (MovedItem.Slot == (short)EquipmentType.MainWeapon));
        }

        private void OneFreeMainSlotLeft()
        {
            var maxSlots = ((GameObject.Services.InventoryService.InventoryService)Inventory).GetMaxSlots(NoscorePocketType.Main);
            while (Inventory.CountItemInAnPocket(NoscorePocketType.Main) < maxSlots - 1)
            {
                Inventory.AddItemToPocket(InventoryItemInstance.Create(ItemProvider.Create(1012, 999), 0));
            }
        }

        private void ThereIsRoomFor_And_(short first, short second) =>
            Assert.IsTrue(Inventory.HasRoomFor([ItemProvider.Create(first, 1), ItemProvider.Create(second, 1)]));

        private void ThereIsNoRoomFor_And_(short first, short second) =>
            Assert.IsFalse(Inventory.HasRoomFor([ItemProvider.Create(first, 1), ItemProvider.Create(second, 1)]));
    }
}
