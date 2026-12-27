//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.RarityPointService;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging.Abstractions;
using SpecLight;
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
        private GameObject.Services.InventoryService.Inventory Items { get; set; } = new();
        private IInventoryService Service { get; set; }

        private IInventoryMoveService Moves { get; set; }
        private InventoryHolder Holder => new(Items, StaticBonuses);
        private readonly List<StaticBonusDto> StaticBonuses = new();

        [TestInitialize]
        public void Setup()
        {
            var items = new List<ItemDto>
            {
                new Item {Type = NoscorePocketType.Main, VNum = 1012},
                new Item {Type = NoscorePocketType.Main, VNum = 1013},
                new Item {Type = NoscorePocketType.Main, VNum = 9833, IsRaidItem = true},
                new Item {Type = NoscorePocketType.Equipment, VNum = 1, ItemType = ItemType.Weapon},
                new Item {Type = NoscorePocketType.Equipment, VNum = 2, ItemType = ItemType.Weapon},
                new Item {Type = NoscorePocketType.Equipment, VNum = 912, ItemType = ItemType.Specialist},
                new Item {Type = NoscorePocketType.Equipment, VNum = 924, ItemType = ItemType.Fashion},
                new Item {Type = NoscorePocketType.Equipment, VNum = 4500, ItemType = ItemType.Box, ItemSubType = 2}
            };
            ItemProvider = new GameObject.Services.ItemGenerationService.ItemGenerationService(new ItemCatalog(items), NullLoggerFactory.Instance, TestLocalizers.Log, new RarityPointService(), new NosCore.GameObject.Services.BattleService.RandomProvider(), [], Mock.Of<GameObject.Services.ShellOptionService.IChampionOptionService>());
            var configuration = Options.Create(new WorldConfiguration { Database = new(), BackpackSize = 3, MaxItemAmount = 999 });
            Service = new GameObject.Services.InventoryService.InventoryService(configuration,
                NullLogger<NosCore.GameObject.Services.InventoryService.InventoryService>.Instance, TestLocalizers.Log);
            Moves = new InventoryMoveService(Service, configuration, NullLogger<InventoryMoveService>.Instance, TestLocalizers.Log);
        }

        [TestMethod]
        public void ABackpackBonusWidensTheMainPocketsAsSoonAsItIsHeld()
        {
            StaticBonuses.Add(new StaticBonusDto { StaticBonusType = StaticBonusType.BackPack });

            Assert.AreEqual((15, 15, 51), (Service.GetMaxSlots(Holder, NoscorePocketType.Main),
                Service.GetMaxSlots(Holder, NoscorePocketType.Equipment), Service.GetMaxSlots(Holder, NoscorePocketType.Etc)));
            Assert.AreEqual(45, Service.GetMaxSlots(Holder, NoscorePocketType.Specialist));
        }

        [TestMethod]
        public void TheRaidInventoryTicketAddsFourteenSlotsToTheRaidInventoryOnly()
        {
            Assert.AreEqual((49, 39), (Service.GetMaxSlots(Holder, NoscorePocketType.Raid), Service.GetMaxSlots(Holder, NoscorePocketType.Etc)));

            StaticBonuses.Add(new StaticBonusDto { StaticBonusType = StaticBonusType.RaidInventoryUpgrade });

            Assert.AreEqual((63, 39), (Service.GetMaxSlots(Holder, NoscorePocketType.Raid), Service.GetMaxSlots(Holder, NoscorePocketType.Etc)));
        }

        [TestMethod]
        public void ARaidItemGoesToTheRaidInventoryAndStacksThere()
        {
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(9833, 1), 0), NoscorePocketType.Main);

            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(9833, 2), 0));
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(9833, 3), 0));

            Assert.AreEqual((short)1, Holder.Inventory.LoadBySlotAndType(0, NoscorePocketType.Main)?.ItemInstance.Amount);
            Assert.AreEqual((short)5, Holder.Inventory.LoadBySlotAndType(0, NoscorePocketType.Raid)?.ItemInstance.Amount);
        }

        [TestMethod]
        public void AFullMainBagLeavesRoomForRaidItems()
        {
            for (var i = 0; i < 3; i++)
            {
                Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1013, 999), 0));
            }

            Assert.IsTrue(Service.HasRoomFor(Holder, ItemProvider.Create(9833, 1)));
            Assert.IsFalse(Service.HasRoomFor(Holder, ItemProvider.Create(1012, 1)));
        }

        [TestMethod]
        public void AnExpiredBonusNoLongerWidensThePockets()
        {
            StaticBonuses.Add(new StaticBonusDto { StaticBonusType = StaticBonusType.InventoryTicketUpgrade });
            Assert.AreEqual(63, Service.GetMaxSlots(Holder, NoscorePocketType.Main));

            StaticBonuses.Clear();

            Assert.AreEqual(3, Service.GetMaxSlots(Holder, NoscorePocketType.Main));
        }

        [TestMethod]
        public void AnItemThatDoesNotFitWholeIsLeftWholeInsteadOfSplit()
        {
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012, 998), 0));
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1013, 999), 0));
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1013, 999), 0));
            var item = ItemProvider.Create(1012, 5);

            var (placed, left, changed) = Service.AddAsMuchAsFits(Holder, item, 0);

            Assert.AreEqual((0, 5), ((int)placed, (int)left));
            Assert.AreEqual(5, item.Amount, "what did not fit stays in the item");
            Assert.AreEqual(0, changed.Count);
            Assert.AreEqual(998, Items.Values.Single(i => i.ItemInstance.ItemVNum == 1012).ItemInstance.Amount);
        }

        [TestMethod]
        public void AnItemThatJoinsAHeldStackCountsEverythingItPlaced()
        {
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012, 998), 0));
            var item = ItemProvider.Create(1012, 5);

            var (placed, left, _) = Service.AddAsMuchAsFits(Holder, item, 0);

            Assert.AreEqual((5, 0), ((int)placed, (int)left));
            Assert.AreEqual(1003, Items.Values.Where(i => i.ItemInstance.ItemVNum == 1012).Sum(i => i.ItemInstance.Amount));
        }

        [TestMethod]
        public void ALimitedItemDoesNotJoinAnOrdinaryStack()
        {
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012, 5), 0));
            var limited = ItemProvider.Create(1012, 3);
            limited.IsLimited = true;

            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(limited, 0));

            var stacks = Items.Values.Where(i => i.ItemInstance.ItemVNum == 1012).ToList();
            Assert.AreEqual(2, stacks.Count);
            Assert.AreEqual(5, stacks.Single(i => !i.ItemInstance.IsLimited).ItemInstance.Amount);
            Assert.AreEqual(3, stacks.Single(i => i.ItemInstance.IsLimited).ItemInstance.Amount);
        }

        [TestMethod]
        public void MovingALimitedStackOntoAnOrdinaryOneSwapsThemInsteadOfMerging()
        {
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012, 5), 0), NoscorePocketType.Main, 0);
            var limited = ItemProvider.Create(1012, 3);
            limited.IsLimited = true;
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(limited, 0), NoscorePocketType.Main, 1);

            Moves.TryMoveItem(Holder, NoscorePocketType.Main, 1, 3, 0, out _, out _);

            Assert.AreEqual(true, Items.LoadBySlotAndType(0, NoscorePocketType.Main)?.ItemInstance.IsLimited);
            Assert.AreEqual((short)3, Items.LoadBySlotAndType(0, NoscorePocketType.Main)?.ItemInstance.Amount);
            Assert.AreEqual(false, Items.LoadBySlotAndType(1, NoscorePocketType.Main)?.ItemInstance.IsLimited);
            Assert.AreEqual((short)5, Items.LoadBySlotAndType(1, NoscorePocketType.Main)?.ItemInstance.Amount);
        }

        [TestMethod]
        public void AnOrdinaryStacksRoomIsNotCountedForALimitedItem()
        {
            OneFreeMainSlotLeft();
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1013, 1), 0));
            var limited = ItemProvider.Create(1013, 1);
            limited.IsLimited = true;

            Assert.IsTrue(Service.HasRoomFor(Holder, ItemProvider.Create(1013, 1)));
            Assert.IsFalse(Service.HasRoomFor(Holder, limited));
        }

        [TestMethod]
        public void AnOrdinaryStacksRoomIsNotCountedForALimitedItemInATrade()
        {
            OneFreeMainSlotLeft();
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1013, 1), 0));
            var limited = ItemProvider.Create(1013, 1);
            limited.IsLimited = true;

            Assert.IsTrue(Service.HasRoomFor(Holder, [ItemProvider.Create(1013, 1)]));
            Assert.IsFalse(Service.HasRoomFor(Holder, [limited]));
        }

        [TestMethod]
        public void AnItemThatExactlyFillsAHeldStackNeedsNoFreeSlotInATrade()
        {
            OneFreeMainSlotLeft();
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1013, 998), 0));

            Assert.IsTrue(Service.HasRoomFor(Holder, [ItemProvider.Create(1013, 1)]));
            Assert.IsFalse(Service.HasRoomFor(Holder, [ItemProvider.Create(1013, 2)]));
        }

        [TestMethod]
        public void AHeldStackStillTakesAnItemWhenTheBagHoldsMoreThanItsSlots()
        {
            OneFreeMainSlotLeft();
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1013, 998), 0));
            var beyond = InventoryItemInstance.Create(ItemProvider.Create(1012, 999), 0);
            beyond.Type = NoscorePocketType.Main;
            beyond.Slot = (short)Service.GetMaxSlots(Holder, NoscorePocketType.Main);
            Items.TryAdd(beyond.ItemInstanceId, beyond);

            Assert.IsTrue(Service.HasRoomFor(Holder, ItemProvider.Create(1013, 1)));
            Assert.IsFalse(Service.HasRoomFor(Holder, ItemProvider.Create(1013, 2)));
        }

        [TestMethod]
        public void AFreeSlotCountsWhileItemsLieBeyondThePocketsEnd()
        {
            for (short i = 0; i < 3; i++)
            {
                var beyond = InventoryItemInstance.Create(ItemProvider.Create(1012, 999), 0);
                beyond.Type = NoscorePocketType.Main;
                beyond.Slot = (short)(Service.GetMaxSlots(Holder, NoscorePocketType.Main) + i);
                Items.TryAdd(beyond.ItemInstanceId, beyond);
            }

            Assert.IsTrue(Service.HasRoomFor(Holder, ItemProvider.Create(1013, 1)));
        }

        [TestMethod]
        public void HeldStacksTakeTheirShareOfATradeBeforeFreeSlotsAreCounted()
        {
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1013, 499), 0), NoscorePocketType.Main, 0);
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1013, 500), 0), NoscorePocketType.Main, 1);
            OneFreeMainSlotLeft();
            var limited = ItemProvider.Create(1013, 1);
            limited.IsLimited = true;

            Assert.IsTrue(Service.HasRoomFor(Holder, [ItemProvider.Create(1013, 999), limited]));
            Assert.IsFalse(Service.HasRoomFor(Holder, [ItemProvider.Create(1013, 999), ItemProvider.Create(1013, 1), limited]));
        }

        [TestMethod]
        public void ALimitedAndAnOrdinaryWeaponNeedOneSlotEachInATrade()
        {
            var maxSlots = Service.GetMaxSlots(Holder, NoscorePocketType.Equipment);
            while (Items.CountItemInAnPocket(NoscorePocketType.Equipment) < maxSlots - 2)
            {
                Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(2, 1), 0));
            }
            var limited = ItemProvider.Create(1, 1);
            limited.IsLimited = true;

            Assert.IsTrue(Service.HasRoomFor(Holder, [ItemProvider.Create(1, 1), limited]));
            Assert.IsFalse(Service.HasRoomFor(Holder, [ItemProvider.Create(1, 1), limited, ItemProvider.Create(1, 1)]));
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
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012), 0));
        }

        private void ItemShouldBeInInventory()
        {
            var item = Items.Values.First();
            Assert.IsTrue((item.ItemInstance?.Amount == 1) && (item.ItemInstance.ItemVNum == 1012) &&
                (item.Type == NoscorePocketType.Main));
        }

        private void ItemAlreadyInPocket()
        {
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012), 0));
        }

        private void AddingSameItemAgain()
        {
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012), 0));
        }

        private void AmountShouldBeTwo()
        {
            var item = Items.Values.First();
            Assert.IsTrue((item.ItemInstance?.Amount == 2) && (item.ItemInstance.ItemVNum == 1012));
        }

        private void FullStackInPocket()
        {
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012, 999), 0));
        }

        private void AddingOneMoreItem()
        {
            AddedItems = Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012), 0));
        }

        private void NewStackShouldHaveOneItem()
        {
            Assert.IsTrue(AddedItems.NotNull()[0].ItemInstance?.Amount == 1);
        }

        private void AlmostFullStackInPocket()
        {
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012, 990), 0));
        }

        private IList<InventoryItemInstance>? AddedItems;

        private void AddingABox() =>
            AddedItems = Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(4500), 0));

        private void TheBoxShouldBeInTheEquipmentPocket()
        {
            Assert.AreEqual(1, AddedItems.NotNull().Count);
            Assert.AreEqual(NoscorePocketType.Equipment, AddedItems.NotNull()[0].Type);
            Assert.IsInstanceOfType<BoxInstance>(AddedItems.NotNull()[0].ItemInstance);
        }

        private void AddingItemsThatOverflow()
        {
            AddedItems = Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012, 29), 0));
        }

        private void ShouldSplitIntoTwoStacks()
        {
            Assert.IsTrue((AddedItems.NotNull()[0].ItemInstance?.Amount == 999) && (AddedItems.NotNull().Last().ItemInstance?.Amount == 20));
        }

        private void ThreeAlmostFullStacks()
        {
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012, 990), 0), NoscorePocketType.Main, 0);
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012, 990), 0), NoscorePocketType.Main, 1);
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012, 990), 0), NoscorePocketType.Main, 2);
        }

        private void AddingItemsToFillAll()
        {
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012, 27), 0));
        }

        private void AllStacksShouldBeFull()
        {
            var items = Items.Values.ToList();
            Assert.IsTrue(items.All(item => item.ItemInstance.Amount == 999) && (items.Count == 3));
        }

        private void AddingTooManyItems()
        {
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012, 99), 0));
        }

        private void StacksShouldRemainUnchanged()
        {
            Assert.IsTrue(Items.Values.All(item => item.ItemInstance?.Amount == 990));
        }

        private void MixedItemsInInventory()
        {
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012, 990), 0));
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1013, 990), 0));
        }

        private void AddingItemThatStacksOnSecond()
        {
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1013), 0));
        }

        private void SecondStackShouldIncrease()
        {
            Assert.IsTrue(Items.Values.First(item => item.Slot == 1).ItemInstance.Amount == 991);
        }

        private void AddingDifferentItem()
        {
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1013, 19), 0));
        }

        private void FirstStackShouldRemainUnchanged()
        {
            Assert.IsTrue(Items.Values.First(item => item.Slot == 0).ItemInstance?.Amount == 990);
        }

        private void ItemInSlotZero()
        {
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012, 990), 0));
        }

        private void LoadShouldReturnItem()
        {
            var item = Items.LoadBySlotAndType(0, NoscorePocketType.Main).NotNull();
            Assert.IsTrue((item.ItemInstance?.ItemVNum == 1012) && (item.ItemInstance?.Amount == 990));
        }

        private void LoadSlotOneShouldReturnNull()
        {
            var item = Items.LoadBySlotAndType(1, NoscorePocketType.Main);
            Assert.IsNull(item);
        }

        private void TwoStacksInInventory()
        {
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012, 990), 0));
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012, 990), 0));
        }

        private void DeletingFromSlotZero()
        {
            Service.DeleteFromTypeAndSlot(Holder, NoscorePocketType.Main, 0);
        }

        private void OnlyOneItemShouldRemain()
        {
            Assert.IsTrue(Items.Count == 1);
        }

        private void TwoStacksInInventoryForDelete()
        {
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012, 990), 0));
            var items = Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012, 990), 0)).NotNull();
            ItemForDelete = items[0];
        }

        private void DeletingByInstanceId()
        {
            Items.DeleteById(ItemForDelete.ItemInstanceId);
        }

        private void FullStackForMove()
        {
            var items = Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012, 999), 0)).NotNull();
            ItemToMove = items[0];
        }

        private void MovingFullStack()
        {
            Moves.TryMoveItem(Holder, ItemToMove.Type, ItemToMove.Slot, 999, 1, out OriginItem, out DestItem);
        }

        private void OriginShouldBeNullDestinationShouldHaveAll()
        {
            Assert.IsTrue(OriginItem == null);
            Assert.IsTrue((DestItem?.ItemInstance?.Amount == 999) && (DestItem.Slot == 1));
        }

        private void MovingHalfStack()
        {
            Moves.TryMoveItem(Holder, ItemToMove.Type, ItemToMove.Slot, 499, 1, out OriginItem, out DestItem);
        }

        private void BothShouldHaveItems()
        {
            Assert.IsTrue((OriginItem?.ItemInstance?.Amount == 500) && (OriginItem.Slot == 0));
            Assert.IsTrue((DestItem?.ItemInstance?.Amount == 499) && (DestItem.Slot == 1));
        }

        private void MovingHalfThenRemaining()
        {
            Moves.TryMoveItem(Holder, ItemToMove.Type, ItemToMove.Slot, 499, 1, out _, out _);
            Moves.TryMoveItem(Holder, ItemToMove.Type, 0, 500, 1, out OriginItem, out DestItem);
        }

        private void AllShouldBeInDestination()
        {
            Assert.IsTrue(OriginItem == null);
            Assert.IsTrue((DestItem?.ItemInstance?.Amount == 999) && (DestItem.Slot == 1));
        }

        private void TwoStacksForOverflowTest()
        {
            var items = Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012, 999), 0)).NotNull();
            ItemToMove = items[0];
            Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012, 500), 0));
        }

        private void MovingWithOverflow()
        {
            Moves.TryMoveItem(Holder, ItemToMove.Type, ItemToMove.Slot, 600, 1, out OriginItem, out DestItem);
        }

        private void OriginShouldHaveOverflow()
        {
            Assert.IsTrue((OriginItem?.ItemInstance?.Amount == 500) && (OriginItem.Slot == 0));
            Assert.IsTrue((DestItem?.ItemInstance?.Amount == 999) && (DestItem.Slot == 1));
        }

        private void FashionItemInEquipment()
        {
            var items = Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(924), 0)).NotNull();
            FashionItem = items[0];
        }

        private void MovingToCostumePocket()
        {
            MovedItem = Moves.MoveInPocket(Holder, FashionItem.Slot, FashionItem.Type, NoscorePocketType.Costume);
        }

        private void ItemShouldBeInCostume()
        {
            Assert.IsTrue(MovedItem?.Type == NoscorePocketType.Costume);
        }

        private void MovingFashionToSpecialist()
        {
            MovedItem = Moves.MoveInPocket(Holder, FashionItem.Slot, FashionItem.Type, NoscorePocketType.Specialist);
        }

        private void MoveShouldReturnNull()
        {
            Assert.IsNull(MovedItem);
        }

        private void SpecialistItemInEquipment()
        {
            var items = Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(912), 0)).NotNull();
            SpecialistItem = items[0];
        }

        private void MovingSpecialistToCostume()
        {
            MovedItem = Moves.MoveInPocket(Holder, SpecialistItem.Slot, SpecialistItem.Type, NoscorePocketType.Costume);
        }

        private void MovingToSpecialistPocket()
        {
            MovedItem = Moves.MoveInPocket(Holder, SpecialistItem.Slot, SpecialistItem.Type, NoscorePocketType.Specialist);
        }

        private void ItemShouldBeInSpecialist()
        {
            Assert.IsTrue(MovedItem?.Type == NoscorePocketType.Specialist);
        }

        private void WeaponInEquipment()
        {
            var items = Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1), 0)).NotNull();
            WeaponItem = items[0];
        }

        private void MovingToWear()
        {
            MovedItem = Moves.MoveInPocket(Holder, WeaponItem.Slot, WeaponItem.Type, NoscorePocketType.Wear);
        }

        private void ItemShouldBeInWear()
        {
            Assert.IsTrue(MovedItem?.Type == NoscorePocketType.Wear);
        }

        private void SwappingToEmptyWearSlot()
        {
            MovedItem = Moves.MoveInPocket(Holder, WeaponItem.Slot, WeaponItem.Type, NoscorePocketType.Wear,
                (short)EquipmentType.MainWeapon, true);
        }

        private void WeaponShouldBeInWearSlotOriginEmpty()
        {
            Assert.IsTrue((MovedItem?.Type == NoscorePocketType.Wear) &&
                (Items.LoadBySlotAndType(0, NoscorePocketType.Equipment) == null));
        }

        private void TwoWeaponsInEquipment()
        {
            var items = Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(2), 0)).NotNull();
            WeaponItem = items[0];
            var items2 = Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1), 0)).NotNull();
            WeaponItem2 = items2[0];
        }

        private void SwappingWeapons()
        {
            MovedItem = Moves.MoveInPocket(Holder, WeaponItem.Slot, WeaponItem.Type, NoscorePocketType.Wear,
                (short)EquipmentType.MainWeapon, true);
            MovedItem = Moves.MoveInPocket(Holder, WeaponItem2.Slot, WeaponItem2.Type, NoscorePocketType.Wear,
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
            var maxSlots = Service.GetMaxSlots(Holder, NoscorePocketType.Main);
            while (Items.CountItemInAnPocket(NoscorePocketType.Main) < maxSlots - 1)
            {
                Service.AddItemToPocket(Holder, InventoryItemInstance.Create(ItemProvider.Create(1012, 999), 0));
            }
        }

        private void ThereIsRoomFor_And_(short first, short second) =>
            Assert.IsTrue(Service.HasRoomFor(Holder, [ItemProvider.Create(first, 1), ItemProvider.Create(second, 1)]));

        private void ThereIsNoRoomFor_And_(short first, short second) =>
            Assert.IsFalse(Service.HasRoomFor(Holder, [ItemProvider.Create(first, 1), ItemProvider.Create(second, 1)]));
    }
}
