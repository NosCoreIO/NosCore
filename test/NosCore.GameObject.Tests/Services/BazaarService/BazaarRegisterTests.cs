//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.BazaarService;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD;
using SpecLight;
using System;
using System.Linq;
using NosCore.Packets.ServerPackets.Inventory;
using System.Threading.Tasks;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Tests.Services.BazaarService
{
    [TestClass]
    public class BazaarRegisterTests : SpecBase
    {
        private Mock<IBazaarListingService> Listings;
        private BazaarDesk Trade;

        [TestInitialize]
        public override async Task SetupAsync()
        {
            await base.SetupAsync();
            Listings = World.Freeze<Mock<IBazaarListingService>>();
            Listings.Setup(s => s.AddAsync(It.IsAny<BazaarItemDto>(), It.IsAny<IItemInstance>(), It.IsAny<Guid>())).ReturnsAsync(true);
            Trade = World.Create<BazaarDesk>();
        }

        [TestMethod]
        public async Task RegisteringWithoutEnoughGoldForTaxShouldFail()
        {
            await new Spec("Registering without enough gold for tax should fail")
                .WhenAsync(AttemptingToRegisterAnItem)
                .Then(ShouldBeToldTheFeeCannotBePaid)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RegisteringNegativeAmountShouldBeIgnored()
        {
            await new Spec("Registering negative amount should be ignored")
                .Given(CharacterHasGold_, 500000L)
                .WhenAsync(AttemptingToRegisterNegativeAmount)
                .Then(NoPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RegisteringNonExistentItemShouldFail()
        {
            await new Spec("Registering non existent item should fail")
                .Given(CharacterHasGold_, 500000L)
                .WhenAsync(AttemptingToRegisterAnItem)
                .Then(ShouldBeToldTheItemsAreNotHeld)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RegisteringTooExpensiveWithoutMedalShouldFail()
        {
            await new Spec("Registering too expensive without medal should fail")
                .Given(CharacterHasGold_, 500000L)
                .And(CharacterHasItem_, (short)1012)
                .WhenAsync(AttemptingToRegisterAtExcessivePrice)
                .Then(ShouldBeToldAMedalLiftsThePriceOfAPiece)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MedalHoldersPayReducedTax()
        {
            await new Spec("Medal holders pay reduced tax")
                .Given(CharacterHasGold_, 100000L)
                .And(CharacterHasBazaarMedal)
                .And(CharacterHasItem_, (short)1012)
                .WhenAsync(RegisteringAnExpensiveItem)
                .Then(InventoryShouldBeEmpty)
                .And(ShouldReceiveSuccessMessage)
                .And(TheSlotShouldShow_Items, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(BazaarListingDuration.OneDay, 500L)]
        [DataRow(BazaarListingDuration.SevenDays, 3_500L)]
        [DataRow(BazaarListingDuration.FifteenDays, 7_500L)]
        [DataRow(BazaarListingDuration.ThirtyDays, 15_000L)]
        public async Task AMedalHolderPaysForTheDaysListed(BazaarListingDuration duration, long fee)
        {
            await new Spec("A medal holder pays for the days listed")
                .Given(CharacterHasGold_, 100_000L)
                .And(CharacterHasBazaarMedal)
                .And(CharacterHasItem_, (short)1012)
                .WhenAsync(RegisteringAnItemWorthAMillionFor_, duration)
                .Then(ShouldReceiveSuccessMessage)
                .And(_GoldShouldBeLeft, 100_000L - fee)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WithoutAMedalAPieceMaySellForTwoMillion()
        {
            await new Spec("Without a medal a piece may sell for two million")
                .Given(CharacterHasGold_, 100_000L)
                .And(CharacterHasItem_, (short)1012)
                .WhenAsync(RegisteringAnItemWorthTwoMillion)
                .Then(ShouldReceiveSuccessMessage)
                .And(_GoldShouldBeLeft, 90_000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WithoutAMedalAListingStopsAtTwoHundredMillion()
        {
            await new Spec("Without a medal a listing stops at two hundred million")
                .Given(CharacterHasGold_, 500_000L)
                .And(CharacterHasManyItems)
                .WhenAsync(AttemptingToRegisterAStackOverTheTotalLimit)
                .Then(ShouldReceivePriceLimitMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RegisteringOverMaxPriceShouldFail()
        {
            await new Spec("Registering over max price should fail")
                .Given(CharacterHasGold_, 5000000L)
                .And(CharacterHasItem_, (short)1012)
                .WhenAsync(AttemptingToRegisterAboveMaxGold)
                .Then(ShouldReceivePriceLimitMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RegisteringTooLongWithoutMedalShouldFail()
        {
            await new Spec("Registering too long without medal should fail")
                .Given(CharacterHasGold_, 5000000L)
                .And(CharacterHasItem_, (short)1012)
                .WhenAsync(AttemptingToRegisterForExtendedDuration)
                .Then(ShouldBeToldTheMedalExpired)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMedalThatRanOutWithTheWindowOpenListsNothing()
        {
            await new Spec("A listing at the medal's fee is refused once the medal has run out")
                .Given(CharacterHasGold_, 5000000L)
                .And(CharacterHasItem_, (short)1012)
                .WhenAsync(RegisteringWithTheMedalTheWindowStillShows)
                .Then(ShouldBeToldTheMedalExpired)
                .And(TheItemShouldStillBeHeld)
                .And(_GoldShouldBeLeft, 5000000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RegisteringInvalidDurationShouldFail()
        {
            await new Spec("Registering invalid duration should fail")
                .Given(CharacterHasGold_, 5000000L)
                .And(CharacterHasItem_, (short)1012)
                .WhenAsync(AttemptingToRegisterWithInvalidDuration)
                .Then(NoPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ExceedingListingLimitShouldFail()
        {
            var characterId = Session.Character.CharacterId;
            Listings.Setup(s => s.IsAtLimitAsync(characterId, false)).ReturnsAsync(true);

            await new Spec("Exceeding listing limit should fail")
                .Given(CharacterHasGold_, 5000000L)
                .And(CharacterHasManyItems)
                .WhenAsync(AttemptingToRegisterBeyondLimit)
                .Then(ItemShouldRemainInInventory)
                .And(ShouldReceiveLimitExceededMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RegisteringATimedItemWhoseTimeHasStartedIsRefused()
        {
            await new Spec("A timed item whose usage time has started cannot be listed")
                .Given(CharacterHasGold_, 5000000L)
                .And(CharacterHasItem_, (short)1012)
                .And(TheItemsTimeHasStarted)
                .WhenAsync(AttemptingToRegisterAnItem)
                .Then(ShouldBeToldTheItemCannotBeListed)
                .And(TheItemShouldStillBeHeld)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RegisteringFullStackShouldSucceed()
        {
            await new Spec("Registering full stack should succeed")
                .Given(CharacterHasGold_, 5000000L)
                .And(CharacterHasManyItems)
                .WhenAsync(RegisteringAll_Items, 999)
                .Then(InventoryShouldBeEmpty)
                .And(ShouldReceiveSuccessMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RegisteringMoreThanInventoryShouldFail()
        {
            await new Spec("Registering more than inventory should fail")
                .Given(CharacterHasGold_, 5000000L)
                .And(CharacterHasItem_, (short)1012)
                .WhenAsync(AttemptingToRegister_Items, 2)
                .Then(ShouldBeToldTheItemsAreNotHeld)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RegisteringPartialStackShouldSucceed()
        {
            await new Spec("Registering partial stack should succeed")
                .Given(CharacterHasGold_, 5000000L)
                .And(CharacterHasManyItems)
                .WhenAsync(Registering_Items, 949)
                .Then(FiftyItemsShouldRemain)
                .And(ShouldReceiveSuccessMessage)
                .And(TheSlotShouldShow_Items, 50)
                .ExecuteAsync();
        }

        private CRegPacket CreateCRegPacket(short amount = 1, long price = 1000, BazaarListingDuration durability = BazaarListingDuration.OneDay)
        {
            return new CRegPacket
            {
                Type = 0,
                Inventory = 1,
                Slot = 0,
                Amount = amount,
                Price = price,
                Durability = durability,
                IsPackage = false,
                Taxe = 0,
                MedalUsed = 0
            };
        }


        private async Task AttemptingToRegisterAnItem()
        {
            await Trade.ListAsync(Session, CreateCRegPacket());
        }


        private void ShouldBeToldTheFeeCannotBePaid()
        {
            ShouldReceiveMessage(Game18NConstString.NoGoldToPayFee);
        }

        private async Task RegisteringWithTheMedalTheWindowStillShows()
        {
            var listing = CreateCRegPacket();
            listing.MedalUsed = 1;
            await Trade.ListAsync(Session, listing);
        }

        private void ShouldBeToldTheMedalExpired()
        {
            ShouldReceiveModalMessage(Game18NConstString.NosMerchantExpired);
        }

        private void ShouldBeToldTheItemsAreNotHeld()
        {
            ShouldReceiveModalMessage(Game18NConstString.NoItemsToListThem);
        }

        private void ShouldBeToldTheItemCannotBeListed()
        {
            ShouldReceiveModalMessage(Game18NConstString.CantListItem);
        }

        private void CharacterHasGold_(long gold)
        {
            CharacterHasGold(gold);
        }

        private async Task AttemptingToRegisterNegativeAmount()
        {
            await Trade.ListAsync(Session, CreateCRegPacket(amount: -1));
        }

        private void CharacterHasItem_(short vnum)
        {
            CharacterHasItem(vnum);
        }

        private async Task AttemptingToRegisterAtExcessivePrice()
        {
            await Trade.ListAsync(Session, CreateCRegPacket(price: 2_000_001));
        }

        private void ShouldBeToldAMedalLiftsThePriceOfAPiece()
        {
            ShouldReceiveModalMessage(Game18NConstString.UseMedalToEnterHigherPrice, 1, 4);
        }

        private void ShouldReceivePriceLimitMessage()
        {
            ShouldReceiveModalMessage(Game18NConstString.NotExceedMaxPrice, 1, 4);
        }

        private void CharacterHasBazaarMedal()
        {
            CharacterHasMedalBonus(StaticBonusType.BazaarMedalGold);
        }

        private async Task RegisteringAnExpensiveItem()
        {
            await Trade.ListAsync(Session, CreateCRegPacket(price: 10000000));
        }


        private void ShouldReceiveSuccessMessage()
        {
            ShouldReceiveMessage(Game18NConstString.ItemAddedToBazar, MessageType.Default);
        }

        private async Task RegisteringAnItemWorthAMillionFor_(BazaarListingDuration duration)
        {
            await Trade.ListAsync(Session, CreateCRegPacket(price: 1_000_000, durability: duration));
        }

        private async Task RegisteringAnItemWorthTwoMillion()
        {
            await Trade.ListAsync(Session, CreateCRegPacket(price: 2_000_000));
        }

        private async Task AttemptingToRegisterAStackOverTheTotalLimit()
        {
            await Trade.ListAsync(Session, CreateCRegPacket(amount: 101, price: 2_000_000));
        }

        private void _GoldShouldBeLeft(long gold)
        {
            Assert.AreEqual(gold, Session.Character.Gold);
        }

        private async Task AttemptingToRegisterAboveMaxGold()
        {
            await Trade.ListAsync(Session, CreateCRegPacket(price: World.WorldConfiguration.Value.MaxGoldAmount + 1));
        }

        private async Task AttemptingToRegisterForExtendedDuration()
        {
            await Trade.ListAsync(Session, CreateCRegPacket(price: 1, durability: BazaarListingDuration.SevenDays));
        }

        private async Task AttemptingToRegisterWithInvalidDuration()
        {
            await Trade.ListAsync(Session, CreateCRegPacket(price: 1, durability: (BazaarListingDuration)7));
        }

        private void TheItemsTimeHasStarted()
        {
            var held = Session.Character.Inventory.LoadBySlotAndType(0, NoscorePocketType.Main);
            Assert.IsNotNull(held);
            held.ItemInstance.ItemDeleteTime = Instant.FromUtc(2030, 1, 1, 0, 0);
        }

        private void TheItemShouldStillBeHeld() => InventoryShouldContainItem(1012, 1);

        private void CharacterHasManyItems()
        {
            CharacterHasItem(1012, 999);
        }

        private async Task AttemptingToRegisterBeyondLimit()
        {
            await Trade.ListAsync(Session, CreateCRegPacket(amount: 949, price: 1));
        }

        private void ItemShouldRemainInInventory()
        {
            InventoryShouldContainItem(1012, 999);
        }

        private void ShouldReceiveLimitExceededMessage()
        {
            ShouldReceiveModalMessage(Game18NConstString.ListedMaxItemsNumber);
        }

        private async Task RegisteringAll_Items(int value)
        {
            await Trade.ListAsync(Session, CreateCRegPacket(amount: 999, price: 1));
        }

        private async Task AttemptingToRegister_Items(int value)
        {
            await Trade.ListAsync(Session, CreateCRegPacket(amount: 2, price: 1));
        }

        private async Task Registering_Items(int value)
        {
            await Trade.ListAsync(Session, CreateCRegPacket(amount: 949, price: 1));
        }

        private void TheSlotShouldShow_Items(int amount)
        {
            var slot = Session.LastPackets.OfType<IvnPacket>().Last().IvnSubPackets.NotNull().Single();
            Assert.AreEqual(amount, (int)slot.RareAmount);
            Assert.AreEqual(amount == 0 ? 0 : 1012, (int)slot.VNum);
        }

        private void FiftyItemsShouldRemain()
        {
            InventoryShouldContainItem(1012, 50);
        }
    }
}
