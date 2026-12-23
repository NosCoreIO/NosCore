//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService.Parts;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.GameObject.Services.ShopService;
using NosCore.Tests.Shared;
using SpecLight;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Entities = NosCore.Database.Entities;

namespace NosCore.Persistence.Tests
{
    [TestClass]
    public class PrivateShopSaleTransactionTests
    {
        private const long BuyerGold = 1000;
        private const long Price = 40;
        private const short Amount = 10;

        private PostgresDatabase _database;
        private TestWorld World;
        private ClientSession Owner;
        private ClientSession Buyer;
        private long OwnerId;
        private long BuyerId;
        private InventoryItemInstance Stack;
        private Shop Shop;

        [TestInitialize]
        public async Task SetupAsync()
        {
            _database = await PostgresDatabase.CreateAsync();
            World = await TestWorld.CreateAsync(_database);
            World.WorldConfiguration.Value.MaxGoldAmount = 1_000_000;
            World.UseReal<IShellOptionService, ShellOptionService>();
            World.Inject<IEnumerable<ICharacterPart>>([World.Create<InventoryPart>()]);
            World.Inject<ISaveService>(World.Create<SaveService>());
            Owner = await World.CreateSessionAsync();
            Buyer = await World.CreateSessionAsync();
            OwnerId = Owner.Character.CharacterId;
            BuyerId = Buyer.Character.CharacterId;
            Owner.Character.Gold = 0;
            Buyer.Character.Gold = BuyerGold;
            Buyer.Character.Inventory.Clear();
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
        public async Task ASaleIsStoredForTheOwnerAndTheBuyerAtOnce()
        {
            await new Spec("A sale is stored for the owner and the buyer at once, before either is saved")
                .GivenAsync(TheOwnerSellsAStoredStack)
                .AndAsync(BothCharactersAreStored)
                .WhenAsync(TheBuyerBuysTheWholeStack)
                .ThenAsync(TheStoredGoldHasMoved)
                .AndAsync(TheStoredStackBelongsToTheBuyer)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASaleTheDatabaseRefusesLeavesBothCharactersAsTheyWere()
        {
            await new Spec("A sale the database refuses leaves the gold and items of both characters as they were")
                .GivenAsync(TheOwnerSellsAStoredStack)
                .AndAsync(BothCharactersAreStored)
                .AndAsync(AParcelStillPointsAtTheStackInstance)
                .WhenAsync(TheBuyerBuysTheWholeStack)
                .ThenAsync(TheStoredGoldHasNotMoved)
                .AndAsync(TheStoredStackStillBelongsToTheOwner)
                .And(NothingMovedInGame)
                .ExecuteAsync();
        }

        private async Task TheOwnerSellsAStoredStack()
        {
            Owner.Character.Inventory.Clear();
            Stack = World.InventoryService
                .AddItemToPocket(Owner.Character, InventoryItemInstance.Create(World.GenerateItemProvider().Create(1012, Amount), OwnerId))
                .NotNull().Single();
            Assert.IsNotNull(await World.ItemInstanceDao.TryInsertOrUpdateAsync(Stack.ItemInstance));
            Assert.IsNotNull(await World.InventoryItemInstanceDao.TryInsertOrUpdateAsync(Stack));
            Shop = new Shop
            {
                OwnerCharacter = Owner.Character,
                ShopItems = new ConcurrentDictionary<int, ShopItem>
                {
                    [0] = new() { Slot = 0, ItemInstance = Stack.ItemInstance, Price = Price, Amount = Amount }
                }
            };
            Owner.Character.Shop = Shop;
        }

        private async Task BothCharactersAreStored()
        {
            foreach (var character in new[] { Owner.Character, Buyer.Character })
            {
                Assert.IsNotNull(await World.CharacterDao.TryInsertOrUpdateAsync(CharacterMapping.Save(character)));
            }
        }

        private async Task AParcelStillPointsAtTheStackInstance()
        {
            await using var context = _database.CreateContext();
            context.Set<Entities.Mail>().Add(new Entities.Mail
            {
                ReceiverId = OwnerId,
                ItemInstanceId = Stack.ItemInstanceId,
                Title = "parcel",
                Message = "parcel",
                Date = Instant.FromUnixTimeSeconds(0)
            });
            await context.SaveChangesAsync();
        }

        private Task TheBuyerBuysTheWholeStack() =>
            World.Create<ShopPurchaseService>().BuyAsync(Buyer.Character, Shop, 0, Amount);

        private async Task TheStoredGoldHasMoved()
        {
            Assert.AreEqual(Price * Amount, await StoredGoldAsync(OwnerId));
            Assert.AreEqual(BuyerGold - Price * Amount, await StoredGoldAsync(BuyerId));
        }

        private async Task TheStoredGoldHasNotMoved()
        {
            Assert.AreEqual(0, await StoredGoldAsync(OwnerId));
            Assert.AreEqual(BuyerGold, await StoredGoldAsync(BuyerId));
        }

        private async Task TheStoredStackBelongsToTheBuyer()
        {
            await using var context = _database.CreateContext();
            Assert.IsFalse(await context.Set<Entities.InventoryItemInstance>().AnyAsync(i => i.CharacterId == OwnerId));
            var bought = await context.Set<Entities.InventoryItemInstance>().Include(i => i.ItemInstance)
                .SingleAsync(i => i.CharacterId == BuyerId);
            Assert.AreEqual((short)1012, bought.ItemInstance.ItemVNum);
            Assert.AreEqual(Amount, bought.ItemInstance.Amount);
        }

        private async Task TheStoredStackStillBelongsToTheOwner()
        {
            await using var context = _database.CreateContext();
            Assert.IsTrue(await context.Set<Entities.InventoryItemInstance>().AnyAsync(i => i.Id == Stack.Id && i.CharacterId == OwnerId));
            Assert.IsFalse(await context.Set<Entities.InventoryItemInstance>().AnyAsync(i => i.CharacterId == BuyerId));
        }

        private void NothingMovedInGame()
        {
            Assert.AreEqual(0, Owner.Character.Gold);
            Assert.AreEqual(BuyerGold, Buyer.Character.Gold);
            Assert.IsTrue(Owner.Character.Inventory.ContainsKey(Stack.ItemInstanceId));
            Assert.AreEqual(Amount, Stack.ItemInstance.Amount);
            Assert.IsEmpty(Buyer.Character.Inventory.Values);
            Assert.AreEqual(Amount, Shop.ShopItems[0].Amount);
        }

        private async Task<long> StoredGoldAsync(long characterId)
        {
            await using var context = _database.CreateContext();
            return (await context.Set<Entities.Character>().SingleAsync(c => c.CharacterId == characterId)).Gold;
        }
    }
}
