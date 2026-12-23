//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Dao;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.BazaarService
{
    [TestClass]
    public class BazaarRegistryTests
    {
        private const short Potion = 1012;

        private TestWorld World;
        private BazaarTestMaster Master;
        private ClientSession Seller;
        private ClientSession OtherSeller;
        private long ListingId;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Master = World.Create<BazaarTestMaster>();
            Seller = await World.CreateSessionAsync();
            OtherSeller = await World.CreateSessionAsync();
        }

        [TestMethod]
        public async Task ListingsAreReadAtStartWithTheirSellersName()
        {
            await new Spec("Stored listings are read when the master starts, each with its seller's name")
                .GivenAsync(AListingOf_, (short)10)
                .And(TheMasterHasJustStarted)
                .WhenAsync(TheListingsAreRead)
                .Then(TheListingShows_Items, (short)10)
                .And(TheListingShowsTheSellersName)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARefreshShowsWhatIsStoredNow()
        {
            await new Spec("A refresh shows what is stored now")
                .GivenAsync(AListingOf_, (short)10)
                .AndAsync(TheStoredAmountBecomes_, (short)7)
                .WhenAsync(TheListingIsRefreshed)
                .Then(TheListingShows_Items, (short)7)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AListingNoLongerStoredStopsShowing()
        {
            await new Spec("A listing that is no longer stored stops showing once refreshed")
                .GivenAsync(AListingOf_, (short)10)
                .AndAsync(TheListingIsRemovedFromTheDatabase)
                .WhenAsync(TheListingIsRefreshed)
                .Then(NoListingShows)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EachSellerHasTheirOwnListings()
        {
            await new Spec("A seller's listings leave out those of others")
                .GivenAsync(AListingOf_, (short)10)
                .WhenAsync(AnotherSellerLists)
                .Then(TheSellerHasOnlyTheirOwn)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChangesTheMasterWasNotToldOfAreFound()
        {
            await new Spec("A new, a changed and a removed listing the master was not told of are all put right")
                .GivenAsync(AListingOf_, (short)10)
                .AndAsync(TheListingChangesUnannounced)
                .AndAsync(AnotherIsAddedUnannouncedAndAThirdRemoved)
                .WhenAsync(TheMasterLooksForMissedChanges)
                .Then(TheListingShows_Items, (short)7)
                .And(TheShownListingsAreTheStoredOnes)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARenamedSellersListingsTakeTheNewName()
        {
            await new Spec("The listings of a seller who changed name show the new one")
                .GivenAsync(AListingOf_, (short)10)
                .AndAsync(TheSellerIsRenamed_, "Renamed")
                .WhenAsync(TheMasterLooksForMissedChanges)
                .Then(TheListingShowsTheSeller_, "Renamed")
                .ExecuteAsync();
        }

        private async Task TheSellerIsRenamed_(string name)
        {
            var sellerId = Seller.Character.CharacterId;
            var seller = (await World.CharacterDao.FirstOrDefaultAsync(s => s.CharacterId == sellerId)).NotNull();
            seller.Name = name;
            await World.CharacterDao.TryInsertOrUpdateAsync(seller).OrThrowAsync();
        }

        private void TheListingShowsTheSeller_(string name) =>
            Assert.AreEqual(name, Master.Registry.GetById(ListingId)?.SellerName);

        private async Task AListingOf_(short amount) => ListingId = await Master.ListAsync(Seller.Character.CharacterId, Potion, amount, 50);

        private Task AnotherSellerLists() => Master.ListAsync(OtherSeller.Character.CharacterId, Potion, 1, 50);

        private void TheMasterHasJustStarted() => Master = World.Create<BazaarTestMaster>();

        private Task TheListingsAreRead() => Master.Registry.LoadAsync();

        private async Task TheStoredAmountBecomes_(short amount)
        {
            var item = (await Master.ItemInstanceDao.FirstOrDefaultAsync(s => s.ItemVNum == Potion)).NotNull();
            item.Amount = amount;
            await Master.ItemInstanceDao.TryInsertOrUpdateAsync(item).OrThrowAsync();
        }

        private async Task TheListingChangesUnannounced()
        {
            await TheStoredAmountBecomes_(7);
            var listing = (await Master.BazaarItemDao.FirstOrDefaultAsync(s => s.BazaarItemId == ListingId)).NotNull();
            listing.Revision++;
            await Master.BazaarItemDao.TryInsertOrUpdateAsync(listing).OrThrowAsync();
        }

        private async Task AnotherIsAddedUnannouncedAndAThirdRemoved()
        {
            var removed = await Master.ListAsync(Seller.Character.CharacterId, Potion, 1, 50);
            await Master.BazaarItemDao.TryDeleteAsync(removed).OrThrowAsync();
            await World.Create<BazaarTestMaster>().ListAsync(Seller.Character.CharacterId, Potion, 2, 50);
        }

        private async Task TheListingIsRemovedFromTheDatabase() => await Master.BazaarItemDao.TryDeleteAsync(ListingId).OrThrowAsync();

        private Task TheListingIsRefreshed() => Master.Hub.RefreshBazaarAsync(ListingId);

        private Task TheMasterLooksForMissedChanges() => Master.Service.RefreshMissedAsync();

        private void TheListingShows_Items(short amount) =>
            Assert.AreEqual(amount, Master.Registry.GetById(ListingId)?.ItemInstance.Amount);

        private void TheListingShowsTheSellersName() =>
            Assert.AreEqual(Seller.Character.Name, Master.Registry.GetById(ListingId)?.SellerName);

        private void NoListingShows() => Assert.AreEqual(0, Master.Registry.GetAll().Count());

        private void TheSellerHasOnlyTheirOwn() =>
            Assert.AreEqual(ListingId, Master.Registry.GetBySellerId(Seller.Character.CharacterId).Single().BazaarItem.BazaarItemId);

        private void TheShownListingsAreTheStoredOnes() => CollectionAssert.AreEquivalent(
            Master.BazaarItemDao.LoadAll().Select(s => s.BazaarItemId).ToList(),
            Master.Registry.GetAll().Select(s => s.BazaarItem.BazaarItemId).ToList());
    }
}
