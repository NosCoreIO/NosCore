//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Miniland;
using NosCore.Database.Mapping;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.InterChannelCommunication.Hubs.WarehouseHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService.Parts;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.GameObject.Services.WarehouseService;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using Entities = NosCore.Database.Entities;

namespace NosCore.Persistence.Tests
{
    [TestClass]
    public class WarehouseTransactionTests
    {
        private const short Vnum = 1012;
        private const short Held = 10;
        private const short Deposited = 4;
        private const short Withdrawn = 3;
        private const short Weapon = 1;
        private const short FairyBead = 4194;
        private const int ChangedValue = 90;
        private const short Slot = 2;
        private const int Rounds = 20;

        private PostgresDatabase _database;
        private TestWorld World;
        private ClientSession First;
        private ClientSession Second;
        private long FamilyId;

        [TestInitialize]
        public async Task SetupAsync()
        {
            _database = await PostgresDatabase.CreateAsync();
            World = await TestWorld.CreateAsync(_database);
            World.Inject(Dao<Entities.Warehouse, WarehouseDto, Guid>());
            World.Inject(Dao<Entities.WarehouseItem, WarehouseItemDto, Guid>());
            World.Inject<IEnumerable<ICharacterPart>>([World.Create<InventoryPart>()]);
            World.Inject<ISaveService>(World.Create<SaveService>());
            World.UseReal<IItemDeliveryService, ItemDeliveryService>();
            World.UseReal<IShellOptionService, ShellOptionService>();
            World.UseReal<IWarehouseService, WarehouseService>();
            World.UseReal<IWarehouseHub, WarehouseHub>();
            First = await World.CreateSessionAsync();
            Second = await World.CreateSessionAsync();
            await using var context = _database.CreateContext();
            var family = new Entities.Family { Name = "Depositors", FamilyMessage = string.Empty, MaxSize = 50, FamilyLevel = 1 };
            context.Add(family);
            await context.SaveChangesAsync();
            FamilyId = family.FamilyId;
            Holds(First);
            Holds(Second);
        }

        [TestCleanup]
        public async Task CleanupAsync()
        {
            if (_database is { } database)
            {
                await database.DisposeAsync();
            }
        }

