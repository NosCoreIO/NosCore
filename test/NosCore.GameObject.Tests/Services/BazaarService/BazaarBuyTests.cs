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
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Packets.Interfaces;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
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
    public class BazaarBuyTests
    {
        private TestWorld World;
        private static readonly ILogger<NosCore.GameObject.Services.BazaarService.BazaarTradeService> Logger = new Mock<ILogger<NosCore.GameObject.Services.BazaarService.BazaarTradeService>>().Object;
        private Mock<IBazaarHub> BazaarHttpClient;
        private NosCore.GameObject.Services.BazaarService.IBazaarTradeService Trade;
        private Mock<IItemGenerationService> ItemProvider;
        private ClientSession Session;
        private readonly Mock<IDao<IItemInstanceDto?, Guid>> ItemInstanceDao = new();
        private readonly Mock<IPubSubHub> PubSubHub = new();
        private readonly Mock<ISerializer> Serializer = new();
        private readonly List<IPacket> Serialized = new();
        private readonly List<PostedPacket> Posted = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            BazaarHttpClient = new Mock<IBazaarHub>();
            BazaarHttpClient.Setup(b => b.GetBazaar(-1, It.IsAny<byte?>(), It.IsAny<byte?>(), It.IsAny<BazaarListType?>(),
                It.IsAny<byte?>(), It.IsAny<byte?>(), It.IsAny<byte?>(), It.IsAny<byte?>(), It.IsAny<long?>())).ReturnsAsync(new List<BazaarLink>());
            BazaarHttpClient.Setup(b => b.SearchBazaarAsync(It.IsAny<BazaarSearch>())).ReturnsAsync(new List<BazaarLink>());
            ItemProvider = new Mock<IItemGenerationService>();
            Trade = (new NosCore.GameObject.Services.BazaarService.BazaarTradeService(World.InventoryService, World.WorldConfiguration,
                BazaarHttpClient.Object, ItemInstanceDao.Object,
                Mock.Of<NosCore.GameObject.Services.SaveService.ISaveService>(s => s.SaveAsync(It.IsAny<ClientSession>()) == Task.FromResult(true)), Logger, World.LogLanguageLocalizer,
                new Mock<NosCore.GameObject.Services.ShellOptionService.IShellOptionService>().Object,
                new NosCore.Algorithm.BazaarFeeService.BazaarFeeService(), ItemProvider.Object, PubSubHub.Object,
                Serializer.Object, new NosCore.GameObject.Services.BazaarService.BazaarListService(BazaarHttpClient.Object, World.Clock, World.Create<NosCore.GameObject.Services.BazaarService.BazaarListingInfoService>()), new Mock<NosCore.GameObject.Services.MinilandService.IMinilandService>().Object, World.ActionLog.Object,
                World.Create<NosCore.GameObject.Services.InventoryService.ItemDeliveryService>()));
            Serializer.Setup(x => x.Serialize(It.IsAny<IEnumerable<IPacket>>()))
                .Callback<IEnumerable<IPacket>>(packets => Serialized.AddRange(packets))
                .Returns("serialized");
            PubSubHub.Setup(x => x.SendMessageAsync(It.IsAny<IMessage>()))
                .Callback<IMessage>(message => Posted.Add((PostedPacket)message))
                .ReturnsAsync(true);
            ItemInstanceDao.Setup(s => s.FirstOrDefaultAsync(It.IsAny<System.Linq.Expressions.Expression<Func<IItemInstanceDto?, bool>>>()))
                .ReturnsAsync(new ItemInstanceDto { ItemVNum = 1012, Amount = 99 });

            BazaarHttpClient.Setup(b => b.GetBazaar(0, null, null, null, null, null, null, null, null)).ReturnsAsync(
                new List<BazaarLink> { new BazaarLink
                {
                    SellerName = "test",
                    BazaarItem = new BazaarItemDto { Price = 50, Amount = 1, SellerId = SellerId },
                    ItemInstance = new ItemInstanceDto { ItemVNum = 1012, Amount = 1 }
                }});
            BazaarHttpClient.Setup(b => b.GetBazaar(2, null, null, null, null, null, null, null, null)).ReturnsAsync(
                new List<BazaarLink> { new BazaarLink
                {
                    SellerName = Session.Character.Name,
                    BazaarItem = new BazaarItemDto { Price = 60, Amount = 1, SellerId = Session.Character.CharacterId },
                    ItemInstance = new ItemInstanceDto { ItemVNum = 1012 }
                }});
            BazaarHttpClient.Setup(b => b.GetBazaar(3, null, null, null, null, null, null, null, null)).ReturnsAsync(
                new List<BazaarLink> { new BazaarLink
                {
                    SellerName = "test",
                    BazaarItem = new BazaarItemDto { Price = 50, Amount = 99, IsPackage = true },
                    ItemInstance = new ItemInstanceDto { ItemVNum = 1012, Amount = 99 }
                }});
            BazaarHttpClient.Setup(b => b.GetBazaar(1, null, null, null, null, null, null, null, null)).ReturnsAsync(new List<BazaarLink>());
            BazaarHttpClient.Setup(b => b.BuyBazaarAsync(It.IsAny<Guid>(), It.IsAny<long>(), It.IsAny<short>(), It.IsAny<long>(), It.IsAny<long>())).ReturnsAsync(true);
        }

        [TestMethod]
        public async Task BuyingNonExistentItemShouldShowOfferUpdated()
        {
            await new Spec("Buying non existent item should show offer updated")
                .WhenAsync(BuyingNonExistentItem)
                .Then(ShouldReceiveOfferUpdatedMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingOwnItemShouldShowOfferUpdated()
        {
            await new Spec("Buying own item should show offer updated")
                .WhenAsync(BuyingOwnItem)
                .Then(ShouldReceiveOfferUpdatedMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingAtWrongPriceShouldShowOfferUpdated()
        {
            await new Spec("Buying at wrong price should show offer updated")
                .WhenAsync(BuyingAtWrongPrice)
                .Then(ShouldReceiveOfferUpdatedMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingWhenInventoryFullShouldShowNoSpace()
        {
            await new Spec("Buying when inventory full should show no space")
                .Given(InventoryIsFull)
                .WhenAsync(BuyingItemFromBazaar)
                .Then(ShouldReceiveNotEnoughSpaceMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingMoreThanAvailableShouldShowOfferUpdated()
        {
            await new Spec("Buying more than available should show offer updated")
                .Given(CharacterHasGold_, 5000L)
                .WhenAsync(BuyingMoreThanAvailable)
                .Then(ShouldReceiveOfferUpdatedMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingPartialPackageShouldBeIgnored()
        {
            await new Spec("Buying partial package should be ignored")
                .Given(CharacterHasGold_, 5000L)
                .WhenAsync(BuyingPartialPackage)
                .Then(NoPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingFullPackageShouldSucceed()
        {
            await new Spec("Buying full package should succeed")
                .Given(CharacterHasGold_, 5000L)
                .And(ItemProviderIsConfigured)
                .WhenAsync(BuyingFullPackage)
                .Then(ShouldReceiveBoughtItemMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABuyAnswersInTheGamesOrderWithTheBagSlot()
        {
            await new Spec("A bazaar buy answers the bag line, the gold, the bought line, then rc_buy naming the slot, and no list")
                .Given(CharacterHasGold_, 5000L)
                .And(ItemProviderIsConfigured)
                .And(TheFirstBagSlotIsTaken)
                .WhenAsync(BuyingItemFromBazaar)
                .Then(TheBuyIsAnsweredInTheGamesOrder)
                .And(RcBuyNamesTheSlotTheItemWentTo)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingWithoutEnoughGoldShouldFail()
        {
            await new Spec("Buying without enough gold should fail")
                .WhenAsync(BuyingItemFromBazaar)
                .Then(ShouldReceiveInsufficientGoldMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingItemShouldSucceed()
        {
            await new Spec("Buying item should succeed")
                .Given(CharacterHasGold_, 5000L)
                .And(ItemProviderIsConfigured)
                .WhenAsync(BuyingItemFromBazaar)
                .Then(ShouldReceiveBoughtItemMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSellerIsToldWhatSold()
        {
            await new Spec("The seller, wherever they play, reads which item sold and how many")
                .Given(CharacterHasGold_, 5000L)
                .And(ItemProviderIsConfigured)
                .WhenAsync(BuyingItemFromBazaar)
                .Then(TheSellerIsToldOfTheSale)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedBuyTellsTheSellerNothing()
        {
            await new Spec("A buy without enough gold tells the seller nothing")
                .WhenAsync(BuyingItemFromBazaar)
                .Then(TheSellerIsToldNothing)
                .ExecuteAsync();
        }

        private void NoPacketShouldBeSent()
        {
            Assert.IsNull(Session.LastPackets.FirstOrDefault());
        }

        private async Task BuyingNonExistentItem()
        {
            await Trade.BuyAsync(Session, new CBuyPacket
            {
                BazaarId = 1, Price = 50, Amount = 1, VNum = 1012
            });
        }

        private void ShouldReceiveOfferUpdatedMessage()
        {
            var packet = (ModaliPacket?)Session.LastPackets.FirstOrDefault(s => s is ModaliPacket);
            Assert.IsTrue(packet?.Type == 1 && packet?.Message == Game18NConstString.OfferUpdated);
        }

        private async Task BuyingOwnItem()
        {
            await Trade.BuyAsync(Session, new CBuyPacket
            {
                BazaarId = 2, Price = 50, Amount = 1, VNum = 1012
            });
        }

        private async Task BuyingAtWrongPrice()
        {
            await Trade.BuyAsync(Session, new CBuyPacket
            {
                BazaarId = 0, Price = 40, Amount = 1, VNum = 1012
            });
        }

        private void InventoryIsFull()
        {
            var guid1 = Guid.NewGuid();
            var guid2 = Guid.NewGuid();
            World.InventoryService.AddItemToPocket(Session.Character, new InventoryItemInstance(new ItemInstance(new Item { VNum = 1012 }) { Amount = 999, Id = guid2 })
            {
                Id = guid2, Slot = 0, Type = NoscorePocketType.Main
            });
            World.InventoryService.AddItemToPocket(Session.Character, new InventoryItemInstance(new ItemInstance(new Item { VNum = 1012 }) { Amount = 999, Id = guid1 })
            {
                Id = guid1, Slot = 1, Type = NoscorePocketType.Main
            });
        }

        private async Task BuyingItemFromBazaar()
        {
            await Trade.BuyAsync(Session, new CBuyPacket
            {
                BazaarId = 0, Price = 50, Amount = 1, VNum = 1012
            });
        }

        private void ShouldReceiveNotEnoughSpaceMessage()
        {
            var packet = (InfoiPacket?)Session.LastPackets.FirstOrDefault(s => s is InfoiPacket);
            Assert.IsTrue(packet?.Message == Game18NConstString.NotEnoughSpace);
        }

        private void CharacterHasGold_(long gold)
        {
            Session.Character.Gold = gold;
        }

        private async Task BuyingMoreThanAvailable()
        {
            await Trade.BuyAsync(Session, new CBuyPacket
            {
                BazaarId = 0, Price = 50, Amount = 2, VNum = 1012
            });
        }

        private async Task BuyingPartialPackage()
        {
            await Trade.BuyAsync(Session, new CBuyPacket
            {
                BazaarId = 3, Price = 50, Amount = 1, VNum = 1012
            });
        }

        private const long SellerId = 4242;

        private void TheSellerIsToldOfTheSale()
        {
            var post = Posted.Single();
            Assert.AreEqual(ReceiverType.OnlySomeone, post.ReceiverType);
            Assert.AreEqual(SellerId, post.ReceiverCharacter?.Id);
            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = SellerId,
                Type = SayColorType.Green,
                Message = Game18NConstString.SoldItemBazar,
                ArgumentType = 2,
                Game18NArguments = { "1012", (short)1 }
            }, Serialized.Single());
        }

        private void TheSellerIsToldNothing() => Assert.AreEqual(0, Posted.Count);

        private void ItemProviderIsConfigured()
        {
            var item = new Item { Type = NoscorePocketType.Main, VNum = 1012 };
            ItemProvider.Setup(s => s.Convert(It.IsAny<IItemInstanceDto>()))
                .Returns(new ItemInstance(item) { Amount = 1, Item = item });
        }

        private async Task BuyingFullPackage()
        {
            await Trade.BuyAsync(Session, new CBuyPacket
            {
                BazaarId = 3, Price = 50, Amount = 99, VNum = 1012
            });
        }

        private void ShouldReceiveBoughtItemMessage()
        {
            var packet = (SayiPacket?)Session.LastPackets.FirstOrDefault(s => s is SayiPacket);
            Assert.IsTrue(packet?.VisualType == VisualType.Player &&
                packet?.VisualId == Session.Character.CharacterId &&
                packet?.Type == SayColorType.Yellow &&
                packet?.Message == Game18NConstString.BoughtItem);
        }

        private void TheBuyIsAnsweredInTheGamesOrder() =>
            CollectionAssert.AreEqual(new[]
            {
                typeof(NosCore.Packets.ServerPackets.Inventory.IvnPacket), typeof(NosCore.Packets.ServerPackets.Inventory.GoldPacket),
                typeof(SayiPacket), typeof(NosCore.Packets.ServerPackets.Bazaar.RCBuyPacket)
            }, Session.LastPackets.Select(p => p.NotNull().GetType()).ToList());

        private void TheFirstBagSlotIsTaken()
        {
            var other = new Item { Type = NoscorePocketType.Main, VNum = 1013 };
            World.InventoryService.AddItemToPocket(Session.Character,
                InventoryItemInstance.Create(new ItemInstance(other) { Amount = 1, Item = other }, Session.Character.CharacterId));
            Session.LastPackets.Clear();
        }

        private void RcBuyNamesTheSlotTheItemWentTo() =>
            Assert.AreEqual((short)1, Session.LastPackets.OfType<NosCore.Packets.ServerPackets.Bazaar.RCBuyPacket>().Single().Slot);

        private void ShouldReceiveInsufficientGoldMessage()
        {
            var packet = (ModaliPacket?)Session.LastPackets.FirstOrDefault(s => s is ModaliPacket);
            Assert.IsTrue(packet?.Message == Game18NConstString.InsufficientGoldAvailable);
        }
    
        [TestMethod]
        public async Task LosingTheRaceForAListingCostsNeitherGoldNorMakesAnItem()
        {
            // The listing lives on the master server and every channel reads it, so two buyers
            // can both pass the price and amount checks. Only one wins the claim.
            Session.Character.Gold = 500;
            ItemProviderIsConfigured();
            BazaarHttpClient
                .Setup(b => b.BuyBazaarAsync(It.IsAny<Guid>(), It.IsAny<long>(), It.IsAny<short>(), It.IsAny<long>(), It.IsAny<long>()))
                .ReturnsAsync(false);

            await Trade.BuyAsync(Session, new CBuyPacket { BazaarId = 0, Amount = 1, Price = 50 });

            Assert.AreEqual(500, Session.Character.Gold, "the loser must keep their gold");
            Assert.AreEqual(0, Session.Character.Inventory.Count, "the loser must not receive an item");
        }

    }
}
