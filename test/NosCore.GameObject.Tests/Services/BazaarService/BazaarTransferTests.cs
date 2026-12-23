//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.BazaarService;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Dao;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD.Steps;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.BazaarService
{
    [TestClass]
    public class BazaarTransferTests
    {
        private TestWorld World;
        private const short ItemVNum = 1012;

        private BazaarTestMaster _master;
        private StaleHub _hub;
        private ClientSession _seller;
        private ClientSession _buyer;
        private ClientSession _third;
        private long _listingId;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _seller = await World.CreateSessionAsync();
            _buyer = await World.CreateSessionAsync();
            _third = await World.CreateSessionAsync();
            foreach (var session in new[] { _seller, _buyer, _third })
            {
                session.WithWindowOpenedRemotely(NpcDialogWindow.Bazaar);
            }

            _master = World.Create<BazaarTestMaster>();
            _hub = new StaleHub(_master.Hub);
            World.Inject<IBazaarHub>(_hub);
            World.UseReal<IShellOptionService, NosCore.GameObject.Services.ShellOptionService.ShellOptionService>();
        }

        [TestMethod]
        public async Task BuyingPartOfAListingDeliversTheBoughtAmount()
        {
            await new Spec("Buying part of a listing delivers the bought amount")
                .GivenAsync(AListingOf_At_, (short)10, 50L)
                .And(TheBuyerHas_Gold, 1000L)
                .WhenAsync(TheBuyerBuys_, (short)3)
                .Then(TheBuyerShouldHold_Items, 3)
                .And(TheBuyerShouldHave_Gold, 850L)
                .And(TheListingShouldHold_, (short)7)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingEquipmentKeepsItsStats()
        {
            await new Spec("Buying equipment keeps its stats")
                .GivenAsync(AWeaponListingWithMaximumDamage_, (short)123)
                .And(TheBuyerHas_Gold, 1000L)
                .And(TheListingReachesTheBuyerAsTheBaseItemType)
                .WhenAsync(TheBuyerBuys_, (short)1)
                .Then(TheBuyersWeaponShouldHaveMaximumDamage_, (short)123)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingEquipmentKeepsItsOptions()
        {
            await new Spec("Buying equipment keeps its options")
                .GivenAsync(AWeaponListingWithMaximumDamage_, (short)123)
                .AndAsync(TheListedWeaponHasAnOptionOfValue_, 7)
                .And(TheBuyerHas_Gold, 1000L)
                .WhenAsync(TheBuyerBuys_, (short)1)
                .ThenAsync(TheBuyersWeaponShouldHaveAnOptionOfValue_Async, 7)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ListingEquipmentKeepsItsOptions()
        {
            await new Spec("Listing equipment keeps its options")
                .GivenAsync(TheSellerHoldsAWeaponWithAnOptionOfValue_, 7)
                .And(TheSellerHas_Gold, 1000L)
                .WhenAsync(TheSellerListsTheWeapon)
                .ThenAsync(TheListedWeaponShouldHaveAnOptionOfValue_Async, 7)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CollectingUnsoldEquipmentKeepsItsOptions()
        {
            await new Spec("Collecting unsold equipment keeps its options")
                .GivenAsync(AWeaponListingWithMaximumDamage_, (short)123)
                .AndAsync(TheListedWeaponHasAnOptionOfValue_, 7)
                .WhenAsync(TheSellerCollects)
                .ThenAsync(TheSellersWeaponShouldHaveAnOptionOfValue_Async, 7)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SellerCanCollectASoldOutListing()
        {
            await new Spec("Seller can collect a sold out listing")
                .GivenAsync(AListingOf_At_, (short)10, 50L)
                .And(TheBuyerHas_Gold, 1000L)
                .AndAsync(TheBuyerBuys_, (short)10)
                .WhenAsync(TheSellerCollects)
                .Then(TheSellerShouldHave_Gold, 475L)
                .And(TheListingShouldBeGone)
                .And(TheBuyerShouldHold_Items, 10)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CollectingPaysTaxesOnLargeSales()
        {
            await new Spec("Collecting pays taxes on large sales")
                .GivenAsync(AListingOf_At_, (short)2, 500_000L)
                .And(TheBuyerHas_Gold, 500_000L)
                .AndAsync(TheBuyerBuys_, (short)1)
                .WhenAsync(TheSellerCollects)
                .Then(TheSellerShouldHave_Gold, 475_000L)
                .And(TheSellerShouldHold_Items, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CollectingPaysForASaleThatLandsAfterTheListingWasRead()
        {
            await new Spec("Collecting pays for a sale that lands after the listing was read")
                .GivenAsync(AListingOf_At_, (short)10, 50L)
                .And(TheBuyerHas_Gold, 1000L)
                .AndAsync(ASaleLandsUnseenByTheSeller)
                .WhenAsync(TheSellerCollects)
                .Then(TheSellerShouldHave_Gold, 47L)
                .And(TheSellerShouldHold_Items, 9)
                .And(TheListingShouldBeGone)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CollectingIsDecidedBySellerIdNotName()
        {
            await new Spec("Collecting is decided by seller id not name")
                .GivenAsync(AListingOf_At_, (short)10, 50L)
                .And(TheListingShowsTheBuyersName)
                .WhenAsync(TheBuyerCollects)
                .Then(TheBuyerShouldHave_Gold, 0L)
                .And(TheBuyerShouldHold_Items, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingOwnListingIsDecidedBySellerIdNotName()
        {
            await new Spec("Buying own listing is decided by seller id not name")
                .GivenAsync(AListingOf_At_, (short)10, 50L)
                .And(TheListingShowsAnotherSellerName)
                .And(TheSellerHas_Gold, 1000L)
                .WhenAsync(TheSellerBuysOwnListing)
                .Then(TheSellerShouldHave_Gold, 1000L)
                .And(TheListingShouldHold_, (short)10)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChangingPriceIsDecidedBySellerIdNotName()
        {
            await new Spec("Changing price is decided by seller id not name")
                .GivenAsync(AListingOf_At_, (short)10, 50L)
                .And(TheListingShowsTheBuyersName)
                .WhenAsync(TheBuyerChangesThePriceTo_, 5L)
                .Then(TheListingPriceShouldBe_, 50L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingAtAPriceChangedSinceItWasReadIsRejected()
        {
            await new Spec("Buying at a price changed since it was read is rejected")
                .GivenAsync(AListingOf_At_, (short)10, 50L)
                .And(TheBuyerHas_Gold, 1000L)
                .AndAsync(TheBuyerReadsTheListingBeforeThePriceBecomes_, 90L)
                .WhenAsync(TheBuyerBuysOneAtTheReadPrice)
                .Then(TheBuyerShouldHave_Gold, 1000L)
                .And(TheBuyerShouldHold_Items, 0)
                .And(TheListingShouldHold_, (short)10)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ListingPartOfAStackListsTheListedAmount()
        {
            await new Spec("Listing part of a stack lists the listed amount")
                .Given(TheSellerHolds_Items, (short)99)
                .And(TheSellerHas_Gold, 1000L)
                .WhenAsync(TheSellerLists_, (short)50)
                .Then(TheSellerShouldHold_Items, 49)
                .And(TheSellersListingShouldHold_, (short)50)
                .And(TheListedInstanceShouldNotBeTheSellersStack)
                .And(BuyersShouldSee_Listings, 1)
                .ExecuteAsync();
        }

        private BazaarDesk Desk => World.Create<BazaarDesk>();

        private async Task AListingOf_At_(short amount, long price) =>
            _listingId = await _master.ListAsync(_seller.Character.CharacterId, ItemVNum,
                amount, price);

        private async Task AWeaponListingWithMaximumDamage_(short damage) =>
            _listingId = await _master.ListAsync(new WearableInstanceDto
            {
                Id = Guid.NewGuid(), ItemVNum = 1, Amount = 1, Upgrade = 5, DamageMaximum = damage
            }, _seller.Character.CharacterId, 50);

        private void TheListingReachesTheBuyerAsTheBaseItemType()
        {
            var link = _master.Registry.GetById(_listingId).NotNull();
            var copy = new BazaarLink
            {
                SellerName = link.SellerName,
                BazaarItem = link.BazaarItem,
                ItemInstance = new ItemInstanceDto
                {
                    Id = link.ItemInstance.Id, ItemVNum = link.ItemInstance.ItemVNum, Amount = link.ItemInstance.Amount,
                    Upgrade = link.ItemInstance.Upgrade
                }
            };
            _hub.Get = () => new List<BazaarLink> { copy };
        }

        private async Task TheListedWeaponHasAnOptionOfValue_(int value)
        {
            var weapon = _master.Registry.GetById(_listingId).NotNull().ItemInstance.Id;
            await World.EquipmentOptionDao.TryInsertOrUpdateAsync(new EquipmentOptionDto
            {
                Id = Guid.NewGuid(), WearableInstanceId = weapon, Level = 1, Type = 1, Value = value
            }).OrThrowAsync();
        }

        private async Task TheSellerHoldsAWeaponWithAnOptionOfValue_(int value)
        {
            var weapon = World.GenerateItemProvider().Create(1, 1);
            weapon.Id = Guid.NewGuid();
            weapon.Item.IsSoldable = true;
            World.InventoryService.AddItemToPocket(_seller.Character,
                InventoryItemInstance.Create(weapon, _seller.Character.CharacterId), NoscorePocketType.Equipment, 0);
            await World.EquipmentOptionDao.TryInsertOrUpdateAsync(new EquipmentOptionDto
            {
                Id = Guid.NewGuid(), WearableInstanceId = weapon.Id, Level = 1, Type = 1, Value = value
            }).OrThrowAsync();
        }

        private Task TheSellerListsTheWeapon() =>
            Desk.ListAsync(_seller, new CRegPacket
                {
                    Type = 0, Inventory = (byte)PocketType.Equipment, Slot = 0, Amount = 1, Price = 10,
                    Durability = BazaarListingDuration.OneDay, IsPackage = false, Taxe = 0
                });

        private async Task TheListedWeaponShouldHaveAnOptionOfValue_Async(int value)
        {
            var listed = _master.Registry.GetBySellerId(_seller.Character.CharacterId).Single().ItemInstance.Id;
            Assert.AreEqual(value, (await World.EquipmentOptionDao.Where(o => o.WearableInstanceId == listed).ToListAsync()).Single().Value);
        }

        private Task TheBuyersWeaponShouldHaveAnOptionOfValue_Async(int value) => WeaponShouldHaveAnOptionOfValueAsync(_buyer, value);

        private Task TheSellersWeaponShouldHaveAnOptionOfValue_Async(int value) => WeaponShouldHaveAnOptionOfValueAsync(_seller, value);

        private async Task WeaponShouldHaveAnOptionOfValueAsync(ClientSession session, int value)
        {
            var weapon = session.Character.Inventory.Values.Single(i => i.ItemInstance.ItemVNum == 1).ItemInstanceId;
            Assert.AreEqual(value, (await World.EquipmentOptionDao.Where(o => o.WearableInstanceId == weapon).ToListAsync()).Single().Value);
        }

        private void TheBuyersWeaponShouldHaveMaximumDamage_(short damage)
        {
            var weapon = _buyer.Character.Inventory.Values.Single(i => i.ItemInstance.ItemVNum == 1).ItemInstance;
            Assert.IsInstanceOfType<NosCore.GameObject.Services.ItemGenerationService.Item.WearableInstance>(weapon);
            Assert.AreEqual(damage, ((NosCore.GameObject.Services.ItemGenerationService.Item.WearableInstance)weapon).DamageMaximum);
        }

        private void TheListingShowsAnotherSellerName() => _master.Registry.GetById(_listingId).NotNull().SellerName = "someone else";

        private void TheListingShowsTheBuyersName() => _master.Registry.GetById(_listingId).NotNull().SellerName = _buyer.Character.Name;

        private void TheBuyerHas_Gold(long gold) => _buyer.Character.Gold = gold;

        private void TheSellerHas_Gold(long gold) => _seller.Character.Gold = gold;

        private void TheThirdCharacterHas_Gold(long gold) => _third.Character.Gold = gold;

        private void TheSellerHolds_Items(short amount)
        {
            var item = World.GenerateItemProvider().Create(ItemVNum, amount);
            item.Id = Guid.NewGuid();
            item.Item.IsSoldable = true;
            World.InventoryService.AddItemToPocket(_seller.Character,
                InventoryItemInstance.Create(item, _seller.Character.CharacterId), NoscorePocketType.Main, 0);
        }

        private Task TheBuyerBuys_(short amount) =>
            BuyAsync(_buyer, amount, _master.Registry.GetById(_listingId).NotNull().BazaarItem.Price);

        private Task BuyAsync(ClientSession session, short amount, long price) =>
            Desk.BuyAsync(session, new CBuyPacket
            {
                BazaarId = _listingId, Amount = amount, Price = price, VNum = ItemVNum
            });

        private Task TheBuyerBuysOneAtTheReadPrice() => BuyAsync(_buyer, 1, 50);

        private Task TheSellerBuysOwnListing() => BuyAsync(_seller, 1, 50);

        private Task TheSellerCollects() =>
            Desk.ClaimAsync(_seller, new CScalcPacket { BazaarId = _listingId, VNum = ItemVNum });

        private Task TheBuyerCollects() =>
            Desk.ClaimAsync(_buyer, new CScalcPacket { BazaarId = _listingId, VNum = ItemVNum });

        private Task TheBuyerChangesThePriceTo_(long price) =>
            Desk.ChangePriceAsync(_buyer, new CModPacket { BazaarId = _listingId, Amount = 10, NewPrice = price, VNum = ItemVNum });

        private Task TheSellerLists_(short amount) =>
            Desk.ListAsync(_seller, new CRegPacket
                {
                    Type = 0, Inventory = (byte)PocketType.Main, Slot = 0, Amount = amount, Price = 10,
                    Durability = BazaarListingDuration.OneDay, IsPackage = false, Taxe = 0
                });

        private async Task ASaleLandsUnseenByTheSeller()
        {
            var stale = Copy(_master.Registry.GetById(_listingId).NotNull());
            await BuyAsync(_buyer, 1, 50);
            _hub.Get = () => [stale];
        }

        private async Task TheBuyerReadsTheListingBeforeThePriceBecomes_(long price)
        {
            var stale = Copy(_master.Registry.GetById(_listingId).NotNull());
            await World.Create<BazaarListingService>().ChangePriceAsync(_listingId, _seller.Character.CharacterId, price);
            await _master.Hub.RefreshBazaarAsync(_listingId);
            _hub.Get = () => [stale];
        }

        private static BazaarLink Copy(BazaarLink link) => new()
        {
            SellerName = link.SellerName,
            BazaarItem = link.BazaarItem,
            ItemInstance = new ItemInstanceDto { Id = link.ItemInstance.Id, ItemVNum = link.ItemInstance.ItemVNum, Amount = link.ItemInstance.Amount }
        };

        private void TheBuyerShouldHold_Items(int amount) =>
            Assert.AreEqual(amount, _buyer.Character.Inventory.CountItem(ItemVNum));

        private void TheSellerShouldHold_Items(int amount) =>
            Assert.AreEqual(amount, _seller.Character.Inventory.CountItem(ItemVNum));

        private void TheBuyerShouldHave_Gold(long gold) => Assert.AreEqual(gold, _buyer.Character.Gold);

        private void TheSellerShouldHave_Gold(long gold) => Assert.AreEqual(gold, _seller.Character.Gold);

        private void TheListingShouldHold_(short amount) =>
            Assert.AreEqual(amount, _master.Registry.GetById(_listingId)?.ItemInstance?.Amount);

        private void TheListingShouldBeGone() => Assert.IsNull(_master.Registry.GetById(_listingId));

        private void TheListingPriceShouldBe_(long price) =>
            Assert.AreEqual(price, _master.Registry.GetById(_listingId)?.BazaarItem?.Price);

        private void TheSellersListingShouldHold_(short amount) =>
            Assert.AreEqual(amount, _master.Registry.GetBySellerId(_seller.Character.CharacterId).Single().ItemInstance?.Amount);

        private void TheListedInstanceShouldNotBeTheSellersStack()
        {
            var listed = _master.Registry.GetBySellerId(_seller.Character.CharacterId).Single().ItemInstance.Id;
            Assert.IsTrue(_seller.Character.Inventory.Values.All(i => i.ItemInstanceId != listed));
        }

        private void BuyersShouldSee_Listings(int count) =>
            Assert.AreEqual(count, _master.Query.GetBazaar(-1, null, null, null, null, null, null, null, null).Count);

        private void TheSellerShouldHave_Listings(int count) =>
            Assert.AreEqual(count, _master.Registry.GetBySellerId(_seller.Character.CharacterId).Count());

        // Forwards to the master, except where a test answers with a listing read before it changed.
        private sealed class StaleHub(IBazaarHub inner) : IBazaarHub
        {
            public Func<List<BazaarLink>>? Get { get; set; }

            public Task<List<BazaarLink>> GetBazaar(long id, byte? index, byte? pageSize, BazaarListType? typeFilter,
                byte? subTypeFilter, byte? levelFilter, byte? rareFilter, byte? upgradeFilter, long? sellerFilter) =>
                Get != null
                    ? Task.FromResult(Get())
                    : inner.GetBazaar(id, index, pageSize, typeFilter, subTypeFilter, levelFilter, rareFilter,
                        upgradeFilter, sellerFilter);

            public Task<List<BazaarLink>> SearchBazaarAsync(BazaarSearch search) => inner.SearchBazaarAsync(search);

            public Task<bool> RefreshBazaarAsync(long id) => inner.RefreshBazaarAsync(id);
        }
    }
}
