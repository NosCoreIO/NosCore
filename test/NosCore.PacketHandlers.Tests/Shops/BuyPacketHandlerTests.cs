//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.DignityService;
using NosCore.GameObject.Ecs;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.ShopService;
using NosCore.PacketHandlers.Shops;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD.Steps;
using NosCore.Data.StaticEntities;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Services.SkillService;
using SpecLight;
using System;
using System.Collections.Concurrent;
using System.Linq;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.GameObject.Ecs.Extensions;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Shops
{
    [TestClass]
    public class BuyPacketHandlerTests
    {
        private TestWorld World;
        private BuyPacketHandler Handler;
        private const int ShopNpcId = 100;
        private const byte FamilyManagerShopType = 48;
        private ClientSession Session;
        private ClientSession Seller;
        private readonly Mock<ISkillService> SkillService = new();
        private readonly Mock<IFamilyShopService> FamilyShop = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            World.Inject(FamilyShop.Object);
            World.Inject(SkillService.Object);
            World.UseReal<IShopBuyService, ShopBuyService>();
            Handler = World.Create<BuyPacketHandler>();
        }

        [TestMethod]
        public async Task BuyingFromUnknownVisualTypeShouldBeIgnored()
        {
            await new Spec("Buying from unknown visual type should be ignored")
                .Given(CharacterIsOnMap)
                .WhenAsync(BuyingFromUnknownVisualType)
                .Then(NoErrorPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingFromNonExistentNpcShouldBeIgnored()
        {
            await new Spec("Buying from non existent npc should be ignored")
                .Given(CharacterIsOnMap)
                .WhenAsync(BuyingFromNonExistentNpc)
                .Then(NoErrorPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingFromAPlayerWhoHasLeftSaysTheItemIsGone()
        {
            await new Spec("Buying from a player who has left says the item is gone")
                .Given(CharacterIsOnMap)
                .WhenAsync(BuyingFromNonExistentPlayer)
                .Then(TheItemShouldBeSaidToBeGone)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingFromAnOpenNpcShopNearbySucceeds()
        {
            await new Spec("Buying from the NPC shop the player opened and still stands at takes the price")
                .Given(AShopNpcStandsAt_, (short)2, (short)2)
                .And(CharacterHasGold_, 1_000L)
                .And(TheShopWindowWasOpenedAtTheNpc)
                .WhenAsync(BuyingFromTheNpc)
                .Then(GoldShouldBe_, 900L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALargePurchaseAtLowDignityCostsThePriceShownForOneTimesTheAmount()
        {
            await new Spec("A purchase at low dignity costs the price shown for one piece times the amount")
                .Given(AShopNpcStandsAt_, (short)2, (short)2)
                .And(TheNpcSellsForTheItemsOwnPriceOf_, 53L)
                .And(CharacterHasGold_, 10_000L)
                .And(CharacterHasDignity_, (short)-250)
                .And(TheShopWindowWasOpenedAtTheNpc)
                .WhenAsync(Buying_FromTheNpc, (short)100)
                .Then(GoldShouldBe_, 10_000L - 58 * 100)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PayingWithReputationShowsTheOthersTheNewIcon()
        {
            await new Spec("Paying with reputation shows the others the icon of the rank that is left")
                .Given(AShopNpcStandsAt_, (short)2, (short)2)
                .And(TheNpcSellsForReputation_, 5_000L)
                .And(CharacterHasReputation_, 5_050L)
                .And(TheShopWindowWasOpenedAtTheNpc)
                .WhenAsync(BuyingFromTheNpc)
                .Then(TheOthersShouldSeeTheNewIcon)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingAtTheFamilyManagerGoesToTheFamilyShop()
        {
            await new Spec("Buying at the family manager hands the slot to the family shop")
                .Given(AShopNpcStandsAt_, (short)2, (short)2)
                .And(TheNpcIsTheFamilyManager)
                .And(TheShopWindowWasOpenedAtTheNpc)
                .WhenAsync(BuyingFromTheNpc)
                .Then(TheFamilyShopSellsSlot_, (short)0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnNpcPurchaseShowsTheGoldThenTheItemThenTheConfirmation()
        {
            await new Spec("An NPC shop purchase updates the gold first, then the bag, then confirms the trade")
                .Given(AShopNpcStandsAt_, (short)2, (short)2)
                .And(CharacterHasGold_, 1_000L)
                .And(TheShopWindowWasOpenedAtTheNpc)
                .WhenAsync(BuyingFromTheNpc)
                .Then(ThePurchaseShouldBeShownInOrder)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingASkillFromAnOpenSkillShopTeachesIt()
        {
            await new Spec("A purchase without an amount at a skill shop teaches the skill it names")
                .Given(ASkillTeacherStandsNearby)
                .And(TheShopWindowWasOpenedAtTheNpc)
                .WhenAsync(BuyingSkill_, (short)20)
                .Then(SkillShouldBeTaught_, (short)20)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingASecondPlusSkillAsksToReplaceTheFirst()
        {
            await new Spec("Buying an upgrade of a kind already known asks to replace it")
                .Given(ASkillTeacherStandsNearby)
                .And(TheShopWindowWasOpenedAtTheNpc)
                .And(TheTeacherAsksToReplaceAPlusSkill)
                .WhenAsync(BuyingSkill_, (short)20)
                .Then(ThePlayerIsAskedToReplaceIt)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AgreeingToTheQuestionReplacesThePlusSkill()
        {
            await new Spec("Agreeing to the question buys the skill as a replacement")
                .Given(ASkillTeacherStandsNearby)
                .And(TheShopWindowWasOpenedAtTheNpc)
                .WhenAsync(AgreeingToReplaceSkill_, (short)20)
                .Then(SkillShouldReplaceTheKnownOne_, (short)20)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingASkillTheShopDoesNotTeachIsIgnored()
        {
            await new Spec("A purchase of a skill the shop does not list teaches nothing")
                .Given(ASkillTeacherStandsNearby)
                .And(TheShopWindowWasOpenedAtTheNpc)
                .WhenAsync(BuyingSkill_, (short)21)
                .Then(NoSkillShouldBeTaught)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingWithoutOpeningTheNpcShopIsIgnored()
        {
            await new Spec("Buying from an NPC shop that was never opened does nothing")
                .Given(AShopNpcStandsAt_, (short)2, (short)2)
                .And(CharacterHasGold_, 1_000L)
                .WhenAsync(BuyingFromTheNpc)
                .Then(GoldShouldBe_, 1_000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingAfterWalkingAwayFromTheNpcShopIsIgnored()
        {
            await new Spec("Buying from an NPC shop the player has walked away from does nothing")
                .Given(AShopNpcStandsAt_, (short)2, (short)2)
                .And(CharacterHasGold_, 1_000L)
                .And(TheShopWindowWasOpenedAtTheNpc)
                .And(CharacterWalksTo_, (short)30, (short)30)
                .WhenAsync(BuyingFromTheNpc)
                .Then(GoldShouldBe_, 1_000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingFromANearbyPlayerShopSucceeds()
        {
            await new Spec("Buying from a player shop opened next to its owner takes the price")
                .GivenAsync(APlayerShopStandsAt_, (short)1, (short)1)
                .And(CharacterHasGold_, 1_000L)
                .And(TheShopWindowWasOpenedAtThePlayer)
                .WhenAsync(BuyingFromThePlayer)
                .Then(GoldShouldBe_, 900L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingFromAPlayerShopOnAnotherMapIsIgnored()
        {
            await new Spec("Buying from a player shop on another map does nothing")
                .GivenAsync(APlayerShopStandsAt_, (short)1, (short)1)
                .And(CharacterHasGold_, 1_000L)
                .And(TheShopWindowWasOpenedAtThePlayer)
                .And(TheSellerIsOnAnotherMap)
                .WhenAsync(BuyingFromThePlayer)
                .Then(GoldShouldBe_, 1_000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BuyingFromAPlayerShopWithoutOpeningItIsIgnored()
        {
            await new Spec("Buying from a player shop that was never opened does nothing")
                .GivenAsync(APlayerShopStandsAt_, (short)1, (short)1)
                .And(CharacterHasGold_, 1_000L)
                .WhenAsync(BuyingFromThePlayer)
                .Then(GoldShouldBe_, 1_000L)
                .ExecuteAsync();
        }

        private Shop AShop()
        {
            var shopItems = new ConcurrentDictionary<int, ShopItem>();
            shopItems[0] = new ShopItem
            {
                Slot = 0,
                Price = 100,
                ItemInstance = World.GenerateItemProvider().Create(1012, 1)
            };
            return new Shop { ShopItems = shopItems };
        }

        private void AShopNpcStandsAt_(short x, short y)
        {
            var npc = Session.WithNpcAt(ShopNpcId, x, y);
            npc.Shop = AShop();
        }

        private ShopItem TheItemForSale() => Session.Character.MapInstance.GetNpcById(ShopNpcId).NotNull().Shop.NotNull().ShopItems[0];

        private void TheNpcSellsForTheItemsOwnPriceOf_(long price)
        {
            TheItemForSale().Price = null;
            TheItemForSale().ItemInstance.Item.Price = price;
        }

        private void TheNpcSellsForReputation_(long price)
        {
            TheItemForSale().Price = null;
            TheItemForSale().ItemInstance.Item.ReputPrice = price;
        }

        private void CharacterHasDignity_(short dignity) => Session.Character.Dignity = dignity;

        private void CharacterHasReputation_(long reputation) => Session.Character.Reputation = reputation;

        private void TheOthersShouldSeeTheNewIcon()
        {
            var shown = Session.Character.MapInstance.LastPackets.OfType<InPacket>().Single();
            Assert.AreEqual(Session.Character.VisualId, shown.VisualId);
            Assert.AreEqual((short)Session.Character.ShownIcon, shown.InCharacterSubPacket.NotNull().ReputIco);
        }

        private async Task APlayerShopStandsAt_(short x, short y)
        {
            Seller = await World.CreateSessionAsync();
            Seller.WalkTo(x, y);
            Seller.Character.Shop = AShop();
            Seller.IsRegistered();
        }

        private void CharacterHasGold_(long gold) => Session.Character.Gold = gold;

        private void TheNpcIsTheFamilyManager()
        {
            World.ShopTypeServices.Add(new ShopTypeServiceDto { ShopTypeServiceId = 1, ShopType = FamilyManagerShopType, Service = NpcService.FamilyManager });
            Session.Character.MapInstance.GetNpcById(ShopNpcId).NotNull().Shop.NotNull().ShopType = FamilyManagerShopType;
        }

        private void TheFamilyShopSellsSlot_(short slot) =>
            FamilyShop.Verify(s => s.BuyAsync(It.IsAny<ClientSession>(), It.IsAny<NosCore.GameObject.Ecs.Interfaces.IAliveEntity>(), slot), Times.Once);

        private void CharacterWalksTo_(short x, short y) => Session.WalkTo(x, y);

        private void TheShopWindowWasOpenedAtTheNpc() => Session.WithWindowOpenedAt(ShopNpcId, NpcDialogWindow.Shop);

        private void TheShopWindowWasOpenedAtThePlayer() =>
            World.NpcDialogService.Open(Session.Character, Seller.Character, NpcDialogWindow.Shop);

        private void TheSellerIsOnAnotherMap() => Seller.Character.MapInstanceId = Guid.NewGuid();

        private Task BuyingFromTheNpc() => Buying_FromTheNpc(1);

        private Task Buying_FromTheNpc(short amount) => Handler.ExecuteAsync(new BuyPacket
        {
            VisualType = VisualType.Npc,
            VisualId = ShopNpcId,
            Slot = 0,
            Amount = amount
        }, Session);

        private Task BuyingFromThePlayer() => Handler.ExecuteAsync(new BuyPacket
        {
            VisualType = VisualType.Player,
            VisualId = Seller.Character.VisualId,
            Slot = 0,
            Amount = 1
        }, Session);

        private void ASkillTeacherStandsNearby()
        {
            var npc = Session.WithNpcAt(ShopNpcId, 2, 2);
            npc.Shop = new Shop
            {
                ShopSkills = [new ShopSkill { SkillVNum = 20, Skill = new SkillDto { SkillVNum = 20 } }]
            };
        }

        private Task BuyingSkill_(short skillVNum) => Handler.ExecuteAsync(new BuyPacket
        {
            VisualType = VisualType.Npc,
            VisualId = ShopNpcId,
            Slot = skillVNum
        }, Session);

        private void SkillShouldBeTaught_(short skillVNum)
        {
            var character = Session.Character;
            SkillService.Verify(s => s.BuyAsync(character, It.Is<SkillDto>(k => k.SkillVNum == skillVNum), false), Times.Once);
        }

        private void NoSkillShouldBeTaught() =>
            SkillService.Verify(s => s.BuyAsync(It.IsAny<NosCore.GameObject.Ecs.PlayerComponentBundle>(), It.IsAny<SkillDto>(), It.IsAny<bool>()), Times.Never);

        private void TheTeacherAsksToReplaceAPlusSkill()
        {
            var character = Session.Character;
            SkillService.Setup(s => s.BuyAsync(character, It.IsAny<SkillDto>(), false)).ReturnsAsync(SkillPurchase.AsksToReplace);
        }

        private void ThePlayerIsAskedToReplaceIt() =>
            PacketAssert.AreEqual(new QnaiPacket
            {
                YesPacket = new BuyPacket { VisualType = VisualType.Npc, VisualId = ShopNpcId, Slot = 20, Amount = 1 },
                Question = Game18NConstString.AlreadyHavePlusSkill
            }, Session.LastPackets.OfType<QnaiPacket>().Single());

        private Task AgreeingToReplaceSkill_(short skillVNum) => Handler.ExecuteAsync(new BuyPacket
        {
            VisualType = VisualType.Npc,
            VisualId = ShopNpcId,
            Slot = skillVNum,
            Amount = 1
        }, Session);

        private void SkillShouldReplaceTheKnownOne_(short skillVNum)
        {
            var character = Session.Character;
            SkillService.Verify(s => s.BuyAsync(character, It.Is<SkillDto>(k => k.SkillVNum == skillVNum), true), Times.Once);
        }

        private void ThePurchaseShouldBeShownInOrder()
        {
            var sent = Session.LastPackets.Where(p => p is GoldPacket or IvnPacket or SMemoiPacket).ToList();
            Assert.AreEqual(3, sent.Count);
            Assert.AreEqual(900, (sent[0] as GoldPacket).NotNull().Gold);
            Assert.AreEqual((short)1012, (sent[1] as IvnPacket).NotNull().IvnSubPackets.NotNull().OfType<IvnSubPacket>().Single().VNum);
            PacketAssert.AreEqual(new SMemoiPacket { Type = SMemoType.SuccessNpc, Message = Game18NConstString.TradeSuccessfull },
                sent[2] as SMemoiPacket);
        }

        private void GoldShouldBe_(long gold) => Assert.AreEqual(gold, Session.Character.Gold);

        private void CharacterIsOnMap()
        {
            Session.Character.MapInstance = World.GetBaseMap(1);
        }

        private async Task BuyingFromUnknownVisualType()
        {
            await Handler.ExecuteAsync(new BuyPacket
            {
                VisualType = (VisualType)99,
                VisualId = 1,
                Slot = 0,
                Amount = 1
            }, Session);
        }

        private async Task BuyingFromNonExistentNpc()
        {
            await Handler.ExecuteAsync(new BuyPacket
            {
                VisualType = VisualType.Npc,
                VisualId = 99999,
                Slot = 0,
                Amount = 1
            }, Session);
        }

        private async Task BuyingFromNonExistentPlayer()
        {
            await Handler.ExecuteAsync(new BuyPacket
            {
                VisualType = VisualType.Player,
                VisualId = 99999,
                Slot = 0,
                Amount = 1
            }, Session);
        }

        private void TheItemShouldBeSaidToBeGone() =>
            PacketAssert.AreEqual(new SMemoiPacket { Type = SMemoType.FailPlayer, Message = Game18NConstString.ItemAlreadySold },
                Session.LastPackets.OfType<SMemoiPacket>().Single());

        private void NoErrorPacketShouldBeSent()
        {
            Assert.AreEqual(0, Session.LastPackets.Count);
        }
    }
}