        [TestMethod]
        public async Task ADepositIsStoredWithTheBagItLeft()
        {
            await new Spec("A deposit and the bag it left are stored together")
                .WhenAsync(TheFirstMemberDeposits)
                .ThenAsync(TheStoredWarehouseHolds_, Deposited)
                .AndAsync(TheStoredBagHolds_, (short)(Held - Deposited))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADepositWhoseBagTheDatabaseRefusesLeavesEverythingInTheBag()
        {
            await new Spec("A deposit whose character cannot be saved is not in the warehouse, and the bag still holds it")
                .Given(TheCharacterCannotBeSaved)
                .WhenAsync(TheFirstMemberDeposits)
                .ThenAsync(TheStoredWarehouseHolds_, (short)0)
                .And(TheBagHolds_, Held)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TwoMembersDepositingAtOnceNeverLoseOrDoubleAnItem()
        {
            await new Spec("Two members stacking onto one slot at the same moment leave as many items as they brought")
                .WhenAsync(BothMembersKeepDepositingOneItemAtOnce)
                .ThenAsync(TheBagsAndTheWarehouseHoldWhatTheyBrought)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWithdrawalIsStoredWithTheBagItReached()
        {
            await new Spec("A withdrawal and the bag it reached are stored together")
                .GivenAsync(TheFirstMemberDeposits)
                .WhenAsync(TheFirstMemberWithdraws_, Withdrawn)
                .ThenAsync(TheStoredWarehouseHolds_, (short)(Deposited - Withdrawn))
                .AndAsync(TheStoredBagHolds_, (short)(Held - Deposited + Withdrawn))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWithdrawalWhoseBagTheDatabaseRefusesLeavesEverythingInTheWarehouse()
        {
            await new Spec("A withdrawal whose character cannot be saved is not in the bag, and the warehouse still holds it")
                .GivenAsync(TheFirstMemberDeposits)
                .And(TheCharacterCannotBeSaved)
                .WhenAsync(TheFirstMemberWithdraws_, Deposited)
                .ThenAsync(TheStoredWarehouseHolds_, Deposited)
                .And(TheBagHolds_, (short)(Held - Deposited))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TwoMembersWithdrawingAtOnceNeverTakeMoreThanIsStored()
        {
            await new Spec("Two members emptying one slot at the same moment take as many items as it held")
                .GivenAsync(TheFirstMemberDeposits)
                .WhenAsync(BothMembersKeepWithdrawingOneItemAtOnce)
                .ThenAsync(TheBagsAndTheWarehouseHoldWhatTheyBrought)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberTakingPartOfAStackAsAnotherTakesItAllIsOnlyARefusalForOneOfThem()
        {
            await new Spec("One member taking a whole stack while another takes a part of it: the slower one is refused")
                .WhenAsync(OneMemberTakesTheStackAsTheOtherTakesAPartOfIt)
                .ThenAsync(TheBagsAndTheWarehouseHoldWhatTheyBrought)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(Weapon)]
        [DataRow(FairyBead)]
        public async Task AWithdrawnItemKeepsItsOptions(short vnum)
        {
            await new Spec("A weapon or a fairy bead taken out of the warehouse keeps its options")
                .GivenAsync(TheWarehouseHolds_WithAnOption, vnum)
                .WhenAsync(TheFirstMemberWithdraws_, (short)1)
                .ThenAsync(TheOnlyStoredOptionBelongsToTheItemIn_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADepositedItemTakesTheOptionsItJustChanged()
        {
            await new Spec("A fairy bead whose effects changed since the last save is deposited with the new ones only")
                .GivenAsync(TheBagHolds_WithAnOption, FairyBead)
                .When(TheOptionOfTheItemChanges)
                .AndAsync(TheItemIsDeposited)
                .ThenAsync(TheOnlyStoredOptionBelongsToTheItemIn_, false)
                .AndAsync(TheStoredOptionHasTheNewValue)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWeaponThatDoesNotFitInTheBagStaysInTheWarehouseWithItsShellOptions()
        {
            await new Spec("A weapon the bag has no room for stays in the warehouse with the options of its shell")
                .GivenAsync(TheWarehouseHolds_WithAnOption, Weapon)
                .And(TheEquipmentPocketIsFull)
                .WhenAsync(TheFirstMemberWithdraws_, (short)1)
                .ThenAsync(TheOnlyStoredOptionBelongsToTheItemIn_, false)
                .ExecuteAsync();
        }

        private void Holds(ClientSession member)
        {
            member.Character.Inventory.Clear();
            World.InventoryService.AddItemToPocket(member.Character,
                InventoryItemInstance.Create(World.GenerateItemProvider().Create(Vnum, Held), member.Character.CharacterId));
        }

        private void TheCharacterCannotBeSaved() => First.Character.HeadedTo = new HomeCell(9999, 0, 0);

        private WarehouseSlots Warehouse => new(FamilyId, WarehouseType.FamilyWareHouse, 49);

        private Task<Deposit?> DepositAsync(ClientSession member, short amount) =>
            World.Create<WarehouseTransferService>().DepositAsync(member, Warehouse, PocketType.Main, 0, amount, Slot);

        private Task TheFirstMemberDeposits() => DepositAsync(First, Deposited);

        private Task<IItemInstance?> WithdrawAsync(ClientSession member, short amount) =>
            World.Create<WarehouseTransferService>().WithdrawAsync(member, Warehouse, Slot, amount);

        private Task TheFirstMemberWithdraws_(short amount) => WithdrawAsync(First, amount);

        private async Task BothMembersKeepWithdrawingOneItemAtOnce()
        {
            for (var round = 0; round < Rounds; round++)
            {
                await Task.WhenAll(new[] { First, Second }.Select(member => Task.Run(() => WithdrawAsync(member, 1))));
            }

            Assert.AreEqual(0, await StoredInWarehouseAsync(), "every item was taken out in the end");
        }

        private async Task OneMemberTakesTheStackAsTheOtherTakesAPartOfIt()
        {
            for (var round = 0; round < Rounds; round++)
            {
                var member = First.Character.Inventory.CountItem(Vnum) > Deposited ? First : Second;
                await DepositAsync(member, Deposited);
                await Task.WhenAll(Task.Run(() => WithdrawAsync(First, Deposited)), Task.Run(() => WithdrawAsync(Second, 1)));
                await WithdrawAsync(member, Deposited);
                await WithdrawAsync(member, Deposited - 1);
            }
        }

        private async Task TheWarehouseHolds_WithAnOption(short vnum)
        {
            await TheBagHolds_WithAnOption(vnum);
            await TheItemIsDeposited();
        }

        private async Task TheBagHolds_WithAnOption(short vnum)
        {
            First.Character.Inventory.Clear();
            var item = World.GenerateItemProvider().Create(vnum, 1);
            World.InventoryService.AddItemToPocket(First.Character, InventoryItemInstance.Create(item, First.Character.CharacterId));
            Assert.IsTrue(await World.Create<SaveService>().SaveAsync(First));
            await using (var context = _database.CreateContext())
            {
                context.Add(new Entities.EquipmentOption { Id = Guid.NewGuid(), WearableInstanceId = item.Id, Level = 1, Type = 3, Value = 40 });
                await context.SaveChangesAsync();
            }
        }

        private async Task TheItemIsDeposited() =>
            Assert.IsNotNull(await World.Create<WarehouseTransferService>()
                .DepositAsync(First, Warehouse, PocketType.Equipment, 0, 1, Slot));

        private void TheOptionOfTheItemChanges()
        {
            var item = (IItemWithOptions)First.Character.Inventory.Values.Single().ItemInstance;
            item.ChangeOptions([new EquipmentOptionDto { Id = Guid.NewGuid(), WearableInstanceId = item.Id, Level = 2, Type = 4, Value = ChangedValue }]);
        }

        private async Task TheStoredOptionHasTheNewValue()
        {
            await using var context = _database.CreateContext();
            Assert.AreEqual(ChangedValue, (await context.Set<Entities.EquipmentOption>().SingleAsync()).Value);
        }

        private void TheEquipmentPocketIsFull()
        {
            while (World.InventoryService.AddItemToPocket(First.Character, InventoryItemInstance.Create(
                       World.GenerateItemProvider().Create(Weapon, 1), First.Character.CharacterId)) is { Count: > 0 })
            {
            }
        }

        private async Task TheOnlyStoredOptionBelongsToTheItemIn_(bool theBag)
        {
            await using var context = _database.CreateContext();
            var option = await context.Set<Entities.EquipmentOption>().SingleAsync();
            Assert.AreEqual(theBag, await context.Set<Entities.InventoryItemInstance>()
                .AnyAsync(i => i.ItemInstanceId == option.WearableInstanceId));
            Assert.AreEqual(!theBag, await context.Set<Entities.WarehouseItem>()
                .AnyAsync(i => i.ItemInstanceId == option.WearableInstanceId));
        }

        private async Task BothMembersKeepDepositingOneItemAtOnce()
        {
            for (var round = 0; round < Rounds; round++)
            {
                await Task.WhenAll(new[] { First, Second }.Select(member => Task.Run(() => DepositAsync(member, 1))));
            }

            Assert.AreNotEqual(0, await StoredInWarehouseAsync());
        }

        private async Task TheStoredWarehouseHolds_(short amount) => Assert.AreEqual(amount, await StoredInWarehouseAsync());

        private async Task TheStoredBagHolds_(short amount)
        {
            var characterId = First.Character.CharacterId;
            await using var context = _database.CreateContext();
            Assert.AreEqual(amount, (await context.Set<Entities.InventoryItemInstance>().Include(i => i.ItemInstance)
                .SingleAsync(i => i.CharacterId == characterId)).ItemInstance.Amount);
        }

        private void TheBagHolds_(short amount) => Assert.AreEqual(amount, First.Character.Inventory.CountItem(Vnum));

        private async Task TheBagsAndTheWarehouseHoldWhatTheyBrought()
        {
            var stored = await StoredInWarehouseAsync();
            Assert.AreEqual(2 * Held, stored + First.Character.Inventory.CountItem(Vnum) + Second.Character.Inventory.CountItem(Vnum));
        }

        private IDao<TDto, TPk> Dao<TEntity, TDto, TPk>()
            where TEntity : class
            where TPk : struct =>
            new Dao<TEntity, TDto, TPk>(NullLogger<Dao<TEntity, TDto, TPk>>.Instance, TestLocalizers.DaoLog,
                World.DbContextBuilder, (IDaoMapper<TEntity, TDto>)(object)EntityMapper.Instance);

        private async Task<int> StoredInWarehouseAsync()
        {
            await using var context = _database.CreateContext();
            return await context.Set<Entities.WarehouseItem>().Where(i => i.Warehouse.FamilyId == FamilyId)
                .SumAsync(i => (int)i.ItemInstance.Amount);
        }
    }
}
