//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.PacketHandlers.Bazaar;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Bazaar;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using SpecLight;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Tests.Shared.BDD.Steps;

namespace NosCore.PacketHandlers.Tests.Bazaar
{
    [TestClass]
    public class CScalcPacketHandlerTests
    {
        private TestWorld World;
        private static readonly ILogger<NosCore.GameObject.Services.BazaarService.BazaarTradeService> Logger = new Mock<ILogger<NosCore.GameObject.Services.BazaarService.BazaarTradeService>>().Object;
        private Mock<IBazaarHub> BazaarHttpClient;
        private CScalcPacketHandler CScalcPacketHandler;
        private Mock<IItemGenerationService> ItemProvider;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Session.WithNpcAt(100, 1, 1);
            Session.WithWindowOpenedAt(100, NpcDialogWindow.Bazaar);
            BazaarHttpClient = new Mock<IBazaarHub>();
            BazaarHttpClient.Setup(b => b.GetBazaar(-1, It.IsAny<byte?>(), It.IsAny<byte?>(), It.IsAny<BazaarListType?>(),
                It.IsAny<byte?>(), It.IsAny<byte?>(), It.IsAny<byte?>(), It.IsAny<byte?>(), It.IsAny<long?>())).ReturnsAsync(new List<BazaarLink>());
            BazaarHttpClient.Setup(b => b.SearchBazaarAsync(It.IsAny<BazaarSearch>())).ReturnsAsync(new List<BazaarLink>());
            ItemProvider = new Mock<IItemGenerationService>();
            CScalcPacketHandler = new CScalcPacketHandler(World.NpcDialogService, new NosCore.GameObject.Services.BazaarService.BazaarTradeService(World.WorldConfiguration,
                BazaarHttpClient.Object, new Mock<IDao<IItemInstanceDto?, Guid>>().Object,
                new Mock<NosCore.GameObject.Services.SaveService.ISaveService>().Object, Logger, World.LogLanguageLocalizer,
                new Mock<NosCore.GameObject.Services.ShellOptionService.IShellOptionService>().Object,
                new NosCore.Algorithm.BazaarFeeService.BazaarFeeService(), ItemProvider.Object, World.PubSubHub.Object,
                new Mock<NosCore.Packets.Interfaces.ISerializer>().Object, new NosCore.GameObject.Services.BazaarService.BazaarListService(BazaarHttpClient.Object, World.Clock, World.Create<NosCore.GameObject.Services.BazaarService.BazaarListingInfoService>()), new Mock<NosCore.GameObject.Services.MinilandService.IMinilandService>().Object));

            var ownListing = new BazaarLink
            {
                SellerName = Session.Character.Name,
                BazaarItem = new BazaarItemDto { Price = 50, Amount = 1, SellerId = Session.Character.CharacterId },
                ItemInstance = new ItemInstanceDto { ItemVNum = 1012, Amount = 0 }
            };
            BazaarHttpClient.Setup(b => b.GetBazaar(0, null, null, null, null, null, null, null, null)).ReturnsAsync(
                new List<BazaarLink>() { ownListing });
            var sellerId = Session.Character.CharacterId;
            BazaarHttpClient.Setup(b => b.ClaimBazaarAsync(It.IsAny<Guid>(), 0, sellerId)).ReturnsAsync(new BazaarClaim
            {
                Listing = ownListing.BazaarItem,
                SoldAmount = 1,
                Gold = 45,
                Taxes = 5
            });
            BazaarHttpClient.Setup(b => b.GetBazaar(2, null, null, null, null, null, null, null, null)).ReturnsAsync(
                new List<BazaarLink>() {new BazaarLink
                {
                    SellerName = "test",
                    BazaarItem = new BazaarItemDto { Price = 60, Amount = 1, SellerId = Session.Character.CharacterId + 1 },
                    ItemInstance = new ItemInstanceDto { ItemVNum = 1012, Amount = 0 }
                }});
            BazaarHttpClient.Setup(b => b.GetBazaar(1, null, null, null, null, null, null, null, null)).ReturnsAsync(new List<BazaarLink>());
            ItemProvider.Setup(s => s.Convert(It.IsAny<IItemInstanceDto>())).Returns(new ItemInstance(new Item() { VNum = 1012 })
            {
                Amount = 0, Item = new Item()
            });
        }

