//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Miniland;
using NosCore.Database;
using NosCore.Database.Entities;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.Persistence.Tests
{
    [TestClass]
    public class WarehouseDuplicatesTests
    {
        private const long CharacterId = 1;
        private const short Vnum = 1012;

        private static readonly Guid First = Guid.Parse("00000000-0000-0000-0000-000000000001");
        private static readonly Guid Second = Guid.Parse("00000000-0000-0000-0000-000000000002");
        private static readonly Guid PetWarehouse = Guid.Parse("00000000-0000-0000-0000-000000000003");

        private PostgresDatabase _database;
        private NosCoreContext _context;

        [TestInitialize]
        public async Task SetupAsync()
        {
            _database = await PostgresDatabase.CreateEmptyAsync();
            _context = _database.CreateContext();
            await _context.MigrateToBeforeAsync(WarehouseDuplicates.UniqueSlotsMigration);
            await _context.InsertExistingColumnsAsync(new Map { MapId = 1, Data = [], Name = "map" });
            await _context.InsertExistingColumnsAsync(new Account { AccountId = 1, Name = "account", Password = "password" });
            await _context.InsertExistingColumnsAsync(new Character { CharacterId = CharacterId, AccountId = 1, MapId = 1, Name = "character" });
            await _context.InsertExistingColumnsAsync(new Item { VNum = Vnum, Name = "item" });
            await AWarehouse(First, WarehouseType.Warehouse);
        }

        [TestCleanup]
        public async Task CleanupAsync()
        {
            if (_database is { } database)
            {
                await _context.DisposeAsync();
                await database.DisposeAsync();
            }
        }

        [TestMethod]
        public async Task ItemsSharingASlotAreAllKeptInSlotsOfTheirOwn()
        {
            await new Spec("Three items stored in one slot keep one there and move the others to the first free slots")
                .GivenAsync(TheWarehouse_Holds_InSlot_, First, (short)10, (short)0)
                .AndAsync(TheWarehouse_Holds_InSlot_, First, (short)20, (short)2)
                .AndAsync(TheWarehouse_Holds_InSlot_, First, (short)30, (short)2)
                .AndAsync(TheWarehouse_Holds_InSlot_, First, (short)40, (short)2)
                .WhenAsync(Migrating)
                .ThenAsync(TheAmountsStoredAre_, new short[] { 10, 20, 30, 40 })
                .AndAsync(TheSlotsUsedAre_, new short[] { 0, 1, 2, 3 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TwoWarehousesOfOneOwnerBecomeOneWithTheItemsOfBoth()
        {
            await new Spec("Two warehouses of one owner and type become one that holds the items of both, and the pet warehouse stays apart")
                .GivenAsync(AWarehouse, Second, WarehouseType.Warehouse)
                .AndAsync(AWarehouse, PetWarehouse, WarehouseType.PetWarehouse)
                .AndAsync(TheWarehouse_Holds_InSlot_, First, (short)10, (short)0)
                .AndAsync(TheWarehouse_Holds_InSlot_, Second, (short)20, (short)0)
                .AndAsync(TheWarehouse_Holds_InSlot_, PetWarehouse, (short)30, (short)0)
                .WhenAsync(Migrating)
                .ThenAsync(TheWarehousesLeftAre_, new[] { First, PetWarehouse })
                .AndAsync(TheAmountsStoredAre_, new short[] { 10, 20 })
                .AndAsync(TheSlotsUsedAre_, new short[] { 0, 1 })
                .ExecuteAsync();
        }

        private Task AWarehouse(Guid id, WarehouseType type) =>
            _context.InsertExistingColumnsAsync(new Warehouse { Id = id, CharacterId = CharacterId, Type = type });

        private async Task TheWarehouse_Holds_InSlot_(Guid warehouse, short amount, short slot)
        {
            var item = new ItemInstance { Id = Guid.NewGuid(), ItemVNum = Vnum, Amount = amount };
            await _context.InsertExistingColumnsAsync(item);
            await _context.InsertExistingColumnsAsync(new WarehouseItem
            {
                Id = Guid.NewGuid(), WarehouseId = warehouse, ItemInstanceId = item.Id, Slot = slot
            });
        }

        private async Task Migrating()
        {
            await _context.SeparateWarehouseDuplicatesAsync();
            await _context.Database.MigrateAsync();
        }

        private async Task TheAmountsStoredAre_(short[] amounts) =>
            CollectionAssert.AreEquivalent(amounts, await _context.Set<WarehouseItem>().Where(i => i.WarehouseId == First)
                .Select(i => i.ItemInstance.Amount).ToArrayAsync());

        private async Task TheSlotsUsedAre_(short[] slots) =>
            CollectionAssert.AreEquivalent(slots, await _context.Set<WarehouseItem>().Where(i => i.WarehouseId == First)
                .Select(i => i.Slot).ToArrayAsync());

        private async Task TheWarehousesLeftAre_(Guid[] warehouses) =>
            CollectionAssert.AreEquivalent(warehouses, await _context.Set<Warehouse>().Select(w => w.Id).ToArrayAsync());
    }
}
