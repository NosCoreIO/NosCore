//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.BazaarFeeService;
using NosCore.Data.Enumerations;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BazaarService;
using NosCore.GameObject.Services.CharacterService.Parts;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using Entities = NosCore.Database.Entities;

namespace NosCore.Persistence.Tests
{
    [TestClass]
    public class BazaarTransactionTests
    {
        private const short Potion = 1012;
        private const short Weapon = 1;
        private const short FairyBead = 4194;
        private const short Listed = 10;
        private const long Price = 50;
        private const long Purse = 10_000;
        private const long Fee = 500;
        private const int Rounds = 15;

        private PostgresDatabase _database;
        private TestWorld World;
        private BazaarTestMaster Master;
        private ClientSession Seller;
        private ClientSession Buyer;
        private ClientSession OtherBuyer;
        private long ListingId;
        private bool PriceChanged;
        private short _map;

        [TestInitialize]
        public async Task SetupAsync()
        {
            _database = await PostgresDatabase.CreateAsync();
            World = await TestWorld.CreateAsync(_database);
            World.Inject<IEnumerable<ICharacterPart>>([World.Create<InventoryPart>()]);
            World.Inject<ISaveService>(World.Create<SaveService>());
            World.UseReal<IItemDeliveryService, ItemDeliveryService>();
            World.UseReal<IShellOptionService, ShellOptionService>();
            World.UseReal<IBazaarFeeService, BazaarFeeService>();
            Master = World.Create<BazaarTestMaster>();
            World.Inject<IBazaarHub>(Master.Hub);
            Seller = await PlayerAsync();
            Buyer = await PlayerAsync();
            OtherBuyer = await PlayerAsync();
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
        public async Task AListingIsStoredWithTheBagItLeft()
        {
            await new Spec("A listing is stored together with the bag it left and the fee it cost")
                .WhenAsync(TheSellerLists_Potions, Listed)
                .ThenAsync(TheStoredListingHolds_, (int)Listed)
                .AndAsync(_IsStoredWith_PotionsAnd_Gold, Seller, 0, Purse - Fee)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AListingWhoseSellerCannotBeSavedStaysInTheBag()
        {
            await new Spec("A listing whose seller cannot be saved is not on the bazaar, and the bag still holds it")
                .Given(_CannotBeSaved, Seller)
                .WhenAsync(TheSellerLists_Potions, Listed)
                .ThenAsync(NothingIsListed)
                .And(_Holds_PotionsAnd_Gold, Seller, (int)Listed, Purse)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABuyIsStoredWithTheBuyer()
        {
            await new Spec("A buy is stored together with the buyer's bag and gold")
                .GivenAsync(TheSellerLists_Potions, Listed)
                .WhenAsync(_Buys_, Buyer, (short)3)
                .ThenAsync(TheStoredListingHolds_, 7)
                .AndAsync(_IsStoredWith_PotionsAnd_Gold, Buyer, 3, Purse - 150)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(Weapon)]
        [DataRow(FairyBead)]
        public async Task ABoughtItemKeepsItsOptions(short vnum)
        {
            await new Spec("A weapon or a fairy bead bought on the bazaar keeps its options")
                .GivenAsync(TheSellerLists_WithAnOption, vnum)
                .WhenAsync(TheBuyerBuysThe_, vnum)
                .ThenAsync(TheBuyersStoredItemHasTheOption)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABuyWhoseBuyerCannotBeSavedLeavesTheListingWhole()
        {
            await new Spec("A buy whose buyer cannot be saved costs nothing and leaves the listing whole")
                .GivenAsync(TheSellerLists_Potions, Listed)
                .And(_CannotBeSaved, Buyer)
                .WhenAsync(_Buys_, Buyer, (short)3)
                .ThenAsync(TheStoredListingHolds_, (int)Listed)
                .And(_Holds_PotionsAnd_Gold, Buyer, 0, Purse)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACollectionIsStoredWithTheSeller()
        {
            await new Spec("A collection is stored together with the seller's bag and gold, and leaves no item row behind")
                .GivenAsync(TheSellerLists_Potions, Listed)
                .AndAsync(_Buys_, Buyer, (short)4)
                .WhenAsync(TheSellerCollects)
                .ThenAsync(NothingIsListed)
                .AndAsync(_IsStoredWith_PotionsAnd_Gold, Seller, 6, Purse - Fee + 190)
                .AndAsync(EveryStoredItemIsInABag)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACollectionWhoseSellerCannotBeSavedCanBeMadeAgain()
        {
            await new Spec("A collection whose seller cannot be saved leaves the listing, and a later one gets it")
                .GivenAsync(TheSellerLists_Potions, Listed)
                .AndAsync(_Buys_, Buyer, (short)4)
                .And(_CannotBeSaved, Seller)
                .WhenAsync(TheSellerCollects)
                .ThenAsync(TheStoredListingHolds_, 6)
                .And(_Holds_PotionsAnd_Gold, Seller, 0, Purse - Fee)
                .And(TheSellerCanBeSavedAgain)
                .AndAsync(TheSellerCollects)
                .And(_Holds_PotionsAnd_Gold, Seller, 6, Purse - Fee + 190)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABuyThatDoesNotFitLeavesTheListingWhole()
        {
            await new Spec("A buy that finds the bag full by the time it is stored costs nothing and leaves the listing whole")
                .GivenAsync(TheSellerLists_Potions, Listed)
                .WhenAsync(TheBuyersBagFillsUpDuringTheBuy)
                .ThenAsync(TheStoredListingHolds_, (int)Listed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABuyThatFitsOnAHeldStackNeedsNoEmptySlot()
        {
            await new Spec("A buy that fits on a stack already in the bag needs no empty slot")
                .GivenAsync(TheSellerLists_Potions, Listed)
                .And(TheBagOf_OnlyHasRoomFor_Potions, Buyer, (short)3)
                .WhenAsync(_Buys_, Buyer, (short)3)
                .ThenAsync(TheStoredListingHolds_, 7)
                .And(EveryStackOf_IsFull, Buyer)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UnsoldItemsThatFitOnAHeldStackNeedNoEmptySlot()
        {
            await new Spec("Unsold items that fit on a stack already in the bag need no empty slot")
                .GivenAsync(TheSellerLists_Potions, Listed)
                .And(TheBagOf_OnlyHasRoomFor_Potions, Seller, Listed)
                .WhenAsync(TheSellerCollects)
                .ThenAsync(NothingIsListed)
                .And(EveryStackOf_IsFull, Seller)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyersAndTheSellerActingAtOnceNeverLoseOrDoubleAnything()
        {
            await new Spec("Two buyers and the seller acting on one listing at the same moment lose and double nothing")
                .WhenAsync(TwoBuyersAndTheSellerKeepActingAtOnce)
                .ThenAsync(ThePotionsAndTheGoldAddUp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APriceChangeAndABuyAtOnceNeverBothGoThrough()
        {
            for (var round = 0; round < Rounds; round++)
            {
                await TheSellerLists_Potions(Listed);
                var gold = Buyer.Character.Gold;

                await AtOnceAsync(() => _Buys_(Buyer, 1), TheSellerDoublesThePrice);

                Assert.AreNotEqual(PriceChanged, Buyer.Character.Gold < gold, $"round {round}");
                await TheSellerCollects();
            }
        }

        [TestMethod]
        public async Task AListingTheMasterCouldNotBeToldOfIsShownAtItsNextCheck()
        {
            await new Spec("A listing the master could not be told of is stored all the same and shown at its next check")
                .Given(TheMasterCannotBeReached)
                .WhenAsync(TheSellerLists_Potions, Listed)
                .ThenAsync(TheStoredListingHolds_, (int)Listed)
                .And(TheMasterShows_Listings, 0)
                .AndAsync(TheMasterLooksForMissedChanges)
                .And(TheMasterShows_Listings, 1)
                .ExecuteAsync();
        }

        private async Task<ClientSession> PlayerAsync()
        {
            var session = await World.CreateSessionAsync();
            session.Character.Inventory.Clear();
            session.Character.Gold = Purse;
            await World.Create<SaveService>().SaveAsync(session);
            return session;
        }

        private BazaarDesk Desk => World.Create<BazaarDesk>();

        private async Task TheSellerLists_Potions(short amount)
        {
            var potions = World.GenerateItemProvider().Create(Potion, amount);
            potions.Item.IsSoldable = true;
            Seller.Character.Inventory.Clear();
            World.InventoryService.AddItemToPocket(Seller.Character, InventoryItemInstance.Create(potions, Seller.Character.CharacterId),
                NoscorePocketType.Main, 0);
            await Desk.ListAsync(Seller, new CRegPacket
            {
                Type = 0, Inventory = (byte)PocketType.Main, Slot = 0, Amount = amount, Price = Price, Durability = BazaarListingDuration.OneDay
            });
            await using var context = _database.CreateContext();
            ListingId = (await context.Set<Entities.BazaarItem>().SingleOrDefaultAsync())?.BazaarItemId ?? 0;
        }

        private async Task TheSellerLists_WithAnOption(short vnum)
        {
            var item = World.GenerateItemProvider().Create(vnum, 1);
            item.Item.IsSoldable = true;
            World.InventoryService.AddItemToPocket(Seller.Character, InventoryItemInstance.Create(item, Seller.Character.CharacterId));
            Assert.IsTrue(await World.Create<SaveService>().SaveAsync(Seller));
            await using (var context = _database.CreateContext())
            {
                context.Add(new Entities.EquipmentOption { Id = Guid.NewGuid(), WearableInstanceId = item.Id, Level = 1, Type = 3, Value = 40 });
                await context.SaveChangesAsync();
            }

            await Desk.ListAsync(Seller, new CRegPacket
            {
                Type = 0, Inventory = (byte)PocketType.Equipment, Slot = 0, Amount = 1, Price = Price, Durability = BazaarListingDuration.OneDay
            });
            await using var listed = _database.CreateContext();
            ListingId = (await listed.Set<Entities.BazaarItem>().SingleAsync()).BazaarItemId;
        }

        private Task TheBuyerBuysThe_(short vnum) => Desk.BuyAsync(Buyer, new CBuyPacket
        {
            BazaarId = ListingId, Amount = 1, Price = Price, VNum = vnum
        });

        private async Task TheBuyersStoredItemHasTheOption()
        {
            var buyerId = Buyer.Character.CharacterId;
            await using var context = _database.CreateContext();
            var bought = (await context.Set<Entities.InventoryItemInstance>().SingleAsync(i => i.CharacterId == buyerId)).ItemInstanceId;
            Assert.AreEqual(40, (await context.Set<Entities.EquipmentOption>().SingleAsync(o => o.WearableInstanceId == bought)).Value);
        }

        private Task _Buys_(ClientSession buyer, short amount) => Desk.BuyAsync(buyer, new CBuyPacket
        {
            BazaarId = ListingId, Amount = amount, Price = Price, VNum = Potion
        });

        private Task TheSellerCollects() => Desk.ClaimAsync(Seller, new CScalcPacket { BazaarId = ListingId, VNum = Potion });

        private async Task TheSellerDoublesThePrice() =>
            PriceChanged = await World.Create<BazaarListingService>().ChangePriceAsync(ListingId, Seller.Character.CharacterId, 2 * Price);

        private async Task TheBuyersBagFillsUpDuringTheBuy()
        {
            var transfer = await World.Create<BagTransferService>().PutInAsync(Buyer, async () =>
            {
                var bought = await World.Create<BazaarListingService>().SellAsync(ListingId, Buyer.Character.CharacterId, 3, Price);
                while (World.InventoryService.GetFreeSlot(Buyer.Character, NoscorePocketType.Main) != null)
                {
                    World.InventoryService.AddItemToPocket(Buyer.Character, InventoryItemInstance.Create(
                        World.GenerateItemProvider().Create(Potion, World.WorldConfiguration.Value.MaxItemAmount), Buyer.Character.CharacterId));
                }

                return new BagArrival(bought, -150);
            });

            Assert.AreEqual(BagTransferState.NoRoom, transfer.State);
            Assert.AreEqual(Purse, Buyer.Character.Gold);
        }

        private void TheBagOf_OnlyHasRoomFor_Potions(ClientSession session, short room)
        {
            while (World.InventoryService.GetFreeSlot(session.Character, NoscorePocketType.Main) != null)
            {
                World.InventoryService.AddItemToPocket(session.Character, InventoryItemInstance.Create(
                    World.GenerateItemProvider().Create(Potion, World.WorldConfiguration.Value.MaxItemAmount), session.Character.CharacterId));
            }

            session.Character.Inventory.Values.First().ItemInstance.Amount -= room;
        }

        private void EveryStackOf_IsFull(ClientSession session) =>
            Assert.IsTrue(session.Character.Inventory.Values.All(i => i.ItemInstance.Amount == World.WorldConfiguration.Value.MaxItemAmount));

        private async Task TwoBuyersAndTheSellerKeepActingAtOnce()
        {
            for (var round = 0; round < Rounds; round++)
            {
                await TheSellerLists_Potions(Listed);
                // Collecting takes fewer steps than buying, so it would win every round without a later start.
                var headStart = TimeSpan.FromMilliseconds(4 * round);
                await AtOnceAsync(() => _Buys_(Buyer, 1), () => _Buys_(OtherBuyer, 2), async () =>
                {
                    await Task.Delay(headStart);
                    await TheSellerCollects();
                });
                await using var context = _database.CreateContext();
                if (await context.Set<Entities.BazaarItem>().AnyAsync())
                {
                    await Master.Hub.RefreshBazaarAsync(ListingId);
                    await TheSellerCollects();
                }

                Kept += Seller.Character.Inventory.CountItem(Potion);
                await NothingIsListed();
            }
        }

        private int Kept;

        private static async Task AtOnceAsync(params Func<Task>[] actions)
        {
            using var barrier = new Barrier(actions.Length);
            await Task.WhenAll(actions.Select(action => Task.Run(async () =>
            {
                barrier.SignalAndWait();
                await action();
            })));
        }

        private void _CannotBeSaved(ClientSession session)
        {
            _map = session.Character.MapId;
            session.Character.MapId = 9999;
        }

        private void TheSellerCanBeSavedAgain() => Seller.Character.MapId = _map;

        private void TheMasterCannotBeReached() => World.Inject<IBazaarHub>(new UnreachableHub());

        private Task TheMasterLooksForMissedChanges() => Master.Service.RefreshMissedAsync();

        private void TheMasterShows_Listings(int count) => Assert.AreEqual(count, Master.Registry.GetAll().Count());

        private static void _Holds_PotionsAnd_Gold(ClientSession session, int potions, long gold)
        {
            Assert.AreEqual(potions, session.Character.Inventory.CountItem(Potion));
            Assert.AreEqual(gold, session.Character.Gold);
        }

        private async Task _IsStoredWith_PotionsAnd_Gold(ClientSession session, int potions, long gold)
        {
            var characterId = session.Character.CharacterId;
            await using var context = _database.CreateContext();
            Assert.AreEqual(potions, await context.Set<Entities.InventoryItemInstance>()
                .Where(i => i.CharacterId == characterId).SumAsync(i => (int)i.ItemInstance.Amount));
            Assert.AreEqual(gold, (await context.Set<Entities.Character>().SingleAsync(c => c.CharacterId == characterId)).Gold);
        }

        private async Task TheStoredListingHolds_(int amount)
        {
            await using var context = _database.CreateContext();
            Assert.AreEqual(amount, (await context.Set<Entities.BazaarItem>().Include(b => b.ItemInstance).SingleAsync()).ItemInstance.Amount);
        }

        private async Task NothingIsListed()
        {
            await using var context = _database.CreateContext();
            Assert.AreEqual(0, await context.Set<Entities.BazaarItem>().CountAsync());
            Assert.AreEqual(0, Master.Registry.GetAll().Count());
        }

        private async Task EveryStoredItemIsInABag()
        {
            await using var context = _database.CreateContext();
            Assert.AreEqual(0, await context.Set<Entities.ItemInstance>().CountAsync(i =>
                !context.Set<Entities.InventoryItemInstance>().Any(b => b.ItemInstanceId == i.Id)));
        }

        private async Task ThePotionsAndTheGoldAddUp()
        {
            var bought = Buyer.Character.Inventory.CountItem(Potion) + OtherBuyer.Character.Inventory.CountItem(Potion);
            Assert.AreEqual(Rounds * Listed, bought + Kept);
            Assert.AreEqual(bought * Price, 2 * Purse - Buyer.Character.Gold - OtherBuyer.Character.Gold);
            await _IsStoredWith_PotionsAnd_Gold(Buyer, Buyer.Character.Inventory.CountItem(Potion), Buyer.Character.Gold);
            await _IsStoredWith_PotionsAnd_Gold(OtherBuyer, OtherBuyer.Character.Inventory.CountItem(Potion), OtherBuyer.Character.Gold);
        }

        private sealed class UnreachableHub : IBazaarHub
        {
            public Task<List<Data.WebApi.BazaarLink>> GetBazaar(long id, byte? index, byte? pageSize, BazaarListType? typeFilter,
                byte? subTypeFilter, byte? levelFilter, byte? rareFilter, byte? upgradeFilter, long? sellerFilter) => throw new TimeoutException();

            public Task<List<Data.WebApi.BazaarLink>> SearchBazaarAsync(Data.WebApi.BazaarSearch search) => throw new TimeoutException();

            public Task<bool> RefreshBazaarAsync(long id) => throw new TimeoutException();
        }
    }
}