        [TestMethod]
        public async Task RetrievingWhileInShopShouldBeIgnored()
        {
            await new Spec("Retrieving while in shop should be ignored")
                .Given(CharacterIsInShop)
                .WhenAsync(RetrievingFromBazaarViaMiddleware)
                .Then(NoPacketShouldBeSent)
                .ExecuteAsync();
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

        private void CharacterIsInShop()
        {
            Session.Character.InShop = true;
        }

        private async Task RetrievingFromBazaarViaMiddleware()
        {
            await Session.HandlePacketsAsync(new[]
            {
                new CScalcPacket { BazaarId = 1, Price = 50, Amount = 1, VNum = 1012 }
            });
        }

        private void NoPacketShouldBeSent()
        {
            Assert.IsNull(Session.LastPackets.FirstOrDefault());
        }

        private async Task RetrievingNonExistentItem()
        {
            await CScalcPacketHandler.ExecuteAsync(new CScalcPacket
            {
                BazaarId = 1, Price = 50, Amount = 1, VNum = 1012
            }, Session);
        }

        private void ShouldReceiveZeroPriceResponse()
        {
            var packet = (RCScalcPacket?)Session.LastPackets.FirstOrDefault(s => s is RCScalcPacket);
            Assert.AreEqual(0, packet?.Price);
        }

        private async Task RetrievingOtherSellersItem()
        {
            await CScalcPacketHandler.ExecuteAsync(new CScalcPacket
            {
                BazaarId = 2, Price = 50, Amount = 1, VNum = 1012
            }, Session);
        }

        private void InventoryIsFull()
        {
            var guid1 = Guid.NewGuid();
            var guid2 = Guid.NewGuid();
            Session.Character.InventoryService.AddItemToPocket(
                new InventoryItemInstance(new ItemInstance(new Item() { VNum = 1012 }) { Amount = 999, Id = guid2 })
                {
                    Id = guid2, Slot = 0, Type = NoscorePocketType.Main,
                });
            Session.Character.InventoryService.AddItemToPocket(new InventoryItemInstance(
                new ItemInstance(new Item() { VNum = 1012 }) { Amount = 999, Id = guid1 })
            {
                Id = guid1, Slot = 1, Type = NoscorePocketType.Main
            });
        }

        private async Task RetrievingOwnItem()
        {
            await CScalcPacketHandler.ExecuteAsync(new CScalcPacket
            {
                BazaarId = 0, Price = 50, Amount = 1, VNum = 1012
            }, Session);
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
            CScalcPacketHandler.ExecuteAsync(new CScalcPacket { BazaarId = bazaarId, Price = 70, Amount = 2, VNum = 1012 }, Session);

        private void TheFailureLineShouldShowTheListing()
        {
            PacketAssert.AreEqual(new RCScalcPacket
            {
                Type = VisualType.Player, Price = 70, RemainingAmount = 0, Amount = 2, Taxes = 0, Total = 0
            }, Session.LastPackets.OfType<RCScalcPacket>().Single());
        }

        [TestMethod]
        public async Task NothingIsRetrievedWithTheBazaarWindowClosed()
        {
            var other = await World.CreateSessionAsync();

            await CScalcPacketHandler.ExecuteAsync(new CScalcPacket { BazaarId = 0, Price = 50, Amount = 1, VNum = 1012 }, other);

            Assert.IsFalse(other.LastPackets.Any());
            BazaarHttpClient.Verify(b => b.GetBazaar(It.IsAny<long>(), null, null, null, null, null, null, null, null), Times.Never);
        }

        [TestMethod]
        public async Task UnsoldItemsNeedRoomInTheBag()
        {
            BazaarHttpClient.Setup(b => b.GetBazaar(3, null, null, null, null, null, null, null, null))
                .ReturnsAsync(new List<BazaarLink> { StockedListing() });
            InventoryIsFull();

            await RetrievingListing_Async(3);

            Assert.AreEqual(Game18NConstString.NotEnoughSpace, Session.LastPackets.OfType<InfoiPacket>().Single().Message);
            TheFailureLineShouldShowTheListing();
            BazaarHttpClient.Verify(b => b.ClaimBazaarAsync(It.IsAny<Guid>(), It.IsAny<long>(), It.IsAny<long>()), Times.Never);
        }

        [TestMethod]
        public async Task AClaimTheMasterRefusesPaysNothing()
        {
            BazaarHttpClient.Setup(b => b.GetBazaar(3, null, null, null, null, null, null, null, null))
                .ReturnsAsync(new List<BazaarLink> { StockedListing() });
            var gold = Session.Character.Gold;

            await RetrievingListing_Async(3);

            TheFailureLineShouldShowTheListing();
            Assert.AreEqual(gold, Session.Character.Gold);
        }

        [TestMethod]
        public async Task AnUnreachableMasterIsCompensated()
        {
            BazaarHttpClient.Setup(b => b.GetBazaar(3, null, null, null, null, null, null, null, null))
                .ReturnsAsync(new List<BazaarLink> { StockedListing() });
            BazaarHttpClient.Setup(b => b.ClaimBazaarAsync(It.IsAny<Guid>(), 3, It.IsAny<long>()))
                .ThrowsAsync(new TimeoutException());
            BazaarHttpClient.Setup(b => b.CompensateBazaarAsync(It.IsAny<Guid>())).ReturnsAsync(true);

            await RetrievingListing_Async(3);

            BazaarHttpClient.Verify(b => b.CompensateBazaarAsync(It.IsAny<Guid>()), Times.Once);
            TheFailureLineShouldShowTheListing();
        }
    }
}
