//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.BazaarService;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Bazaar;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.BazaarService
{
    [TestClass]
    public class BazaarClaimTests
    {
        private TestWorld World;
        private Mock<IBazaarHub> BazaarHttpClient;
        private BazaarDesk Trade;
        private Mock<IBazaarListingService> Listings;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            BazaarHttpClient = World.Freeze<Mock<IBazaarHub>>();
            BazaarHttpClient.Setup(b => b.GetBazaar(-1, It.IsAny<byte?>(), It.IsAny<byte?>(), It.IsAny<BazaarListType?>(),
                It.IsAny<byte?>(), It.IsAny<byte?>(), It.IsAny<byte?>(), It.IsAny<byte?>(), It.IsAny<long?>())).ReturnsAsync(new List<BazaarLink>());
            BazaarHttpClient.Setup(b => b.SearchBazaarAsync(It.IsAny<BazaarSearch>())).ReturnsAsync(new List<BazaarLink>());
            Listings = World.Freeze<Mock<IBazaarListingService>>();
            Trade = World.Create<BazaarDesk>();

            var ownListing = new BazaarLink
            {
                SellerName = Session.Character.Name,
                BazaarItem = new BazaarItemDto { Price = 50, Amount = 1, SellerId = Session.Character.CharacterId },
                ItemInstance = new ItemInstanceDto { ItemVNum = 1012, Amount = 0 }
            };
            BazaarHttpClient.Setup(b => b.GetBazaar(0, null, null, null, null, null, null, null, null)).ReturnsAsync(
                new List<BazaarLink>() { ownListing });
            var characterId = Session.Character.CharacterId;
            Listings.Setup(b => b.CollectAsync(0, characterId))
                .ReturnsAsync(new BazaarCollection(ownListing.BazaarItem, null, 1, 45, 5));
            BazaarHttpClient.Setup(b => b.GetBazaar(2, null, null, null, null, null, null, null, null)).ReturnsAsync(
                new List<BazaarLink>() {new BazaarLink
                {
                    SellerName = "test",
                    BazaarItem = new BazaarItemDto { Price = 60, Amount = 1, SellerId = Session.Character.CharacterId + 1 },
                    ItemInstance = new ItemInstanceDto { ItemVNum = 1012, Amount = 0 }
                }});
            BazaarHttpClient.Setup(b => b.GetBazaar(1, null, null, null, null, null, null, null, null)).ReturnsAsync(new List<BazaarLink>());
        }

        [TestMethod]
        public async Task RetrievingNonExistentItemShouldReturnZeroPrice()
        {
            await new Spec("Retrieving non existent item should return zero price")
                .WhenAsync(RetrievingNonExistentItem)
                .Then(ShouldReceiveZeroPriceResponse)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RetrievingOtherSellersItemShouldReturnZeroPrice()
        {
            await new Spec("Retrieving other sellers item should return zero price")
                .WhenAsync(RetrievingOtherSellersItem)
                .Then(ShouldReceiveZeroPriceResponse)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RetrievingWhenInventoryFullShouldStillReturnPrice()
        {
            await new Spec("Retrieving when inventory full should still return price")
                .Given(InventoryIsFull)
                .WhenAsync(RetrievingOwnItem)
                .Then(ShouldReceivePriceOf_, 50)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RetrievingWhenAtMaxGoldShouldShowError()
        {
            await new Spec("Retrieving when at max gold should show error")
                .Given(CharacterHasMaxGold)
                .WhenAsync(RetrievingOwnItem)
                .Then(ShouldReceiveMaxGoldMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RetrievingSoldItemShouldSucceed()
        {
            await new Spec("Retrieving sold item should succeed")
                .WhenAsync(RetrievingOwnItem)
                .Then(ShouldReceiveTotalOf_, 50)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALargeSaleShowsItsWholeFee()
        {
            var characterId = Session.Character.CharacterId;
            Listings.Setup(b => b.CollectAsync(0, characterId)).ReturnsAsync(new BazaarCollection(
                new BazaarItemDto { Price = 1_000_000, Amount = 1, SellerId = characterId }, null, 1, 950_000, 50_000));

            await RetrievingOwnItem();

            var shown = Session.LastPackets.OfType<RCScalcPacket>().Single();
            Assert.AreEqual((50_000L, 1_000_000L), (shown.Taxes, shown.Total));
        }

        [TestMethod]
        public async Task ASoldOutListingOnlyTellsTheGoldItEarned()
        {
            await RetrievingOwnItem();

            CollectionAssert.AreEqual(new[] { Game18NConstString.PurchaseCompletedWithGoldUsed }, ClaimLines());
        }

        [TestMethod]
        public async Task ItemsHandedBackAreInTheBagBeforeTheyAreAnnounced()
        {
            BazaarHttpClient.Setup(b => b.GetBazaar(3, null, null, null, null, null, null, null, null))
                .ReturnsAsync(new List<BazaarLink> { StockedListing() });
            Listings.Setup(b => b.CollectAsync(3, It.IsAny<long>()))
                .ReturnsAsync(new BazaarCollection(StockedListing().BazaarItem, World.GenerateItemProvider().Create(1012, 2), 0, 0, 0));

            await RetrievingListing_Async(3);

            CollectionAssert.AreEqual(new[] { Game18NConstString.PurchaseCompleted, Game18NConstString.PurchaseCompletedWithGoldUsed }, ClaimLines());
            CollectionAssert.AreEqual(
                new[] { typeof(IvnPacket), typeof(SayiPacket), typeof(GoldPacket), typeof(SayiPacket), typeof(RCScalcPacket) },
                Session.LastPackets.OfType<IPacket>().Where(p => p is IvnPacket or SayiPacket or GoldPacket or RCScalcPacket).Select(p => p.GetType()).ToList());
        }

        private Game18NConstString[] ClaimLines() => Session.LastPackets.OfType<SayiPacket>().Select(p => p.Message).ToArray();

        private void NoPacketShouldBeSent()
        {
            Assert.IsNull(Session.LastPackets.FirstOrDefault());
        }

        private async Task RetrievingNonExistentItem()
        {
            await Trade.ClaimAsync(Session, new CScalcPacket
            {
                BazaarId = 1, Price = 50, Amount = 1, VNum = 1012
            });
        }

        private void ShouldReceiveZeroPriceResponse()
        {
            var packet = (RCScalcPacket?)Session.LastPackets.FirstOrDefault(s => s is RCScalcPacket);
            Assert.AreEqual(0, packet?.Price);
        }

        private async Task RetrievingOtherSellersItem()
        {
            await Trade.ClaimAsync(Session, new CScalcPacket
            {
                BazaarId = 2, Price = 50, Amount = 1, VNum = 1012
            });
        }

        private void InventoryIsFull()
        {
            var guid1 = Guid.NewGuid();
            var guid2 = Guid.NewGuid();
            World.InventoryService.AddItemToPocket(Session.Character,
                new InventoryItemInstance(new ItemInstance(new Item() { VNum = 1012 }) { Amount = 999, Id = guid2 })
                {
                    Id = guid2, Slot = 0, Type = NoscorePocketType.Main,
                });
            World.InventoryService.AddItemToPocket(Session.Character, new InventoryItemInstance(
                new ItemInstance(new Item() { VNum = 1012 }) { Amount = 999, Id = guid1 })
            {
                Id = guid1, Slot = 1, Type = NoscorePocketType.Main
            });
        }

        private async Task RetrievingOwnItem()
        {
            await Trade.ClaimAsync(Session, new CScalcPacket
            {
                BazaarId = 0, Price = 50, Amount = 1, VNum = 1012
            });
        }

        private void ShouldReceivePriceOf_(int value)
        {
            var packet = (RCScalcPacket?)Session.LastPackets.FirstOrDefault(s => s is RCScalcPacket);
            Assert.AreEqual(value, packet?.Price);
        }

        private void CharacterHasMaxGold()
        {
            Session.Character.Gold = World.WorldConfiguration.Value.MaxGoldAmount;
        }

        private void ShouldReceiveMaxGoldMessage()
        {
            var packet = (MsgiPacket?)Session.LastPackets.FirstOrDefault(s => s is MsgiPacket);
            Assert.AreEqual(Game18NConstString.MaxGoldReached, packet?.Message);
        }

        private void ShouldReceiveTotalOf_(int value)
        {
            var packet = (RCScalcPacket?)Session.LastPackets.FirstOrDefault(s => s is RCScalcPacket);
            Assert.AreEqual(value, packet?.Total);
        }
            private BazaarLink StockedListing() => new()
        {
            SellerName = Session.Character.Name,
            BazaarItem = new BazaarItemDto { Price = 70, Amount = 2, SellerId = Session.Character.CharacterId },
            ItemInstance = new ItemInstanceDto { ItemVNum = 1012, Amount = 2 }
        };

        private Task RetrievingListing_Async(long bazaarId) =>
            Trade.ClaimAsync(Session, new CScalcPacket { BazaarId = bazaarId, Price = 70, Amount = 2, VNum = 1012 });

        private void TheFailureLineShouldShowTheListing()
        {
            PacketAssert.AreEqual(new RCScalcPacket
            {
                Type = VisualType.Player, Price = 70, RemainingAmount = 0, Amount = 2, Taxes = 0, Total = 0, ItemVNum = 1012
            }, Session.LastPackets.OfType<RCScalcPacket>().Single());
        }

        [TestMethod]
        public async Task UnsoldItemsNeedRoomInTheBag()
        {
            BazaarHttpClient.Setup(b => b.GetBazaar(3, null, null, null, null, null, null, null, null))
                .ReturnsAsync(new List<BazaarLink> { StockedListing() });
            Listings.Setup(b => b.CollectAsync(3, It.IsAny<long>()))
                .ReturnsAsync(new BazaarCollection(StockedListing().BazaarItem, World.GenerateItemProvider().Create(1012, 2), 0, 0, 0));
            InventoryIsFull();

            await RetrievingListing_Async(3);

            Assert.AreEqual(Game18NConstString.NotEnoughSpace, Session.LastPackets.OfType<InfoiPacket>().Single().Message);
            TheFailureLineShouldShowTheListing();
        }

        [TestMethod]
        public async Task AClaimOfAChangedListingPaysNothing()
        {
            BazaarHttpClient.Setup(b => b.GetBazaar(3, null, null, null, null, null, null, null, null))
                .ReturnsAsync(new List<BazaarLink> { StockedListing() });
            var gold = Session.Character.Gold;

            await RetrievingListing_Async(3);

            TheFailureLineShouldShowTheListing();
            Assert.AreEqual(gold, Session.Character.Gold);
        }
    }
}
