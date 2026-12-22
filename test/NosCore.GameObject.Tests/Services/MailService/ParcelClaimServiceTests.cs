//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MailService;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.MailService
{
    [TestClass]
    public class ParcelClaimServiceTests
    {
        private TestWorld World;
        private Mock<IMailHub> MailHub;
        private ParcelClaimService Claims;
        private IItemGenerationService Item;
        private ClientSession Session;
        private MailData Mail;
        private ParcelClaim? Claim;
        private bool Deleted;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Item = World.GenerateItemProvider();
            MailHub = World.Freeze<Mock<IMailHub>>();
            Claims = World.Create<ParcelClaimService>();
        }

        [TestMethod]
        public async Task AMissingGiftIsNotDeleted()
        {
            await new Spec("A missing gift is not deleted")
                .Given(NoGiftExists)
                .WhenAsync(DeletingGift)
                .Then(TheGiftShouldNotBeDeleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGiftInTheBoxIsDeleted()
        {
            await new Spec("A gift in the box is deleted")
                .GivenAsync(GiftExists)
                .WhenAsync(DeletingGift)
                .Then(TheGiftShouldBeDeleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClaimingAGiftPutsItInTheBag()
        {
            await new Spec("Claiming a gift puts it in the bag")
                .GivenAsync(GiftExists)
                .WhenAsync(ClaimingGift)
                .Then(TheClaimShouldBe_, ParcelClaimOutcome.Claimed)
                .And(TheItemShouldBeInTheBag)
                .And(TheClaimShouldNameTheItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClaimingAGiftWithAFullBagLeavesItInTheBox()
        {
            await new Spec("Claiming a gift with a full bag leaves it in the box")
                .GivenAsync(GiftExists)
                .And(InventoryIsFull)
                .WhenAsync(ClaimingGift)
                .Then(TheClaimShouldBe_, ParcelClaimOutcome.NotEnoughSpace)
                .And(NoMailShouldBeDeleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGiftThatCouldNotBeClaimedIsNotReceived()
        {
            await new Spec("A gift that could not be claimed is not received")
                .GivenAsync(GiftExists)
                .AndAsync(GiftWasAlreadyClaimed)
                .WhenAsync(ClaimingGift)
                .Then(TheClaimShouldBe_, ParcelClaimOutcome.Nothing)
                .And(NoItemShouldBeReceived)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AClaimTheMasterIsNotToldOfStandsAndIsClearedOnTheNextTry()
        {
            await new Spec("A claim the master could not be told of stands, and the next try only clears the box")
                .GivenAsync(GiftExists)
                .And(TheMasterDoesNotAnswerOnce)
                .WhenAsync(ClaimingGift)
                .AndAsync(ClaimingGift)
                .Then(TheClaimShouldBe_, ParcelClaimOutcome.Nothing)
                .And(TheItemShouldBeInTheBag)
                .And(TheMasterShouldHaveBeenToldTwice)
                .ExecuteAsync();
        }

        private void NoGiftExists()
        {
            var characterId = Session.Character.CharacterId;
            MailHub.Setup(s => s.GetMails(1, characterId, false)).ReturnsAsync(new List<MailData>());
        }

        private async Task GiftExists()
        {
            var item = Item.Create(1);
            await World.ItemInstanceDao.TryInsertOrUpdateAsync(item).OrThrowAsync();
            var characterId = Session.Character.CharacterId;
            var mail = (await World.MailDao.TryInsertOrUpdateAsync(new MailDto
            {
                ReceiverId = characterId, ItemInstanceId = item.Id, Title = "title", Message = "message"
            })).NotNull();
            Mail = new MailData { ItemInstance = (ItemInstanceDto)item, MailId = 1, MailDto = mail };
            MailHub.Setup(s => s.GetMails(1, characterId, false)).ReturnsAsync(new List<MailData> { Mail });
            MailHub.Setup(s => s.DeleteMailAsync(1, characterId, false)).ReturnsAsync(true);
            MailHub.Setup(s => s.StopShowingMailAsync(1, characterId, mail.MailId)).ReturnsAsync(true);
        }

        private void InventoryIsFull()
        {
            World.WorldConfiguration.Value.BackpackSize = 0;
        }

        private Task GiftWasAlreadyClaimed() => World.MailDao.TryDeleteAsync(Mail.MailDto.MailId);

        private void TheMasterDoesNotAnswerOnce()
        {
            var characterId = Session.Character.CharacterId;
            MailHub.SetupSequence(s => s.StopShowingMailAsync(1, characterId, Mail.MailDto.MailId))
                .ThrowsAsync(new TimeoutException())
                .ReturnsAsync(true);
        }

        private async Task DeletingGift()
        {
            Deleted = await Claims.DeleteAsync(Session.Character, 1);
        }

        private async Task ClaimingGift()
        {
            Claim = await Claims.ClaimAsync(Session, 1);
        }

        private void TheGiftShouldNotBeDeleted()
        {
            Assert.IsFalse(Deleted);
            MailHub.Verify(s => s.DeleteMailAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<bool>()), Times.Never);
        }

        private void TheGiftShouldBeDeleted()
        {
            Assert.IsTrue(Deleted);
        }

        private void TheClaimShouldBe_(ParcelClaimOutcome outcome)
        {
            Assert.AreEqual(outcome, Claim?.Outcome);
        }

        private void TheClaimShouldNameTheItem()
        {
            Assert.AreEqual((short)1, Claim?.ItemVNum);
            Assert.AreEqual(Mail.ItemInstance?.Amount, Claim?.Amount);
            Assert.AreEqual(1, Claim?.Placed.Count);
        }

        private void TheItemShouldBeInTheBag()
        {
            Assert.AreEqual(1, Session.Character.Inventory.Count);
        }

        private void NoItemShouldBeReceived()
        {
            Assert.AreEqual(0, Session.Character.Inventory.Count);
        }

        private void NoMailShouldBeDeleted()
        {
            MailHub.Verify(s => s.DeleteMailAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<bool>()), Times.Never);
            MailHub.Verify(s => s.StopShowingMailAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>()), Times.Never);
        }

        private void TheMasterShouldHaveBeenToldTwice() =>
            MailHub.Verify(s => s.StopShowingMailAsync(1, It.IsAny<long>(), Mail.MailDto.MailId), Times.Exactly(2));
    }
}
