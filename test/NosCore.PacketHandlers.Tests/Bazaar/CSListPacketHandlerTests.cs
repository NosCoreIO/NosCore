//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.GameObject.Services.BazaarService;
using NosCore.Data.Dto;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.PacketHandlers.Bazaar;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Auction;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD.Steps;
using SpecLight;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Bazaar
{
    [TestClass]
    public class CSListPacketHandlerTests
    {
        private TestWorld World;
        private Mock<IBazaarHub> BazaarHub;
        private ClientSession Session;
        private List<BazaarLink> Listings = new();
        private long? SellerFilter;
        private byte? RequestedPage;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            World.UseReal<IBazaarListingInfoService, BazaarListingInfoService>();
            Session.WithNpcAt(100, 1, 1);
            Session.WithWindowOpenedAt(100, NpcDialogWindow.Bazaar);
            BazaarHub = World.Freeze<Mock<IBazaarHub>>();
            BazaarHub.Setup(b => b.GetBazaar(It.IsAny<long>(), It.IsAny<byte?>(), It.IsAny<byte?>(),
                    It.IsAny<BazaarListType?>(), It.IsAny<byte?>(), It.IsAny<byte?>(), It.IsAny<byte?>(),
                    It.IsAny<byte?>(), It.IsAny<long?>()))
                .Callback((long _, byte? index, byte? _, BazaarListType? _, byte? _, byte? _, byte? _, byte? _,
                    long? seller) =>
                {
                    RequestedPage = index;
                    SellerFilter = seller;
                })
                .ReturnsAsync(() => Listings);
        }

        [TestMethod]
        public async Task ListingOwnSalesAsksOnlyForTheCharactersListings()
        {
            await new Spec("Listing own sales asks the master only for the character's listings on that page")
                .WhenAsync(ListingPage2)
                .Then(TheMasterIsAskedForTheCharactersListingsOnPage2)
                .And(AnEmptyPage2IsSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AListingStillRunningIsOnSale()
        {
            await new Spec("A listing still running with stock left is on sale")
                .Given(AListingStartedAnHourAgoForTwoHours_WithSold_, 1)
                .WhenAsync(ListingAllSales)
                .Then(TheListingIs_With_MinutesLeft, BazaarStatusType.OnSale, 60L)
                .And(TheListingShowsItsSaleDetails)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AListingWithEverythingSoldIsSold()
        {
            await new Spec("A listing whose whole stock sold is shown as sold")
                .Given(AListingStartedAnHourAgoForTwoHours_WithSold_, 5)
                .WhenAsync(ListingAllSales)
                .Then(TheListingIs_With_MinutesLeft, BazaarStatusType.Solded, 60L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnExpiredListingCountsDownTheWeekToCollectIt()
        {
            await new Spec("An expired listing counts down the week left to collect it")
                .Given(AListingThatExpiredAnHourAgo_UsingAMedal, false)
                .WhenAsync(ListingAllSales)
                .Then(TheListingIs_With_MinutesLeft, BazaarStatusType.DelayExpired,
                    (long)(Duration.FromDays(7) - Duration.FromHours(1)).TotalMinutes)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnExpiredMedalListingCountsDownTheMonthToCollectIt()
        {
            await new Spec("An expired listing put up with a medal counts down thirty days to collect it")
                .Given(AListingThatExpiredAnHourAgo_UsingAMedal, true)
                .WhenAsync(ListingAllSales)
                .Then(TheListingIs_With_MinutesLeft, BazaarStatusType.DelayExpired,
                    (long)(Duration.FromDays(30) - Duration.FromHours(1)).TotalMinutes)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheFilterHidesListingsInAnotherState()
        {
            await new Spec("Filtering on sold listings hides the ones still on sale")
                .Given(AListingStartedAnHourAgoForTwoHours_WithSold_, 1)
                .WhenAsync(ListingOnly_, BazaarStatusType.Solded)
                .Then(AnEmptyPageIsSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheFilterKeepsListingsInThatState()
        {
            await new Spec("Filtering on listings on sale keeps the ones on sale")
                .Given(AListingStartedAnHourAgoForTwoHours_WithSold_, 1)
                .WhenAsync(ListingOnly_, BazaarStatusType.OnSale)
                .Then(TheListingIs_With_MinutesLeft, BazaarStatusType.OnSale, 60L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ListingWithoutTheBazaarOpenSendsNothing()
        {
            await new Spec("Listing own sales without the bazaar window open sends nothing")
                .Given(AListingStartedAnHourAgoForTwoHours_WithSold_, 1)
                .And(NoBazaarWindowIsOpen)
                .WhenAsync(ListingAllSales)
                .Then(TheMasterIsNotAsked)
                .And(NoListIsSent)
                .ExecuteAsync();
        }

        private void AListingStartedAnHourAgoForTwoHours_WithSold_(int sold)
        {
            Listings.Add(Listing(World.Clock.GetCurrentInstant() - Duration.FromHours(1), 2, sold, false));
        }

        private void AListingThatExpiredAnHourAgo_UsingAMedal(bool medal)
        {
            Listings.Add(Listing(World.Clock.GetCurrentInstant() - Duration.FromHours(3), 2, 0, medal));
        }

        private BazaarLink Listing(Instant start, byte hours, int sold, bool medal) => new()
        {
            SellerName = Session.Character.Name,
            BazaarItem = new BazaarItemDto
            {
                BazaarItemId = 7,
                SellerId = Session.Character.CharacterId,
                Price = 50,
                Amount = 5,
                IsPackage = true,
                MedalUsed = medal,
                DateStart = start,
                Duration = hours,
            },
            ItemInstance = new ItemInstanceDto { ItemVNum = 1012, Amount = (short)(5 - sold), Rare = 3, Upgrade = 4 },
        };

        private void NoBazaarWindowIsOpen() => Session.Character.NpcDialog = null;

        private Task ListingPage2() =>
            World.Create<CSListPacketHandler>().ExecuteAsync(new CSListPacket { Index = 2 }, Session);

        private Task ListingAllSales() => ListingOnly_(BazaarStatusType.Default);

        private Task ListingOnly_(BazaarStatusType filter) =>
            World.Create<CSListPacketHandler>().ExecuteAsync(new CSListPacket { Index = 0, Filter = filter }, Session);

        private RcsListPacket SentList() =>
            Session.LastPackets.OfType<RcsListPacket>().Single();

        private void TheMasterIsAskedForTheCharactersListingsOnPage2()
        {
            Assert.AreEqual(Session.Character.CharacterId, SellerFilter);
            Assert.AreEqual((byte)2, RequestedPage);
        }

        private void AnEmptyPage2IsSent()
        {
            var list = SentList();
            Assert.AreEqual(2, list.PageNumber);
            Assert.AreEqual(0, list.Items.NotNull().Count);
        }

        private void AnEmptyPageIsSent() => Assert.AreEqual(0, SentList().Items.NotNull().Count);

        private void TheListingIs_With_MinutesLeft(BazaarStatusType status, long minutes)
        {
            var listing = SentList().Items.NotNull().Single().NotNull();
            Assert.AreEqual(status, listing.Status);
            Assert.AreEqual(minutes, listing.MinutesLeft);
        }

        private void TheListingShowsItsSaleDetails()
        {
            var listing = SentList().Items.NotNull().Single().NotNull();
            Assert.AreEqual(7, listing.AuctionId);
            Assert.AreEqual(Session.Character.CharacterId, listing.OwnerId);
            Assert.AreEqual(1012, listing.ItemId);
            Assert.AreEqual(1, listing.SoldAmount);
            Assert.AreEqual(5, listing.Amount);
            Assert.IsTrue(listing.IsPackage);
            Assert.AreEqual(50, listing.Price);
            Assert.IsFalse(listing.IsSellerUsingMedal);
            Assert.AreEqual(3, listing.Rarity);
            Assert.AreEqual(4, listing.Upgrade);
        }

        private void TheMasterIsNotAsked() =>
            BazaarHub.Verify(b => b.GetBazaar(It.IsAny<long>(), It.IsAny<byte?>(), It.IsAny<byte?>(),
                It.IsAny<BazaarListType?>(), It.IsAny<byte?>(), It.IsAny<byte?>(), It.IsAny<byte?>(),
                It.IsAny<byte?>(), It.IsAny<long?>()), Times.Never);

        private void NoListIsSent() => Assert.IsFalse(Session.LastPackets.OfType<RcsListPacket>().Any());
    }
}
