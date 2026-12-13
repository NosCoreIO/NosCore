//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Json.Patch;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Tests.Shared.BDD.Steps;

namespace NosCore.GameObject.Tests.Services.BazaarService
{
    [TestClass]
    public class BazaarPriceChangeTests
    {
        private TestWorld World;
        private Mock<IBazaarHub> BazaarHttpClient;
        private NosCore.GameObject.Services.BazaarService.BazaarTradeService Trade;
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
            Trade = World.Create<NosCore.GameObject.Services.BazaarService.BazaarTradeService>();

            BazaarHttpClient.Setup(b => b.GetBazaar(0, null, null, null, null, null, null, null, null)).ReturnsAsync(
                new List<BazaarLink>() {new()
                {
                    SellerName = "test",
                    BazaarItem = new BazaarItemDto { Price = 50, Amount = 1 },
                    ItemInstance = new ItemInstanceDto { ItemVNum = 1012, Amount = 1 }
                }});

            BazaarHttpClient.Setup(b => b.GetBazaar(3, null, null, null, null, null, null, null, null)).ReturnsAsync(
                new List<BazaarLink>() {new()
                {
                    SellerName = Session.Character.Name,
                    BazaarItem = new BazaarItemDto { Price = 50, Amount = 1, SellerId = Session.Character.CharacterId },
                    ItemInstance = new ItemInstanceDto { ItemVNum = 1012, Amount = 0 }
                }});

            BazaarHttpClient.Setup(b => b.GetBazaar(2, null, null, null, null, null, null, null, null)).ReturnsAsync(
                new List<BazaarLink>() {new()
                {
                    SellerName = Session.Character.Name,
                    BazaarItem = new BazaarItemDto { Price = 60, Amount = 1, SellerId = Session.Character.CharacterId },
                    ItemInstance = new ItemInstanceDto { ItemVNum = 1012, Amount = 1 }
                }});
            BazaarHttpClient.Setup(b => b.GetBazaar(1, null, null, null, null, null, null, null, null)).ReturnsAsync(new List<BazaarLink>());
            BazaarHttpClient.Setup(b => b.ModifyBazaarAsync(It.IsAny<Guid>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>())).ReturnsAsync(new BazaarLink
            {
                SellerName = Session.Character.Name,
                BazaarItem = new BazaarItemDto { Price = 70, Amount = 1, SellerId = Session.Character.CharacterId },
                ItemInstance = new ItemInstanceDto { ItemVNum = 1012, Amount = 1 }
            });
        }

