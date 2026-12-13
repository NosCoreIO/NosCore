//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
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
using System.Linq.Expressions;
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
        private Mock<IDao<IItemInstanceDto?, Guid>> ItemInstanceDao;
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
            ItemInstanceDao = World.Freeze<Mock<IDao<IItemInstanceDto?, Guid>>>();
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
                .Given(GiftExists)
                .WhenAsync(DeletingGift)
                .Then(TheGiftShouldBeDeleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClaimingAGiftPutsItInTheBag()
        {
            await new Spec("Claiming a gift puts it in the bag")
                .Given(GiftExists)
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
                .Given(GiftExists)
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
                .Given(GiftExists)
                .And(GiftWasAlreadyClaimed)
                .WhenAsync(ClaimingGift)
                .Then(TheClaimShouldBe_, ParcelClaimOutcome.Nothing)
                .And(NoItemShouldBeReceived)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AClaimWhoseOutcomeCannotBeReadIsFinishedByRemovingTheStoredMail()
        {
            await new Spec("A claim whose outcome cannot be read is finished by removing the stored mail")
                .Given(GiftExists)
                .And(TheClaimFailsAndTheBoxCannotBeReadAgain)
                .WhenAsync(ClaimingGift)
                .Then(TheClaimShouldBe_, ParcelClaimOutcome.Claimed)
                .And(TheItemShouldBeInTheBag)
                .And(TheStoredMailShouldHaveBeenRemovedOnTheSecondTry)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AClaimWhoseOutcomeStaysUnknownLeavesTheItemWithThePlayer()
        {
            await new Spec("A claim whose outcome stays unknown leaves the item with the player")
                .Given(GiftExists)
                .And(TheClaimFailsAndTheBoxCannotBeReadAgain)
                .And(NothingCanBeRemovedEither)
                .WhenAsync(ClaimingGift)
                .Then(TheClaimShouldBe_, ParcelClaimOutcome.Claimed)
                .And(TheItemShouldBeInTheBag)
                .ExecuteAsync();
        }

        private void NoGiftExists()
        {
            var characterId = Session.Character.CharacterId;
            MailHub.Setup(s => s.GetMails(1, characterId, false)).ReturnsAsync(new List<MailData>());
        }

        private void GiftExists()
        {
            var item = Item.Create(1);
            Mail = new MailData
            {
                ItemInstance = (ItemInstanceDto)item,
                MailId = 1,
                MailDto = new MailDto
                {
                    ItemInstanceId = item.Id
                }
            };
            ItemInstanceDao.Setup(o => o.FirstOrDefaultAsync(It.IsAny<Expression<Func<IItemInstanceDto?, bool>>>()))
                .ReturnsAsync(item);
            var characterId = Session.Character.CharacterId;
            MailHub.Setup(s => s.GetMails(1, characterId, false)).ReturnsAsync(new List<MailData> { Mail });
            MailHub.Setup(s => s.DeleteMailAsync(1, characterId, false)).ReturnsAsync(true);
            MailHub.Setup(s => s.DeleteStoredMailAsync(1, characterId, false, Mail.MailDto.MailId)).ReturnsAsync(true);
        }

        private void InventoryIsFull()
        {
            World.WorldConfiguration.Value.BackpackSize = 0;
        }

        private void GiftWasAlreadyClaimed()
        {
            MailHub.Setup(s => s.DeleteMailAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<bool>())).ReturnsAsync(false);
            MailHub.Setup(s => s.DeleteStoredMailAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<bool>(), It.IsAny<long>()))
                .ReturnsAsync(false);
        }

        private void TheClaimFailsAndTheBoxCannotBeReadAgain()
        {
            var characterId = Session.Character.CharacterId;
            MailHub.SetupSequence(s => s.GetMails(1, characterId, false))
                .ReturnsAsync(new List<MailData> { Mail })
                .ThrowsAsync(new InvalidOperationException());
            MailHub.SetupSequence(s => s.DeleteStoredMailAsync(1, characterId, false, Mail.MailDto.MailId))
                .ThrowsAsync(new InvalidOperationException())
                .ReturnsAsync(true);
        }

        private void NothingCanBeRemovedEither()
        {
            var characterId = Session.Character.CharacterId;
            MailHub.SetupSequence(s => s.DeleteStoredMailAsync(1, characterId, false, Mail.MailDto.MailId))
                .ThrowsAsync(new InvalidOperationException())
                .ThrowsAsync(new InvalidOperationException());
        }

        private async Task DeletingGift()
        {
            Deleted = await Claims.DeleteAsync(Session.Character, 1);
        }

        private async Task ClaimingGift()
        {
            Claim = await Claims.ClaimAsync(Session.Character, 1);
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
            Assert.AreEqual(1, Session.Character.InventoryService.Count);
        }

        private void NoItemShouldBeReceived()
        {
            Assert.AreEqual(0, Session.Character.InventoryService.Count);
        }

        private void NoMailShouldBeDeleted()
        {
            MailHub.Verify(s => s.DeleteMailAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<bool>()), Times.Never);
            MailHub.Verify(s => s.DeleteStoredMailAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<bool>(), It.IsAny<long>()),
                Times.Never);
        }

        private void TheStoredMailShouldHaveBeenRemovedOnTheSecondTry()
        {
            var characterId = Session.Character.CharacterId;
            MailHub.Verify(s => s.DeleteStoredMailAsync(1, characterId, false, Mail.MailDto.MailId), Times.Exactly(2));
            MailHub.Verify(s => s.DeleteMailAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<bool>()), Times.Never);
        }
    }
}
