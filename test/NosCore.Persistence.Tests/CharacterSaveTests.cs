//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Database.Mapping;
using NosCore.Core;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.Services.ChannelService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.GameObject.Services.SkillService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.SaveService;
using NosCore.Tests.Shared;
using SpecLight;
using Entities = NosCore.Database.Entities;

namespace NosCore.Persistence.Tests
{
    [TestClass]
    public class CharacterSaveTests
    {
        private const byte FirstLevel = 1;
        private const byte SecondLevel = 2;
        private const int FirstValue = 40;
        private const int SecondValue = 90;

        private PostgresDatabase _database;
        private TestWorld World;
        private ClientSession Session;
        private long CharacterId;
        private InventoryItemInstance Sword;
        private InventoryItemInstance Stack;
        private InventoryItemInstance OtherStack;
        private bool _saved;

        [TestInitialize]
        public async Task SetupAsync()
        {
            _database = await PostgresDatabase.CreateAsync();
            World = await TestWorld.CreateAsync(_database);
            Session = await World.CreateSessionAsync();
            CharacterId = Session.Character.CharacterId;

            World.Inject(Dao<Entities.Title, TitleDto, Guid>());
            World.Inject(Dao<Entities.CharacterQuest, CharacterQuestDto, Guid>());
            World.Inject(Dao<Entities.CharacterQuestObjective, CharacterQuestObjectiveDto, Guid>());
            World.Inject(Dao<Entities.Respawn, RespawnDto, long>());
            World.UseReal<IShellOptionService, ShellOptionService>();
            var minilandId = Guid.NewGuid();
            World.Freeze<Mock<IMinilandService>>().Setup(s => s.GetMiniland(It.IsAny<long>()))
                .Returns(() => new Miniland { MinilandId = minilandId, OwnerId = CharacterId });
            World.Freeze<Mock<IStaticBuffService>>().Setup(s => s.SaveAsync(It.IsAny<PlayerComponentBundle>()))
                .ReturnsAsync(true);
            World.Freeze<Mock<ISkillService>>().Setup(s => s.SaveAsync(It.IsAny<PlayerComponentBundle>())).ReturnsAsync(true);
            var mates = World.Freeze<Mock<IMateService>>();
            mates.Setup(s => s.LoadAsync(It.IsAny<long>(), It.IsAny<Inventory>(), It.IsAny<int>())).ReturnsAsync(new List<Mate>());
            mates.Setup(s => s.SaveAsync(It.IsAny<long>(), It.IsAny<IEnumerable<Mate>>())).ReturnsAsync(true);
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
        public async Task AnInventoryComesBackAsItWasSaved()
        {
            await new Spec("A saved inventory is loaded back with the same items, amounts, places and upgrades")
                .Given(TheCharacterHoldsAnUpgradedSwordAndAStack)
                .WhenAsync(SavingAndLoadingTheCharacter)
                .Then(TheSwordAndTheStackComeBackUnchanged)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemThatLeftTheInventoryIsDeleted()
        {
            await new Spec("An item that left the inventory since the last save is deleted with its instance")
                .Given(TheCharacterHoldsAnUpgradedSwordAndAStack)
                .AndAsync(TheCharacterIsSaved)
                .When(TheStackLeavesTheInventory)
                .AndAsync(SavingTheCharacter)
                .Then(TheSaveSucceeds)
                .AndAsync(TheStackIsNoLongerStored)
                .AndAsync(TheSwordIsStillStored)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TwoItemsThatSwappedPlacesAreSaved()
        {
            await new Spec("Two items that swapped places save without tripping the one-item-per-slot index")
                .Given(TheCharacterHoldsTwoStacksInTheMainPocket)
                .AndAsync(TheCharacterIsSaved)
                .When(TheTwoStacksSwapSlots)
                .AndAsync(SavingTheCharacter)
                .Then(TheSaveSucceeds)
                .AndAsync(TheStoredSlotsAreSwapped)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnInstanceAnotherCharacterStillHoldsIsKept()
        {
            await new Spec("An item instance another character still holds survives this character dropping it")
                .Given(TheCharacterHoldsAnUpgradedSwordAndAStack)
                .AndAsync(TheCharacterIsSaved)
                .AndAsync(AnotherCharacterHoldsTheSameStackInstance)
                .When(TheStackLeavesTheInventory)
                .AndAsync(SavingTheCharacter)
                .Then(TheSaveSucceeds)
                .AndAsync(TheStackInstanceIsStillStoredForTheOtherCharacter)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task ARefusedCrossingDoesNotStoreTheDestinationFareOrSurrender(bool timeout)
        {
            Session.Character.Gold = 2000;
            await TheCharacterIsSaved();
            var origin = Session.Character.MapId;
            var surrenders = Session.Character.TalentSurrender;
            Session.Character.Gold -= 500;
            Session.Character.TalentSurrender++;
            World.Inject<ISaveService>(World.Create<SaveService>());
            World.Inject(new Channel { ClientName = "world", Host = "127.0.0.1", Port = 1337 });
            var auth = World.Freeze<Mock<IAuthHub>>();
            auth.Setup(h => h.ReserveChannelChangeAsync(Session.Account.Name, It.IsAny<List<long>>(), Session.SessionId,
                It.IsAny<bool>(), It.IsAny<bool>())).ReturnsAsync(2);
            auth.Setup(h => h.ConfirmChannelChangeAsync(Session.Account.Name, 2, Session.SessionId))
                .Returns(() => timeout ? Task.FromException<bool>(new MasterUnavailableException("ConfirmChannelChange"))
                    : Task.FromResult(false));

            var crossing = World.Create<ChannelService>().MoveToMapAsync(Session,
                new ChannelInfo { Id = 2, Host = "127.0.0.1", Port = 1338 }, ItModeType.ShipToAct4,
                TestWorld.ShopMapId, 12, 38);
            if (timeout)
            {
                await Assert.ThrowsExactlyAsync<MasterUnavailableException>(() => crossing);
            }
            else
            {
                Assert.IsFalse(await crossing);
            }

            auth.Verify(h => h.ConfirmChannelChangeAsync(Session.Account.Name, 2, Session.SessionId), Times.Once);
            await using var context = _database.CreateContext();
            var stored = await context.Set<Entities.Character>().SingleAsync(c => c.CharacterId == CharacterId);
            Assert.AreEqual((origin, 2000L, surrenders), (stored.MapId, stored.Gold, stored.TalentSurrender));
        }

        [TestMethod]
        public async Task ASaveTheDatabaseRefusesChangesNothing()
        {
            await new Spec("A save the database refuses near its end leaves the gold and inventory written before it untouched")
                .Given(TheCharacterHoldsAnUpgradedSwordAndAStack)
                .AndAsync(TheCharacterIsSaved)
                .When(TheCharacterEarnsGoldAndLosesTheStack)
                .And(TheCharacterGainsARespawnOfAnUnknownType)
                .AndAsync(SavingTheCharacter)
                .Then(TheSaveFails)
                .AndAsync(TheStoredGoldIsTheOldOne)
                .AndAsync(TheStackIsStillStored)
                .ExecuteAsync();
        }

        [TestMethod]
        [Timeout(60_000, CooperativeCancellation = true)]
        public async Task EveryoneSavedAtOnceLeavesConnectionsForTheRest()
        {
            await new Spec("A server saving everyone online at once only opens a few connections at a time")
                .WhenAsync(FiftySavesStartingTogether)
                .ThenAsync(OnlySixteenHoldAConnection)
                .When(TheyCarryOn)
                .ThenAsync(EveryOneOfThemRuns)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChangedOptionsReplaceTheStoredOnesWithTheirItem()
        {
            await new Spec("The new options of an item are stored in place of the old ones, together with its level")
                .Given(TheCharacterHoldsAnUpgradedSwordAndAStack)
                .And(TheSwordReaches_WithAnOptionOf_, FirstLevel, FirstValue)
                .AndAsync(TheCharacterIsSaved)
                .When(TheSwordReaches_WithAnOptionOf_, SecondLevel, SecondValue)
                .AndAsync(SavingTheCharacter)
                .Then(TheSaveSucceeds)
                .AndAsync(TheStoredSwordIs_WithOnlyAnOptionOf_, SecondLevel, SecondValue)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChangedOptionsOfARefusedSaveAreNotStored()
        {
            await new Spec("When the save is refused, the stored item keeps both its old level and its old options")
                .Given(TheCharacterHoldsAnUpgradedSwordAndAStack)
                .And(TheSwordReaches_WithAnOptionOf_, FirstLevel, FirstValue)
                .AndAsync(TheCharacterIsSaved)
                .When(TheSwordReaches_WithAnOptionOf_, SecondLevel, SecondValue)
                .And(TheCharacterGainsARespawnOfAnUnknownType)
                .AndAsync(SavingTheCharacter)
                .Then(TheSaveFails)
                .AndAsync(TheStoredSwordIs_WithOnlyAnOptionOf_, FirstLevel, FirstValue)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASessionWhoseAccountWasEnteredElsewhereStoresNothingAndEnds()
        {
            await new Spec("A session whose account was entered elsewhere stores nothing and ends")
                .GivenAsync(TheCharacterIsSaved)
                .AndAsync(ANewerSessionEntersWithTheAccount)
                .And(TheOlderSessionHolds_Gold, 77L)
                .WhenAsync(SavingTheCharacter)
                .Then(TheSaveFails)
                .AndAsync(TheStoredGoldIs_, 0L)
                .And(TheOlderSessionIsHandedOver)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANewerSessionThatEntersDuringASaveUndoesThatSave()
        {
            await new Spec("A newer session that enters while the older one is being saved undoes that save")
                .GivenAsync(TheCharacterIsSaved)
                .And(TheOlderSessionHolds_Gold, 77L)
                .WhenAsync(SavingWhileANewerSessionEnters)
                .Then(TheSaveFails)
                .AndAsync(TheStoredGoldIs_, 0L)
                .ExecuteAsync();
        }

        private async Task ANewerSessionEntersWithTheAccount()
        {
            await using var context = _database.CreateContext();
            (await context.Set<Entities.Account>().SingleAsync(a => a.AccountId == Session.Account.AccountId)).PlaySessionId = Guid.NewGuid();
            await context.SaveChangesAsync();
        }

        private void TheOlderSessionHolds_Gold(long gold)
        {
            Session.Character.Gold = gold;
            Session.Character.BankGold = gold;
        }

        // The save reads the account and its owner first, and only writes them once the newer session is in.
        private async Task SavingWhileANewerSessionEnters() =>
            _saved = await World.Create<SaveService>().SaveAsync(Session, async () =>
            {
                await World.AccountDao.FirstOrDefaultAsync(a => a.AccountId == Session.Account.AccountId);
                await Task.Run(ANewerSessionEntersWithTheAccount);
                return true;
            });

        private async Task TheStoredGoldIs_(long gold)
        {
            await using var context = _database.CreateContext();
            Assert.AreEqual(gold, (await context.Set<Entities.Character>().SingleAsync(c => c.CharacterId == CharacterId)).Gold);
            Assert.AreEqual(gold, (await context.Set<Entities.Account>().SingleAsync(a => a.AccountId == Session.Account.AccountId)).BankMoney);
        }

        private void TheOlderSessionIsHandedOver() => Assert.IsTrue(Session.IsHandedOver);

        private readonly TaskCompletionSource _go = new();
        private Task _everySave;
        private int _underWay;

        private async Task FiftySavesStartingTogether()
        {
            var saveService = World.Create<SaveService>();
            _everySave = Task.WhenAll(Enumerable.Range(0, 50).Select(_ => Task.Run(() => saveService.SaveAsync(Session, async () =>
            {
                Interlocked.Increment(ref _underWay);
                await _go.Task;
                return false;
            }))));
            while (Volatile.Read(ref _underWay) < 16)
            {
                await Task.Delay(10);
            }
        }

        private async Task OnlySixteenHoldAConnection()
        {
            await Task.Delay(200);
            Assert.AreEqual(16, Volatile.Read(ref _underWay));
        }

        private void TheyCarryOn() => _go.SetResult();

        private async Task EveryOneOfThemRuns()
        {
            await _everySave.WaitAsync(TimeSpan.FromSeconds(30));
            Assert.AreEqual(50, _underWay);
        }

        private void TheSwordReaches_WithAnOptionOf_(byte level, int value)
        {
            var sword = (WearableInstance)Sword.ItemInstance;
            sword.Upgrade = level;
            sword.ChangeOptions([new EquipmentOptionDto { Id = Guid.NewGuid(), WearableInstanceId = sword.Id, Level = 1, Type = 3, Value = value }]);
        }

        private async Task TheStoredSwordIs_WithOnlyAnOptionOf_(byte level, int value)
        {
            await using var context = _database.CreateContext();
            Assert.AreEqual(level, (await context.Set<Entities.ItemInstance>().SingleAsync(i => i.Id == Sword.ItemInstanceId)).Upgrade);
            Assert.AreEqual(value, (await context.Set<Entities.EquipmentOption>().SingleAsync()).Value);
        }

        private void TheCharacterHoldsAnUpgradedSwordAndAStack()
        {
            var items = World.GenerateItemProvider();
            Sword = World.InventoryService
                .AddItemToPocket(Session.Character, InventoryItemInstance.Create(items.Create(1, 1, 5, 7), CharacterId)).NotNull().Single();
            Stack = World.InventoryService
                .AddItemToPocket(Session.Character, InventoryItemInstance.Create(items.Create(1012, 42), CharacterId)).NotNull().Single();
        }

        private void TheCharacterHoldsTwoStacksInTheMainPocket()
        {
            var items = World.GenerateItemProvider();
            OtherStack = World.InventoryService
                .AddItemToPocket(Session.Character, InventoryItemInstance.Create(items.Create(1013, 3), CharacterId)).NotNull().Single();
            Stack = World.InventoryService
                .AddItemToPocket(Session.Character, InventoryItemInstance.Create(items.Create(1012, 42), CharacterId)).NotNull().Single();
        }

        private async Task TheCharacterIsSaved() => Assert.IsTrue(await SaveAsync());

        private async Task SavingTheCharacter() => _saved = await SaveAsync();

        private Task<bool> SaveAsync() => World.Create<SaveService>().SaveAsync(Session);

        private async Task SavingAndLoadingTheCharacter()
        {
            await TheCharacterIsSaved();
            var row = (await World.CharacterDao.FirstOrDefaultAsync(c => c.CharacterId == CharacterId)).NotNull();
            Session.ClearPlayerEntity();
            await World.Create<CharacterLoadService>().LoadAsync(Session, row);
        }

        private void TheSwordAndTheStackComeBackUnchanged()
        {
            var inventory = Session.Character.Inventory.Values.OrderBy(i => i.ItemInstance.ItemVNum).ToList();
            Assert.HasCount(2, inventory);
            AssertSame(Sword, inventory[0]);
            Assert.AreEqual((short)5, inventory[0].ItemInstance.Rare);
            Assert.AreEqual((byte)7, inventory[0].ItemInstance.Upgrade);
            AssertSame(Stack, inventory[1]);
            Assert.AreEqual((short)42, inventory[1].ItemInstance.Amount);
        }

        private static void AssertSame(InventoryItemInstance expected, InventoryItemInstance loaded)
        {
            Assert.AreEqual(expected.Id, loaded.Id);
            Assert.AreEqual(expected.ItemInstanceId, loaded.ItemInstanceId);
            Assert.AreEqual(expected.ItemInstance.ItemVNum, loaded.ItemInstance.ItemVNum);
            Assert.AreEqual(expected.Slot, loaded.Slot);
            Assert.AreEqual(expected.Type, loaded.Type);
        }

        private void TheStackLeavesTheInventory()
        {
            Session.Character.Inventory.DeleteById(Stack.ItemInstanceId);
            Assert.IsFalse(Session.Character.Inventory.ContainsKey(Stack.ItemInstanceId));
        }

        private void TheTwoStacksSwapSlots()
        {
            (OtherStack.Slot, Stack.Slot) = (Stack.Slot, OtherStack.Slot);
        }

        private void TheCharacterEarnsGoldAndLosesTheStack()
        {
            Session.Character.Gold += 1000;
            TheStackLeavesTheInventory();
        }

        private void TheCharacterGainsARespawnOfAnUnknownType() =>
            Session.Character.Respawns.Add(new RespawnDto
            {
                CharacterId = CharacterId, MapId = 1, RespawnMapTypeId = (RespawnType)999, X = 1, Y = 1
            });

        private void TheSaveSucceeds() => Assert.IsTrue(_saved);

        private void TheSaveFails() => Assert.IsFalse(_saved);

        private async Task AnotherCharacterHoldsTheSameStackInstance()
        {
            var other = await World.CreateSessionAsync();
            await using var context = _database.CreateContext();
            context.Set<Entities.InventoryItemInstance>().Add(new Entities.InventoryItemInstance
            {
                Id = Guid.NewGuid(),
                CharacterId = other.Character.CharacterId,
                ItemInstanceId = Stack.ItemInstanceId,
                Slot = 0,
                Type = NoscorePocketType.Main
            });
            await context.SaveChangesAsync();
        }

        private async Task TheStackIsNoLongerStored()
        {
            await using var context = _database.CreateContext();
            Assert.IsFalse(await context.Set<Entities.InventoryItemInstance>().AnyAsync(i => i.Id == Stack.Id));
            Assert.IsFalse(await context.Set<Entities.ItemInstance>().AnyAsync(i => i.Id == Stack.ItemInstanceId));
        }

        private async Task TheStackIsStillStored()
        {
            await using var context = _database.CreateContext();
            Assert.IsTrue(await context.Set<Entities.InventoryItemInstance>().AnyAsync(i => i.Id == Stack.Id));
            Assert.IsTrue(await context.Set<Entities.ItemInstance>().AnyAsync(i => i.Id == Stack.ItemInstanceId));
        }

        private async Task TheSwordIsStillStored()
        {
            await using var context = _database.CreateContext();
            Assert.IsTrue(await context.Set<Entities.InventoryItemInstance>().AnyAsync(i => i.Id == Sword.Id));
        }

        private async Task TheStackInstanceIsStillStoredForTheOtherCharacter()
        {
            await using var context = _database.CreateContext();
            Assert.IsFalse(await context.Set<Entities.InventoryItemInstance>().AnyAsync(i => i.Id == Stack.Id));
            Assert.IsTrue(await context.Set<Entities.InventoryItemInstance>()
                .AnyAsync(i => i.ItemInstanceId == Stack.ItemInstanceId && i.CharacterId != CharacterId));
            Assert.IsTrue(await context.Set<Entities.ItemInstance>().AnyAsync(i => i.Id == Stack.ItemInstanceId));
        }

        private async Task TheStoredSlotsAreSwapped()
        {
            await using var context = _database.CreateContext();
            var slots = await context.Set<Entities.InventoryItemInstance>()
                .Where(i => i.CharacterId == CharacterId)
                .ToDictionaryAsync(i => i.Id, i => i.Slot);
            Assert.AreEqual(OtherStack.Slot, slots[OtherStack.Id]);
            Assert.AreEqual(Stack.Slot, slots[Stack.Id]);
            Assert.AreNotEqual(Stack.Slot, OtherStack.Slot);
        }

        private async Task TheStoredGoldIsTheOldOne()
        {
            await using var context = _database.CreateContext();
            var character = await context.Set<Entities.Character>().SingleAsync(c => c.CharacterId == CharacterId);
            Assert.AreEqual(Session.Character.Gold - 1000, character.Gold);
        }

        private IDao<TDto, TPk> Dao<TEntity, TDto, TPk>() where TEntity : class where TPk : struct =>
            new Dao<TEntity, TDto, TPk>(NullLogger<Dao<TEntity, TDto, TPk>>.Instance, TestLocalizers.DaoLog, World.DbContextBuilder, (IDaoMapper<TEntity, TDto>)(object)EntityMapper.Instance);
    }
}
