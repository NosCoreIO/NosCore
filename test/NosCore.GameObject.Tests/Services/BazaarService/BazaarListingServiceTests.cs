//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.GameObject.Services.BazaarService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BazaarService
{
    [TestClass]
    public class BazaarListingServiceTests
    {
        private const long Seller = 1;
        private const long Buyer = 2;
        private const short Potion = 1012;
        private const long Price = 50;
        private const int Day = 24;
        private const int Week = 7 * Day;

        private TestWorld World;
        private BazaarTestMaster Master;
        private IBazaarListingService Listings;
        private long ListingId;
        private Guid InstanceId;
        private IItemInstance? Bought;
        private BazaarCollection? Collected;
        private bool Changed;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Master = World.Create<BazaarTestMaster>();
            Listings = World.Create<BazaarListingService>();
        }

        [TestMethod]
        public async Task ABuyTakesTheAmountFromTheListing()
        {
            await new Spec("A buy hands over the amount bought and leaves the rest listed")
                .GivenAsync(AListingOf_, (short)10)
                .WhenAsync(TheBuyerBuys_, (short)3)
                .Then(TheBuyerGets_, (short)3)
                .AndAsync(TheListingHolds_, (short)7)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow((short)0, DisplayName = "none")]
        [DataRow((short)-1, DisplayName = "less than none")]
        [DataRow((short)11, DisplayName = "more than are left")]
        public async Task ABuyOfAnAmountTheListingCannotGiveIsRefused(short amount)
        {
            await new Spec("A buy of an amount the listing cannot give is refused")
                .GivenAsync(AListingOf_, (short)10)
                .WhenAsync(TheBuyerBuys_, amount)
                .Then(TheBuyIsRefused)
                .AndAsync(TheListingHolds_, (short)10)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASellerCannotBuyTheirOwnListing()
        {
            await new Spec("A seller cannot buy their own listing")
                .GivenAsync(AListingOf_, (short)10)
                .WhenAsync(_BuysAt_, Seller, Price)
                .Then(TheBuyIsRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABuyAtAPriceSinceChangedIsRefused()
        {
            await new Spec("A buy at a price the seller has since changed is refused")
                .GivenAsync(AListingOf_, (short)10)
                .AndAsync(TheSellerChangesThePriceTo_, 80L)
                .WhenAsync(_BuysAt_, Buyer, Price)
                .Then(TheBuyIsRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APackageIsOnlySoldWhole()
        {
            await new Spec("A package is only sold whole")
                .GivenAsync(APackageOf_, (short)10)
                .WhenAsync(TheBuyerBuys_, (short)9)
                .Then(TheBuyIsRefused)
                .AndAsync(TheBuyerBuys_, (short)10)
                .And(TheBuyerGets_, (short)10)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnExpiredListingCannotBeBought()
        {
            await new Spec("An expired listing cannot be bought")
                .GivenAsync(AListingOf_, (short)10)
                .And(_HoursPass, 25)
                .WhenAsync(TheBuyerBuys_, (short)3)
                .Then(TheBuyIsRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(1, true, DisplayName = "an hour before")]
        [DataRow(3, false, DisplayName = "an hour after")]
        public async Task ATimedItemIsSoldOnlyWhileItHasTimeLeft(int hours, bool sold)
        {
            await new Spec("A listed item with a usage time is sold only until that time runs out")
                .GivenAsync(ATimedItemListedThatRunsOutIn_Hours, 2)
                .And(_HoursPass, hours)
                .WhenAsync(TheBuyerBuys_, (short)1)
                .Then(TheItemWas_, sold)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CollectingPaysForWhatSoldAndReturnsTheRest()
        {
            await new Spec("Collecting pays for what sold, less the tax, returns the rest and closes the listing")
                .GivenAsync(AListingOf_, (short)10)
                .AndAsync(TheBuyerBuys_, (short)4)
                .WhenAsync(_Collects, Seller)
                .Then(TheSellerGets_GoldAnd_Items, 190L, (short)6)
                .AndAsync(TheListingIsGone)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CollectingASoldOutListingLeavesNoItemBehind()
        {
            await new Spec("Collecting a sold out listing returns no item and leaves no row behind")
                .GivenAsync(AListingOf_, (short)10)
                .AndAsync(TheBuyerBuys_, (short)10)
                .WhenAsync(_Collects, Seller)
                .Then(TheSellerGets_GoldAnd_Items, 475L, (short)0)
                .AndAsync(TheListingIsGone)
                .AndAsync(TheListedInstanceIsGone)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyTheSellerCanCollect()
        {
            await new Spec("Only the seller can collect")
                .GivenAsync(AListingOf_, (short)10)
                .WhenAsync(_Collects, Buyer)
                .Then(NothingIsCollected)
                .AndAsync(TheListingHolds_, (short)10)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AListingIsCollectedOnce()
        {
            await new Spec("A listing is collected once")
                .GivenAsync(AListingOf_, (short)10)
                .AndAsync(_Collects, Seller)
                .WhenAsync(_Collects, Seller)
                .Then(NothingIsCollected)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePriceChangesWhileNothingIsSold()
        {
            await new Spec("The price can be changed while nothing is sold")
                .GivenAsync(AListingOf_, (short)10)
                .WhenAsync(TheSellerChangesThePriceTo_, 80L)
                .Then(ThePriceChange_, true)
                .AndAsync(ThePriceIs_, 80L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePriceStaysOnceSomethingIsSold()
        {
            await new Spec("The price can no longer be changed once something is sold")
                .GivenAsync(AListingOf_, (short)10)
                .AndAsync(TheBuyerBuys_, (short)1)
                .WhenAsync(TheSellerChangesThePriceTo_, 80L)
                .Then(ThePriceChange_, false)
                .AndAsync(ThePriceIs_, Price)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(9, false, false, DisplayName = "nine without a medal")]
        [DataRow(10, false, true, DisplayName = "ten without a medal")]
        [DataRow(10, true, false, DisplayName = "ten with a medal")]
        [DataRow(100, true, true, DisplayName = "a hundred with a medal")]
        public async Task ASellerHasALimitOfListings(int listings, bool medal, bool atLimit)
        {
            for (var i = 0; i < listings; i++)
            {
                await Master.ListAsync(Seller, Potion, 1, Price);
            }

            Assert.AreEqual(atLimit, await Listings.IsAtLimitAsync(Seller, medal));
        }

        [TestMethod]
        [DataRow(Day + Week - 1, false, 1, DisplayName = "the last hour of the week")]
        [DataRow(Day + Week, false, 0, DisplayName = "a week after it expired")]
        [DataRow(Day + Week, true, 1, DisplayName = "a week after it expired, with a medal")]
        [DataRow(Day + 30 * Day, true, 0, DisplayName = "thirty days after it expired, with a medal")]
        public async Task AnUncollectedListingIsDeletedInTheEnd(int hours, bool medal, int left)
        {
            await new Spec("An expired listing waits a week for its seller, a month with a medal, and is then deleted")
                .GivenAsync(AListingPutUpWithAMedal_, medal)
                .And(_HoursPass, hours)
                .WhenAsync(UncollectedListingsAreDeleted)
                .Then(TheMasterShows_Listings, left)
                .AndAsync(TheDatabaseHolds_ListedItems, left)
                .ExecuteAsync();
        }

        private Task AListingOf_(short amount) => ListAsync(new ItemInstanceDto { ItemVNum = Potion, Amount = amount });

        private Task APackageOf_(short amount) => ListAsync(new ItemInstanceDto { ItemVNum = Potion, Amount = amount }, isPackage: true);

        private Task AListingPutUpWithAMedal_(bool medal) => ListAsync(new ItemInstanceDto { ItemVNum = Potion, Amount = 10 }, medal: medal);

        private Task ATimedItemListedThatRunsOutIn_Hours(int hours) => ListAsync(new ItemInstanceDto
        {
            ItemVNum = Potion, Amount = 1, ItemDeleteTime = World.Clock.GetCurrentInstant() + Duration.FromHours(hours)
        });

        private async Task ListAsync(ItemInstanceDto item, bool isPackage = false, bool medal = false)
        {
            item.Id = InstanceId = Guid.NewGuid();
            ListingId = await Master.ListAsync(item, Seller, Price, isPackage, medal);
        }

        private void _HoursPass(int hours) => World.Clock.Advance(Duration.FromHours(hours));

        private async Task TheBuyerBuys_(short amount) => Bought = await Listings.SellAsync(ListingId, Buyer, amount, Price);

        private async Task _BuysAt_(long buyer, long price) => Bought = await Listings.SellAsync(ListingId, buyer, 1, price);

        private async Task _Collects(long character) => Collected = await Listings.CollectAsync(ListingId, character);

        private async Task TheSellerChangesThePriceTo_(long price) => Changed = await Listings.ChangePriceAsync(ListingId, Seller, price);

        private Task UncollectedListingsAreDeleted() => Master.Service.DeleteUncollectedAsync();

        private void TheBuyerGets_(short amount)
        {
            Assert.AreEqual(amount, Bought?.Amount);
            Assert.AreNotEqual(InstanceId, Bought?.Id);
        }

        private void TheBuyIsRefused() => Assert.IsNull(Bought);

        private void TheItemWas_(bool sold) => Assert.AreEqual(sold, Bought != null);

        private void TheSellerGets_GoldAnd_Items(long gold, short items)
        {
            Assert.AreEqual(gold, Collected?.Gold);
            Assert.AreEqual(items, Collected?.Unsold?.Amount ?? 0);
        }

        private void NothingIsCollected() => Assert.IsNull(Collected);

        private void ThePriceChange_(bool applied) => Assert.AreEqual(applied, Changed);

        private async Task ThePriceIs_(long price) =>
            Assert.AreEqual(price, (await Master.BazaarItemDao.FirstOrDefaultAsync(s => s.BazaarItemId == ListingId))?.Price);

        private async Task TheListingHolds_(short amount) =>
            Assert.AreEqual(amount, (await Master.ItemInstanceDao.FirstOrDefaultAsync(s => s.Id == InstanceId))?.Amount);

        private async Task TheListingIsGone() =>
            Assert.IsNull(await Master.BazaarItemDao.FirstOrDefaultAsync(s => s.BazaarItemId == ListingId));

        private async Task TheListedInstanceIsGone() =>
            Assert.IsNull(await Master.ItemInstanceDao.FirstOrDefaultAsync(s => s.Id == InstanceId));

        private void TheMasterShows_Listings(int count) => Assert.AreEqual(count, Master.Registry.GetAll().Count());

        private async Task TheDatabaseHolds_ListedItems(int count) =>
            Assert.AreEqual(count, (await Master.ItemInstanceDao.LoadAllAsync()).Count);
    }
}
