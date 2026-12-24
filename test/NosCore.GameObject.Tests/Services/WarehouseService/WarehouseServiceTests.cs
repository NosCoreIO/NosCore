//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.FamilyUpgradeService;
using NosCore.Database.Mapping;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Miniland;
using NosCore.Database;
using NosCore.GameObject.Services.WarehouseService;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging.Abstractions;
using SpecLight;
using NosCore.GameObject.Services.ItemGenerationService;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.WarehouseService
{
    [TestClass]
    public class WarehouseServiceTests
    {
        private TestWorld World;
        private IWarehouseService Service;
        private IDao<WarehouseItemDto, Guid> WarehouseItemDao;
        private IDao<WarehouseDto, Guid> WarehouseDao;
        private IDao<IItemInstanceDto?, Guid> ItemInstanceDao;
        private IDao<CharacterDto, long> CharacterDao;
        private long OwnerId;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();

            var optionsBuilder = new DbContextOptionsBuilder<NosCoreContext>().UseInMemoryDatabase(
                Guid.NewGuid().ToString()).ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning));
            NosCoreContext ContextBuilder() => new NosCoreContext(optionsBuilder.Options);

            WarehouseItemDao = new Dao<Database.Entities.WarehouseItem, WarehouseItemDto, Guid>(NullLogger<Dao<Database.Entities.WarehouseItem, WarehouseItemDto, Guid>>.Instance, TestLocalizers.DaoLog, ContextBuilder, EntityMapper.Instance);
            WarehouseDao = new Dao<Database.Entities.Warehouse, WarehouseDto, Guid>(NullLogger<Dao<Database.Entities.Warehouse, WarehouseDto, Guid>>.Instance, TestLocalizers.DaoLog, ContextBuilder, EntityMapper.Instance);
            ItemInstanceDao = new Dao<Database.Entities.ItemInstance, IItemInstanceDto?, Guid>(NullLogger<Dao<Database.Entities.ItemInstance, IItemInstanceDto?, Guid>>.Instance, TestLocalizers.DaoLog, ContextBuilder, EntityMapper.Instance);

            CharacterDao = new Dao<Database.Entities.Character, CharacterDto, long>(NullLogger<Dao<Database.Entities.Character, CharacterDto, long>>.Instance, TestLocalizers.DaoLog, ContextBuilder, EntityMapper.Instance);

            Service = new GameObject.Services.WarehouseService.WarehouseService(
                WarehouseItemDao,
                WarehouseDao,
                ItemInstanceDao,
                CharacterDao,
                new DaoTransactionScope(ContextBuilder),
                new ItemCatalog(World.ItemList), new FamilyUpgradeService());

            var session = await World.CreateSessionAsync();
            OwnerId = session.Character.CharacterId;
            await CharacterAsync(OwnerId, session.Account.AccountId);
        }

        [TestMethod]
        public void GetMaxSlotsShouldReturnCorrectValue()
        {
            new Spec("Get max slots should return correct value")
                .Then(PersonalWarehouseShouldHave68Slots)
                .And(FamilyWarehouseShouldHave49Slots)
                .Execute();
        }

        [TestMethod]
        public async Task DepositingItemShouldSucceed()
        {
            await new Spec("Depositing item should succeed")
                .WhenAsync(DepositingItem)
                .ThenAsync(ItemShouldBeInWarehouse)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DepositingToOccupiedSlotShouldFail()
        {
            await new Spec("Depositing to occupied slot should fail")
                .GivenAsync(SlotIsOccupied)
                .WhenAsync(DepositingToSameSlot)
                .Then(DepositShouldFail)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WithdrawingItemShouldSucceed()
        {
            await new Spec("Withdrawing item should succeed")
                .GivenAsync(ItemIsInWarehouse)
                .WhenAsync(WithdrawingItem)
                .Then(WithdrawShouldSucceed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WithdrawingNonExistentItemShouldFail()
        {
            await new Spec("Withdrawing non-existent item should fail")
                .WhenAsync(WithdrawingNonExistentItem)
                .Then(WithdrawShouldFail)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MovingItemShouldSucceed()
        {
            await new Spec("Moving item should succeed")
                .GivenAsync(ItemIsInWarehouse)
                .WhenAsync(MovingItemToNewSlot)
                .Then(MoveShouldSucceed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MovingItemToSameSlotShouldFail()
        {
            await new Spec("Moving item to same slot should fail")
                .GivenAsync(ItemIsInWarehouse)
                .WhenAsync(MovingItemToSameSlot)
                .Then(MoveShouldFail)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GetFreeSlotShouldReturnAvailableSlot()
        {
            await new Spec("Get free slot should return available slot")
                .ThenAsync(FreeSlotShouldBeAvailable)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemInstanceThatIsAlreadySavedIsStoredAsItIs()
        {
            var saved = (await ItemInstanceDao.TryInsertOrUpdateAsync(
                new ItemInstanceDto { Id = Guid.NewGuid(), ItemVNum = 1012, Amount = 3 })).NotNull();

            Assert.IsTrue(await Service.DepositItemAsync(1, WarehouseType.FamilyWareHouse,
                new ItemInstanceDto { Id = saved.Id, ItemVNum = 1012, Amount = 3 }, 4));

            var link = (await Service.GetItemsAsync(null, 1, WarehouseType.FamilyWareHouse, null)).Single();
            Assert.AreEqual(saved.Id, link.ItemInstance.Id);
            Assert.AreEqual((await Service.GetWarehouseItemsAsync(1, WarehouseType.FamilyWareHouse)).Single().Id,
                link.WarehouseItemId);
        }

        [TestMethod]
        public async Task TheMinilandWarehouseIsSharedByAnAccountsCharactersOnOneServer()
        {
            await CharacterAsync(101, account: 7);
            await CharacterAsync(102, account: 7);
            await CharacterAsync(103, account: 8);
            await CharacterAsync(104, account: 7, server: 1);

            Assert.IsTrue(await Service.DepositItemAsync(101, WarehouseType.Warehouse, Stack(5), 3));

            Assert.AreEqual("3x5", await StoredAsync(102));
            Assert.AreEqual("", await StoredAsync(103));
            Assert.AreEqual("", await StoredAsync(104));
            Assert.IsFalse(await Service.DepositItemAsync(102, WarehouseType.Warehouse, Stack(1), 3));
        }

        [TestMethod]
        public async Task ThePartnerBackpackStaysTheCharactersOwn()
        {
            await CharacterAsync(101, account: 7);
            await CharacterAsync(102, account: 7);

            Assert.IsTrue(await Service.DepositItemAsync(101, WarehouseType.PetWarehouse, Stack(5), 3));

            Assert.AreEqual(0, (await Service.GetItemsAsync(null, 102, WarehouseType.PetWarehouse, null)).Count);
        }

        [TestMethod]
        public async Task WhatEachCharacterStoredForItselfMovesToTheSharedWarehouse()
        {
            await CharacterAsync(101, account: 7);
            await CharacterAsync(102, account: 7);
            await OwnWarehouseAsync(101, (0, 5));
            await OwnWarehouseAsync(102, (0, 6), (4, 7));

            Assert.IsTrue(await Service.ShareAsync(101, 14));
            Assert.IsFalse(await Service.ShareAsync(102, 14));

            Assert.AreEqual("0x5 1x6 2x7", await StoredAsync(101));
            Assert.AreEqual(1, (await WarehouseDao.LoadAllAsync()).Count());
        }

        [TestMethod]
        public async Task WhatFindsNoRoomInTheSharedWarehouseWaitsForIt()
        {
            await CharacterAsync(101, account: 7);
            await CharacterAsync(102, account: 7);
            await OwnWarehouseAsync(101, (0, 5));
            await OwnWarehouseAsync(102, (0, 6), (4, 7));

            await Service.ShareAsync(101, 2);
            Assert.AreEqual("0x5 1x6", await StoredAsync(101));

            await Service.ShareAsync(102, 14);
            Assert.AreEqual("0x5 1x6 2x7", await StoredAsync(101));
        }

        private static ItemInstanceDto Stack(short amount) => new() { Id = Guid.NewGuid(), ItemVNum = 1012, Amount = amount };

        private Task CharacterAsync(long id, long account, byte server = 0) =>
            CharacterDao.TryInsertOrUpdateAsync(new CharacterDto { CharacterId = id, AccountId = account, ServerId = server, Name = $"C{id}", State = CharacterState.Active }).OrThrowAsync();

        private async Task<string> StoredAsync(long characterId) =>
            string.Join(' ', (await Service.GetItemsAsync(null, characterId, WarehouseType.Warehouse, null))
                .OrderBy(s => s.Slot).Select(s => $"{s.Slot}x{s.ItemInstance.Amount}"));

        private async Task OwnWarehouseAsync(long characterId, params (short Slot, short Amount)[] items)
        {
            var warehouse = new WarehouseDto { Id = Guid.NewGuid(), Type = WarehouseType.Warehouse, CharacterId = characterId };
            await WarehouseDao.TryInsertOrUpdateAsync(warehouse).OrThrowAsync();
            foreach (var (slot, amount) in items)
            {
                var item = (await ItemInstanceDao.TryInsertOrUpdateAsync(Stack(amount))).NotNull();
                await WarehouseItemDao.TryInsertOrUpdateAsync(new WarehouseItemDto
                    { Id = Guid.NewGuid(), WarehouseId = warehouse.Id, ItemInstanceId = item.Id, Slot = slot }).OrThrowAsync();
            }
        }

        [TestMethod]
        public async Task TakingPartOfAStackLeavesTheRest()
        {
            await StoreStackAsync(10, 3);
            Assert.IsTrue(await Service.TakeItemAsync(await ItemAtAsync(3), 6));
            Assert.AreEqual<short?>(4, await AmountAtAsync(3));
        }

        [TestMethod]
        public async Task TakingAWholeStackFreesTheSlot()
        {
            await StoreStackAsync(10, 3);
            Assert.IsTrue(await Service.TakeItemAsync(await ItemAtAsync(3), 10));
            Assert.IsNull(await Service.GetItemBySlotAsync(OwnerId, WarehouseType.FamilyWareHouse, 3));
        }

        [TestMethod]
        public async Task TakingMoreThanIsStoredChangesNothing()
        {
            await StoreStackAsync(10, 3);
            Assert.IsFalse(await Service.TakeItemAsync(await ItemAtAsync(3), 11));
            Assert.AreEqual<short?>(10, await AmountAtAsync(3));
        }

        [TestMethod]
        public async Task TakingAnItemThatWasSwappedToAnotherSlotLeavesTheOneItSwappedWith()
        {
            await StoreStackAsync(10, 3);
            await StoreStackAsync(4, 5);
            var item = await ItemAtAsync(3);
            Assert.IsTrue(await Service.MoveItemAsync(OwnerId, WarehouseType.FamilyWareHouse, 3, 5));
            Assert.IsTrue(await Service.TakeItemAsync(item, 10));
            Assert.AreEqual<short?>(4, await AmountAtAsync(3));
            Assert.IsNull(await AmountAtAsync(5));
        }

        [TestMethod]
        public async Task ADiscardedItemFreesItsSlotOnce()
        {
            await StoreStackAsync(10, 3);
            var item = await ItemAtAsync(3);
            Assert.IsTrue(await Service.DiscardItemAsync(item));
            Assert.IsNull(await AmountAtAsync(3));
            Assert.IsFalse(await Service.DiscardItemAsync(item));
        }

        [TestMethod]
        public async Task ConcurrentWithdrawalsOfOneStackSucceedOnce()
        {
            for (var run = 0; run < 25; run++)
            {
                var id = await StoreStackAsync(5, (short)(run % 40));
                var results = await Task.WhenAll(
                    Task.Run(() => Service.WithdrawItemAsync(id)),
                    Task.Run(() => Service.WithdrawItemAsync(id)));
                Assert.AreEqual(1, results.Count(r => r), $"run {run}");
            }
        }

        [TestMethod]
        public async Task SplittingMovesPartOfAStackToAnEmptySlot()
        {
            await StoreStackAsync(10, 3);
            var split = await SavedInstanceAsync(4);
            Assert.IsTrue(await Service.SplitItemAsync(OwnerId, WarehouseType.FamilyWareHouse, 3, 7, split));
            Assert.AreEqual<short?>(6, await AmountAtAsync(3));
            Assert.AreEqual<short?>(4, await AmountAtAsync(7));
        }

        [TestMethod]
        public async Task SplittingOntoAnOccupiedSlotChangesNothing()
        {
            await StoreStackAsync(10, 3);
            await StoreStackAsync(1, 7);
            Assert.IsFalse(await Service.SplitItemAsync(OwnerId, WarehouseType.FamilyWareHouse, 3, 7, await SavedInstanceAsync(4)));
            Assert.AreEqual<short?>(10, await AmountAtAsync(3));
        }

        [TestMethod]
        public async Task MovingOntoAnOccupiedSlotSwapsTheTwoItems()
        {
            await StoreStackAsync(4, 3);
            await StoreStackAsync(9, 7);
            Assert.IsTrue(await Service.MoveItemAsync(OwnerId, WarehouseType.FamilyWareHouse, 3, 7));
            Assert.AreEqual<short?>(9, await AmountAtAsync(3));
            Assert.AreEqual<short?>(4, await AmountAtAsync(7));
        }

        [TestMethod]
        public async Task SortingPacksTheItemsInTheOrderAsked()
        {
            await StoreStackAsync(4, 3);
            await StoreStackAsync(9, 7);
            await StoreStackAsync(2, 8);
            Assert.IsTrue(await Service.SortItemsAsync(OwnerId, WarehouseType.FamilyWareHouse,
                [await ItemAtAsync(8), await ItemAtAsync(3), await ItemAtAsync(7)]));
            Assert.AreEqual<short?>(2, await AmountAtAsync(0));
            Assert.AreEqual<short?>(4, await AmountAtAsync(1));
            Assert.AreEqual<short?>(9, await AmountAtAsync(2));
            Assert.IsNull(await AmountAtAsync(3));
            Assert.IsNull(await AmountAtAsync(7));
        }

        [TestMethod]
        public async Task SortingItemsThatAreNoLongerTheStoredOnesChangesNothing()
        {
            await StoreStackAsync(4, 3);
            var gone = await ItemAtAsync(3);
            await StoreStackAsync(9, 7);
            Assert.IsFalse(await Service.SortItemsAsync(OwnerId, WarehouseType.FamilyWareHouse, [gone]));
            Assert.IsFalse(await Service.SortItemsAsync(OwnerId, WarehouseType.FamilyWareHouse, [gone, gone]));
            Assert.AreEqual<short?>(4, await AmountAtAsync(3));
            Assert.AreEqual<short?>(9, await AmountAtAsync(7));
        }

        [TestMethod]
        public async Task StackingAddsToTheSameItemUpToTheCap()
        {
            await StoreStackAsync(995, 3);
            Assert.IsFalse(await Service.StackItemAsync(OwnerId, WarehouseType.FamilyWareHouse, 3, 1012, 5, 999));
            Assert.AreEqual<short?>(995, await AmountAtAsync(3));
            Assert.IsTrue(await Service.StackItemAsync(OwnerId, WarehouseType.FamilyWareHouse, 3, 1012, 4, 999));
            Assert.AreEqual<short?>(999, await AmountAtAsync(3));
        }

        [TestMethod]
        public async Task StackingOntoAnotherItemTakesNothing()
        {
            await StoreStackAsync(5, 3);
            Assert.IsFalse(await Service.StackItemAsync(OwnerId, WarehouseType.FamilyWareHouse, 3, 1013, 10, 999));
            Assert.AreEqual<short?>(5, await AmountAtAsync(3));
        }

        [TestMethod]
        public async Task MergingMovesTheAmountOntoTheSameItem()
        {
            await StoreStackAsync(10, 3);
            await StoreStackAsync(5, 7);
            Assert.AreEqual<short>(4, await Service.MergeItemAsync(OwnerId, WarehouseType.FamilyWareHouse, 3, 7, 4, 999));
            Assert.AreEqual<short?>(6, await AmountAtAsync(3));
            Assert.AreEqual<short?>(9, await AmountAtAsync(7));
        }

        [TestMethod]
        public async Task MergingAWholeStackFreesItsSlot()
        {
            await StoreStackAsync(10, 3);
            await StoreStackAsync(5, 7);
            Assert.AreEqual<short>(10, await Service.MergeItemAsync(OwnerId, WarehouseType.FamilyWareHouse, 3, 7, 10, 999));
            Assert.IsNull(await AmountAtAsync(3));
            Assert.AreEqual<short?>(15, await AmountAtAsync(7));
        }

        [TestMethod]
        public async Task MergingStopsAtTheCapAndLeavesTheRest()
        {
            await StoreStackAsync(10, 3);
            await StoreStackAsync(995, 7);
            Assert.AreEqual<short>(4, await Service.MergeItemAsync(OwnerId, WarehouseType.FamilyWareHouse, 3, 7, 10, 999));
            Assert.AreEqual<short?>(6, await AmountAtAsync(3));
            Assert.AreEqual<short?>(999, await AmountAtAsync(7));
        }

        [TestMethod]
        public async Task TwoOfTheSameWeaponAreNeverMergedIntoOneStack()
        {
            await StoreAsync(new ItemInstanceDto { Id = Guid.NewGuid(), ItemVNum = 1, Amount = 1 }, 3);
            await StoreAsync(new ItemInstanceDto { Id = Guid.NewGuid(), ItemVNum = 1, Amount = 1 }, 7);
            Assert.AreEqual<short>(0, await Service.MergeItemAsync(OwnerId, WarehouseType.FamilyWareHouse, 3, 7, 1, 999));
            Assert.AreEqual<short?>(1, await AmountAtAsync(3));
            Assert.AreEqual<short?>(1, await AmountAtAsync(7));
        }

        [TestMethod]
        public async Task AWeaponIsNeverStackedOnto()
        {
            await StoreAsync(new ItemInstanceDto { Id = Guid.NewGuid(), ItemVNum = 1, Amount = 1 }, 3);
            Assert.IsFalse(await Service.StackItemAsync(OwnerId, WarehouseType.FamilyWareHouse, 3, 1, 1, 999));
            Assert.AreEqual<short?>(1, await AmountAtAsync(3));
        }

        [TestMethod]
        public async Task ALimitedStackIsNotMergedIntoAPlainOne()
        {
            await StoreAsync(new ItemInstanceDto { Id = Guid.NewGuid(), ItemVNum = 1012, Amount = 5, IsLimited = true }, 3);
            await StoreStackAsync(5, 7);
            Assert.AreEqual<short>(0, await Service.MergeItemAsync(OwnerId, WarehouseType.FamilyWareHouse, 3, 7, 5, 999));
            Assert.AreEqual<short?>(5, await AmountAtAsync(3));
            Assert.AreEqual<short?>(5, await AmountAtAsync(7));
        }

        private async Task StoreAsync(ItemInstanceDto instance, short slot) =>
            Assert.IsTrue(await Service.DepositItemAsync(OwnerId, WarehouseType.FamilyWareHouse, instance, slot));

        [TestMethod]
        public async Task MergingOntoAnotherItemChangesNothing()
        {
            await StoreStackAsync(10, 3);
            Assert.IsTrue(await Service.DepositItemAsync(OwnerId, WarehouseType.FamilyWareHouse,
                new ItemInstanceDto { Id = Guid.NewGuid(), ItemVNum = 1013, Amount = 5 }, 7));
            Assert.AreEqual<short>(0, await Service.MergeItemAsync(OwnerId, WarehouseType.FamilyWareHouse, 3, 7, 10, 999));
            Assert.AreEqual<short?>(10, await AmountAtAsync(3));
            Assert.AreEqual<short?>(5, await AmountAtAsync(7));
        }

        [TestMethod]
        public async Task MovingFromAnEmptySlotChangesNothing()
        {
            await StoreStackAsync(4, 3);
            Assert.IsFalse(await Service.MoveItemAsync(OwnerId, WarehouseType.FamilyWareHouse, 5, 7));
            Assert.AreEqual<short?>(4, await AmountAtAsync(3));
            Assert.IsNull(await AmountAtAsync(7));
        }

        [TestMethod]
        public async Task WithdrawingTheLastItemDeletesTheEmptyWarehouseAndItsItem()
        {
            var id = await StoreStackAsync(4, 3);
            var stored = (await Service.GetItemBySlotAsync(OwnerId, WarehouseType.FamilyWareHouse, 3)).NotNull();
            Assert.IsTrue(await Service.WithdrawItemAsync(id));
            Assert.IsNull(await WarehouseDao.FirstOrDefaultAsync(w => w.Id == stored.WarehouseId));
            Assert.IsNull(await ItemInstanceDao.FirstOrDefaultAsync(i => i.Id == stored.ItemInstanceId));
        }

        [TestMethod]
        public async Task WithdrawingOneOfTwoItemsKeepsTheWarehouse()
        {
            var id = await StoreStackAsync(4, 3);
            await StoreStackAsync(9, 7);
            var stored = (await Service.GetItemBySlotAsync(OwnerId, WarehouseType.FamilyWareHouse, 3)).NotNull();
            Assert.IsTrue(await Service.WithdrawItemAsync(id));
            Assert.IsNotNull(await WarehouseDao.FirstOrDefaultAsync(w => w.Id == stored.WarehouseId));
            Assert.AreEqual<short?>(9, await AmountAtAsync(7));
        }

        [TestMethod]
        public async Task AnItemIsFoundByItsWarehouseRow()
        {
            var id = await StoreStackAsync(4, 3);
            var link = (await Service.GetItemsAsync(id, null, WarehouseType.FamilyWareHouse, null)).Single();
            Assert.AreEqual(id, link.WarehouseItemId);
            Assert.AreEqual((short)3, link.Slot);
            Assert.AreEqual((short)4, link.ItemInstance.Amount);
        }

        [TestMethod]
        public async Task AnUnknownWarehouseRowFindsNothing()
        {
            await StoreStackAsync(4, 3);
            Assert.AreEqual(0, (await Service.GetItemsAsync(Guid.NewGuid(), null, WarehouseType.FamilyWareHouse, null)).Count);
        }

        [TestMethod]
        public async Task ListingOneSlotOnlyListsThatSlot()
        {
            await StoreStackAsync(4, 3);
            await StoreStackAsync(9, 7);
            var link = (await Service.GetItemsAsync(null, OwnerId, WarehouseType.FamilyWareHouse, 7)).Single();
            Assert.AreEqual((short)9, link.ItemInstance.Amount);
        }

        [TestMethod]
        public async Task TheFamilyWarehouseAndThePersonalOneAreKeptApart()
        {
            await StoreStackAsync(4, 3);
            Assert.AreEqual(0, (await Service.GetWarehouseItemsAsync(OwnerId, WarehouseType.Warehouse)).Count);
            Assert.AreEqual(1, (await Service.GetWarehouseItemsAsync(OwnerId, WarehouseType.FamilyWareHouse)).Count);
        }

        [TestMethod]
        public async Task SplittingAnotherItemChangesNothing()
        {
            await StoreStackAsync(10, 3);
            var split = new ItemInstanceDto { Id = Guid.NewGuid(), ItemVNum = 1013, Amount = 4 };
            Assert.IsFalse(await Service.SplitItemAsync(OwnerId, WarehouseType.FamilyWareHouse, 3, 7, split));
            Assert.AreEqual<short?>(10, await AmountAtAsync(3));
            Assert.IsNull(await AmountAtAsync(7));
        }

        [TestMethod]
        public async Task SplittingTheWholeStackChangesNothing()
        {
            await StoreStackAsync(10, 3);
            Assert.IsFalse(await Service.SplitItemAsync(OwnerId, WarehouseType.FamilyWareHouse, 3, 7, await SavedInstanceAsync(10)));
            Assert.AreEqual<short?>(10, await AmountAtAsync(3));
        }

        [TestMethod]
        public async Task SplittingAnEmptySlotChangesNothing()
        {
            Assert.IsFalse(await Service.SplitItemAsync(OwnerId, WarehouseType.FamilyWareHouse, 3, 7, await SavedInstanceAsync(4)));
            Assert.IsNull(await AmountAtAsync(7));
        }

        [TestMethod]
        public async Task TakingNothingChangesNothing()
        {
            await StoreStackAsync(10, 3);
            Assert.IsFalse(await Service.TakeItemAsync(await ItemAtAsync(3), 0));
            Assert.IsFalse(await Service.TakeItemAsync(Guid.NewGuid(), 1));
            Assert.AreEqual<short?>(10, await AmountAtAsync(3));
        }

        [TestMethod]
        public async Task AFullFamilyWarehouseHasNoFreeSlot()
        {
            for (short slot = 0; slot < Service.GetMaxSlots(WarehouseType.FamilyWareHouse); slot++)
            {
                await StoreStackAsync(1, slot);
            }

            Assert.IsNull(await Service.GetFreeSlotAsync(OwnerId, WarehouseType.FamilyWareHouse));
        }

        private async Task<ItemInstanceDto> SavedInstanceAsync(short amount)
        {
            var instance = new ItemInstanceDto { Id = Guid.NewGuid(), ItemVNum = 1012, Amount = amount };
            await ItemInstanceDao.TryInsertOrUpdateAsync(instance).OrThrowAsync();
            return instance;
        }

        private async Task<Guid> StoreStackAsync(short amount, short slot)
        {
            Assert.IsTrue(await Service.DepositItemAsync(OwnerId, WarehouseType.FamilyWareHouse,
                new ItemInstanceDto { Id = Guid.NewGuid(), ItemVNum = 1012, Amount = amount }, slot));
            return ((await Service.GetItemBySlotAsync(OwnerId, WarehouseType.FamilyWareHouse, slot)).NotNull()).Id;
        }

        private async Task<Guid> ItemAtAsync(short slot) =>
            (await Service.GetItemBySlotAsync(OwnerId, WarehouseType.FamilyWareHouse, slot)).NotNull().ItemInstanceId;

        private async Task<short?> AmountAtAsync(short slot)
        {
            var item = await Service.GetItemBySlotAsync(OwnerId, WarehouseType.FamilyWareHouse, slot);
            if (item == null)
            {
                return null;
            }

            return (await ItemInstanceDao.FirstOrDefaultAsync(i => i.Id == item.ItemInstanceId))?.Amount;
        }

        private bool DepositResult;
        private bool WithdrawResult;
        private bool MoveResult;
        private Guid WarehouseItemId;

        private void PersonalWarehouseShouldHave68Slots()
        {
            Assert.AreEqual(68, Service.GetMaxSlots(WarehouseType.Warehouse));
        }

        private void FamilyWarehouseShouldHave49Slots()
        {
            Assert.AreEqual(49, Service.GetMaxSlots(WarehouseType.FamilyWareHouse));
        }

        private async Task DepositingItem()
        {
            var itemInstance = new ItemInstanceDto { Id = Guid.NewGuid(), ItemVNum = 1012, Amount = 1 };
            DepositResult = await Service.DepositItemAsync(OwnerId, WarehouseType.Warehouse, itemInstance, 0);
        }

        private async Task SlotIsOccupied()
        {
            var itemInstance = new ItemInstanceDto { Id = Guid.NewGuid(), ItemVNum = 1012, Amount = 1 };
            await Service.DepositItemAsync(OwnerId, WarehouseType.Warehouse, itemInstance, 0);
        }

        private async Task DepositingToSameSlot()
        {
            var itemInstance = new ItemInstanceDto { Id = Guid.NewGuid(), ItemVNum = 1013, Amount = 1 };
            DepositResult = await Service.DepositItemAsync(OwnerId, WarehouseType.Warehouse, itemInstance, 0);
        }

        private async Task ItemIsInWarehouse()
        {
            var itemInstance = new ItemInstanceDto { Id = Guid.NewGuid(), ItemVNum = 1012, Amount = 1 };
            await Service.DepositItemAsync(OwnerId, WarehouseType.Warehouse, itemInstance, 5);
            var items = await Service.GetWarehouseItemsAsync(OwnerId, WarehouseType.Warehouse);
            WarehouseItemId = items.First().Id;
        }

        private async Task WithdrawingItem()
        {
            WithdrawResult = await Service.WithdrawItemAsync(WarehouseItemId);
        }

        private async Task WithdrawingNonExistentItem()
        {
            WithdrawResult = await Service.WithdrawItemAsync(Guid.NewGuid());
        }

        private async Task MovingItemToNewSlot()
        {
            MoveResult = await Service.MoveItemAsync(OwnerId, WarehouseType.Warehouse, 5, 10);
        }

        private async Task MovingItemToSameSlot()
        {
            MoveResult = await Service.MoveItemAsync(OwnerId, WarehouseType.Warehouse, 5, 5);
        }

        private async Task ItemShouldBeInWarehouse()
        {
            Assert.IsTrue(DepositResult);
            var items = await Service.GetWarehouseItemsAsync(OwnerId, WarehouseType.Warehouse);
            Assert.AreEqual(1, items.Count);
        }

        private void DepositShouldFail()
        {
            Assert.IsFalse(DepositResult);
        }

        private void WithdrawShouldSucceed()
        {
            Assert.IsTrue(WithdrawResult);
        }

        private void WithdrawShouldFail()
        {
            Assert.IsFalse(WithdrawResult);
        }

        private void MoveShouldSucceed()
        {
            Assert.IsTrue(MoveResult);
        }

        private void MoveShouldFail()
        {
            Assert.IsFalse(MoveResult);
        }

        private async Task FreeSlotShouldBeAvailable()
        {
            var freeSlot = await Service.GetFreeSlotAsync(OwnerId, WarehouseType.Warehouse);
            Assert.IsNotNull(freeSlot);
            Assert.AreEqual((short)0, freeSlot.Value);
        }
    }
}