        [TestMethod]
        public async Task ModifyingNonExistentItemShouldBeIgnored()
        {
            await new Spec("Modifying non existent item should be ignored")
                .WhenAsync(ModifyingNonExistentItemAsync)
                .Then(NoPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ModifyingOtherSellersItemShouldBeIgnored()
        {
            await new Spec("Modifying other sellers item should be ignored")
                .WhenAsync(ModifyingOtherSellersItemAsync)
                .Then(NoPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ModifyingSoldItemShouldShowError()
        {
            await new Spec("Modifying sold item should show error")
                .WhenAsync(ModifyingSoldItemAsync)
                .Then(ShouldReceiveCannotChangePriceMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ModifyingWithWrongAmountShouldShowOfferUpdated()
        {
            await new Spec("Modifying with wrong amount should show offer updated")
                .WhenAsync(ModifyingWithWrongAmountAsync)
                .Then(ShouldReceiveOfferUpdatedMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ModifyingToSamePriceShouldBeIgnored()
        {
            await new Spec("Modifying to same price should be ignored")
                .WhenAsync(ModifyingToSamePriceAsync)
                .Then(NoPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ModifyingPriceShouldSucceed()
        {
            await new Spec("Modifying price should succeed")
                .WhenAsync(ModifyingPriceSuccessfullyAsync)
                .Then(ShouldReceiveNewPriceMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RaisingPriceAboveTheCapWithoutMedalShouldBeRefused()
        {
            await new Spec("Raising price above the cap without medal should be refused")
                .WhenAsync(RaisingPriceAboveTheCapAsync)
                .Then(ShouldReceiveMaxPriceMessage)
                .And(PriceShouldNotBeSentToTheBazaar)
                .ExecuteAsync();
        }

        private async Task RaisingPriceAboveTheCapAsync()
        {
            await Trade.ChangePriceAsync(Session, new CModPacket
            {
                BazaarId = 2, NewPrice = 1_000_000_000, Amount = 1, VNum = 1012
            });
        }

        private void ShouldReceiveMaxPriceMessage()
        {
            var packet = (ModaliPacket?)Session.LastPackets.FirstOrDefault(s => s is ModaliPacket);
            Assert.IsTrue(packet?.Type == 1 && packet?.Message == Game18NConstString.NotExceedMaxPrice);
        }

        private void PriceShouldNotBeSentToTheBazaar()
        {
            BazaarHttpClient.Verify(b => b.ModifyBazaarAsync(It.IsAny<Guid>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>()), Times.Never);
        }

        private void NoPacketShouldBeSent()
        {
            Assert.IsNull(Session.LastPackets.FirstOrDefault());
        }

        private async Task ModifyingNonExistentItemAsync()
        {
            await Trade.ChangePriceAsync(Session, new CModPacket
            {
                BazaarId = 1, NewPrice = 50, Amount = 1, VNum = 1012
            });
        }

        private async Task ModifyingOtherSellersItemAsync()
        {
            await Trade.ChangePriceAsync(Session, new CModPacket
            {
                BazaarId = 0, NewPrice = 50, Amount = 1, VNum = 1012
            });
        }

        private async Task ModifyingSoldItemAsync()
        {
            await Trade.ChangePriceAsync(Session, new CModPacket
            {
                BazaarId = 3, NewPrice = 60, Amount = 1, VNum = 1012
            });
        }

        private void ShouldReceiveCannotChangePriceMessage()
        {
            var packet = (ModaliPacket?)Session.LastPackets.FirstOrDefault(s => s is ModaliPacket);
            Assert.IsTrue(packet?.Type == 1 && packet?.Message == Game18NConstString.CannotChangePriceSoldItems);
        }

        private async Task ModifyingWithWrongAmountAsync()
        {
            await Trade.ChangePriceAsync(Session, new CModPacket
            {
                BazaarId = 2, NewPrice = 70, Amount = 2, VNum = 1012
            });
        }

        private void ShouldReceiveOfferUpdatedMessage()
        {
            var packet = (ModaliPacket?)Session.LastPackets.FirstOrDefault(s => s is ModaliPacket);
            Assert.IsTrue(packet?.Type == 1 && packet?.Message == Game18NConstString.OfferUpdated);
        }

        private async Task ModifyingToSamePriceAsync()
        {
            await Trade.ChangePriceAsync(Session, new CModPacket
            {
                BazaarId = 2, NewPrice = 60, Amount = 1, VNum = 1012
            });
        }

        private async Task ModifyingPriceSuccessfullyAsync()
        {
            await Trade.ChangePriceAsync(Session, new CModPacket
            {
                BazaarId = 2, NewPrice = 70, Amount = 1, VNum = 1012
            });
        }

        private void ShouldReceiveNewPriceMessage()
        {
            var packet = (SayiPacket?)Session.LastPackets.FirstOrDefault(s => s is SayiPacket);
            Assert.IsTrue(packet?.VisualType == VisualType.Player &&
                packet?.VisualId == Session.Character.CharacterId &&
                packet?.Type == SayColorType.Yellow &&
                packet?.Message == Game18NConstString.NewSellingPrice &&
                packet?.ArgumentType == 4 && (long?)packet?.Game18NArguments[0] == 70);
        }
    }
}
