//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.WebApi;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.BazaarService
{
    [TestClass]
    public class BazaarOperationReplayTests
    {
        private const long Seller = 1;
        private const long Buyer = 2;

        private TestWorld World;
        private BazaarTestMaster Master;
        private long ListingId;
        private long OtherListingId;
        private Guid OperationId;
        private BazaarLink? Modified;
        private BazaarClaim? FirstClaim;
        private BazaarClaim? Claim;
        private bool Answer;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Master = World.Create<BazaarTestMaster>();
            ListingId = await Master.ListAsync(Seller, "seller", 1012, 10, 50);
        }

        [TestMethod]
        public async Task ARetriedPriceChangeAnswersWithTheListingAgain()
        {
            await new Spec("A retried price change answers with the listing again")
                .GivenAsync(TheSellerChangesThePriceTo_, 80L)
                .WhenAsync(TheSameChangeIsRetriedWithPrice_, 90L)
                .Then(TheChangeShouldAnswerWithTheListing)
                .And(ThePriceShouldBe_, 80L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APriceChangeIdReusedOnAnotherListingIsRefused()
        {
            await new Spec("A price change id reused on another listing is refused")
                .GivenAsync(TheSellerHasASecondListing)
                .AndAsync(TheSellerChangesThePriceTo_, 80L)
                .WhenAsync(TheSameChangeIsSentForTheSecondListing)
                .Then(TheChangeShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARetriedCollectionAnswersWithTheSameClaim()
        {
            await new Spec("A retried collection answers with the same claim")
                .GivenAsync(TheBuyerBuysAndSettles_, (short)3)
                .AndAsync(TheSellerCollects)
                .WhenAsync(TheSameCollectionIsRetried)
                .Then(TheRetryShouldPayTheSameClaim)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACollectionIdReusedByAnotherCharacterIsRefused()
        {
            await new Spec("A collection id reused by another character is refused")
                .GivenAsync(TheBuyerBuysAndSettles_, (short)3)
                .AndAsync(TheSellerCollects)
                .WhenAsync(TheSameCollectionIsSentByTheBuyer)
                .Then(TheCollectionShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACompensatedCollectionIsNotPaidOnRetry()
        {
            await new Spec("A compensated collection is not paid on retry")
                .GivenAsync(TheBuyerBuysAndSettles_, (short)3)
                .AndAsync(TheSellerCollects)
                .AndAsync(TheOperationIsCompensated)
                .WhenAsync(TheSameCollectionIsRetried)
                .Then(TheCollectionShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SettlingAnUnknownOperationIsRefused()
        {
            await new Spec("Settling an unknown operation is refused")
                .WhenAsync(AnUnknownOperationIsSettled)
                .Then(TheAnswerShouldBe_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SettlingTwiceStillReportsSettled()
        {
            await new Spec("Settling twice still reports settled")
                .GivenAsync(TheBuyerBuysAndSettles_, (short)3)
                .WhenAsync(TheOperationIsSettled)
                .Then(TheAnswerShouldBe_, true)
                .And(TheListingShouldHold_, (short)7)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SettlingACompensatedBuyIsRefused()
        {
            await new Spec("Settling a compensated buy is refused")
                .GivenAsync(TheBuyerBuys_, (short)3)
                .AndAsync(TheOperationIsCompensated)
                .WhenAsync(TheOperationIsSettled)
                .Then(TheAnswerShouldBe_, false)
                .And(TheListingShouldHold_, (short)10)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABuyIdReusedOnAnotherListingIsRefused()
        {
            await new Spec("A buy id reused on another listing is refused")
                .GivenAsync(TheSellerHasASecondListing)
                .AndAsync(TheBuyerBuys_, (short)3)
                .WhenAsync(TheSameBuyIsSentForTheSecondListing)
                .Then(TheAnswerShouldBe_, false)
                .And(TheSecondListingShouldHold_, (short)10)
                .ExecuteAsync();
        }

        private async Task TheSellerHasASecondListing() =>
            OtherListingId = await Master.ListAsync(Seller, "seller", 1012, 10, 50);

        private async Task TheSellerChangesThePriceTo_(long price)
        {
            OperationId = Guid.NewGuid();
            Modified = await Master.Hub.ModifyBazaarAsync(OperationId, ListingId, Seller, price);
        }

        private async Task TheSameChangeIsRetriedWithPrice_(long price) =>
            Modified = await Master.Hub.ModifyBazaarAsync(OperationId, ListingId, Seller, price);

        private async Task TheSameChangeIsSentForTheSecondListing() =>
            Modified = await Master.Hub.ModifyBazaarAsync(OperationId, OtherListingId, Seller, 80);

        private async Task TheBuyerBuys_(short amount)
        {
            OperationId = Guid.NewGuid();
            Answer = await Master.Hub.BuyBazaarAsync(OperationId, ListingId, amount, 50, Buyer);
        }

        private async Task TheBuyerBuysAndSettles_(short amount)
        {
            await TheBuyerBuys_(amount);
            await Master.Hub.SettleBazaarAsync(OperationId);
        }

        private async Task TheSameBuyIsSentForTheSecondListing() =>
            Answer = await Master.Hub.BuyBazaarAsync(OperationId, OtherListingId, 3, 50, Buyer);

        private async Task TheSellerCollects()
        {
            OperationId = Guid.NewGuid();
            FirstClaim = await Master.Hub.ClaimBazaarAsync(OperationId, ListingId, Seller);
        }

        private async Task TheSameCollectionIsRetried() =>
            Claim = await Master.Hub.ClaimBazaarAsync(OperationId, ListingId, Seller);

        private async Task TheSameCollectionIsSentByTheBuyer() =>
            Claim = await Master.Hub.ClaimBazaarAsync(OperationId, ListingId, Buyer);

        private Task TheOperationIsCompensated() => Master.Hub.CompensateBazaarAsync(OperationId);

        private async Task TheOperationIsSettled() => Answer = await Master.Hub.SettleBazaarAsync(OperationId);

        private async Task AnUnknownOperationIsSettled() => Answer = await Master.Hub.SettleBazaarAsync(Guid.NewGuid());

        private void TheChangeShouldAnswerWithTheListing() =>
            Assert.AreEqual(ListingId, Modified.NotNull().BazaarItem.NotNull().BazaarItemId);

        private void TheChangeShouldBeRefused() => Assert.IsNull(Modified);

        private void ThePriceShouldBe_(long price) =>
            Assert.AreEqual(price, Master.Registry.GetById(ListingId).NotNull().BazaarItem.NotNull().Price);

        private void TheRetryShouldPayTheSameClaim()
        {
            var first = FirstClaim.NotNull();
            var retry = Claim.NotNull();
            Assert.AreEqual((short)3, retry.SoldAmount);
            Assert.AreEqual(first.SoldAmount, retry.SoldAmount);
            Assert.AreEqual(first.Gold, retry.Gold);
            Assert.AreEqual(first.Taxes, retry.Taxes);
        }

        private void TheCollectionShouldBeRefused() => Assert.IsNull(Claim);

        private void TheAnswerShouldBe_(bool answer) => Assert.AreEqual(answer, Answer);

        private void TheListingShouldHold_(short amount) =>
            Assert.AreEqual(amount, Master.Registry.GetById(ListingId).NotNull().ItemInstance.NotNull().Amount);

        private void TheSecondListingShouldHold_(short amount) =>
            Assert.AreEqual(amount, Master.Registry.GetById(OtherListingId).NotNull().ItemInstance.NotNull().Amount);
    }
}
