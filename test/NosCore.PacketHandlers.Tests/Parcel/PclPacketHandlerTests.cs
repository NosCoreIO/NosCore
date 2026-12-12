//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MailService;
using NosCore.PacketHandlers.Parcel;
using NosCore.Packets.ClientPackets.Parcel;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Parcel
{
    [TestClass]
    public class PclPacketHandlerTests
    {
        private TestWorld World;
        private Mock<IMailHub> MailHttpClient;
        private PclPacketHandler PclPacketHandler;
        private IItemGenerationService Item;
        private ClientSession Session;
        private Mock<IDao<IItemInstanceDto?, Guid>> ItemInstanceDao;
        private MailData Mail;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.UseReal<IParcelClaimService, ParcelClaimService>();
            Session = await World.CreateSessionAsync();
            Item = World.GenerateItemProvider();
            MailHttpClient = World.Freeze<Mock<IMailHub>>();
            ItemInstanceDao = World.Freeze<Mock<IDao<IItemInstanceDto?, Guid>>>();
            PclPacketHandler = World.Create<PclPacketHandler>();
        }

        [TestMethod]
        public async Task GiftNotFoundShouldReturnNoPacket()
        {
            await new Spec("Gift not found should return no packet")
                .Given(NoGiftExists)
                .WhenAsync(DeletingGift)
                .Then(NoParcelPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DeletingGiftShouldReturnDeletePacket()
        {
            await new Spec("Deleting gift should return delete packet")
                .Given(GiftExists)
                .WhenAsync(DeletingGift)
                .Then(DeleteParcelPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReceivingGiftShouldReturnReceivePacket()
        {
            await new Spec("Receiving gift should return receive packet")
                .Given(GiftExists)
                .WhenAsync(ReceivingGift)
                .Then(ReceiveParcelPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OneClickOnAParcelAnswersTheBagTheChatLineAndTheParcelOnce()
        {
            await new Spec("One click on a parcel answers the bag, the chat line and the parcel once")
                .Given(GiftExists)
                .WhenAsync(ClickingTakeOnTheParcel)
                .Then(TheBagTheChatLineAndTheParcelShouldBeSentInThatOrder)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReceivingGiftWithNoSpaceShouldReturnNoSpacePacket()
        {
            await new Spec("Receiving gift with no space should return no space packet")
                .Given(GiftExists)
                .And(InventoryIsFull)
                .WhenAsync(ReceivingGift)
                .Then(NoSpaceParcelPacketShouldBeSent)
                .And(TheFullInventoryWindowShouldBeShown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGiftIdBelowZeroIsIgnored()
        {
            await new Spec("A gift id below zero is ignored")
                .Given(GiftExists)
                .WhenAsync(ReceivingGiftWithIdBelowZero)
                .Then(NoItemShouldBeReceived)
                .And(NoMailShouldBeDeleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGiftThatCouldNotBeClaimedIsNotReceived()
        {
            await new Spec("A gift that could not be claimed is not received")
                .Given(GiftExists)
                .And(GiftWasAlreadyClaimed)
                .WhenAsync(ReceivingGift)
                .Then(NoItemShouldBeReceived)
                .And(NoParcelPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AClaimWhoseOutcomeCannotBeReadIsFinishedByRemovingTheStoredMail()
        {
            await new Spec("A claim whose outcome cannot be read is finished by removing the stored mail")
                .Given(GiftExists)
                .And(TheClaimFailsAndTheBoxCannotBeReadAgain)
                .WhenAsync(ReceivingGift)
                .Then(TheItemShouldBeInTheBag)
                .And(ReceiveParcelPacketShouldBeSent)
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
                .WhenAsync(ReceivingGift)
                .Then(TheItemShouldBeInTheBag)
                .And(ReceiveParcelPacketShouldBeSent)
                .ExecuteAsync();
        }

        private void NoGiftExists()
        {
            var characterId = Session.Character.CharacterId;
            MailHttpClient.Setup(s => s.GetMails(1, characterId, false)).ReturnsAsync(new List<MailData>());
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
            MailHttpClient.Setup(s => s.GetMails(1, characterId, false)).ReturnsAsync(new List<MailData> { Mail });
            MailHttpClient.Setup(s => s.GetMails(-1, characterId, false)).ReturnsAsync(new List<MailData> { Mail });
            MailHttpClient.Setup(s => s.DeleteMailAsync(1, characterId, false)).ReturnsAsync(true);
            MailHttpClient.Setup(s => s.DeleteStoredMailAsync(1, characterId, false, Mail.MailDto.MailId)).ReturnsAsync(true);
        }

        private void TheClaimFailsAndTheBoxCannotBeReadAgain()
        {
            var characterId = Session.Character.CharacterId;
            MailHttpClient.SetupSequence(s => s.GetMails(1, characterId, false))
                .ReturnsAsync(new List<MailData> { Mail })
                .ThrowsAsync(new InvalidOperationException());
            MailHttpClient.SetupSequence(s => s.DeleteStoredMailAsync(1, characterId, false, Mail.MailDto.MailId))
                .ThrowsAsync(new InvalidOperationException())
                .ReturnsAsync(true);
        }

        private void NothingCanBeRemovedEither()
        {
            var characterId = Session.Character.CharacterId;
            MailHttpClient.SetupSequence(s => s.DeleteStoredMailAsync(1, characterId, false, Mail.MailDto.MailId))
                .ThrowsAsync(new InvalidOperationException())
                .ThrowsAsync(new InvalidOperationException());
        }

        private void TheItemShouldBeInTheBag()
        {
            Assert.AreEqual(1, Session.Character.InventoryService.Count);
        }

        private void TheStoredMailShouldHaveBeenRemovedOnTheSecondTry()
        {
            var characterId = Session.Character.CharacterId;
            MailHttpClient.Verify(s => s.DeleteStoredMailAsync(1, characterId, false, Mail.MailDto.MailId), Times.Exactly(2));
            MailHttpClient.Verify(s => s.DeleteMailAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<bool>()), Times.Never);
        }

        private void GiftWasAlreadyClaimed()
        {
            MailHttpClient.Setup(s => s.DeleteMailAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<bool>())).ReturnsAsync(false);
            MailHttpClient.Setup(s => s.DeleteStoredMailAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<bool>(), It.IsAny<long>()))
                .ReturnsAsync(false);
        }

        private async Task ReceivingGiftWithIdBelowZero()
        {
            await PclPacketHandler.ExecuteAsync(new PclPacket
            {
                Type = 4,
                GiftId = -1
            }, Session);
        }

        private void NoItemShouldBeReceived()
        {
            Assert.AreEqual(0, Session.Character.InventoryService.Count);
        }

        private void NoMailShouldBeDeleted()
        {
            MailHttpClient.Verify(s => s.DeleteMailAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<bool>()), Times.Never);
            MailHttpClient.Verify(s => s.DeleteStoredMailAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<bool>(), It.IsAny<long>()),
                Times.Never);
        }

        private void InventoryIsFull()
        {
            World.WorldConfiguration.Value.BackpackSize = 0;
        }

        private async Task DeletingGift()
        {
            await PclPacketHandler.ExecuteAsync(new PclPacket
            {
                Type = 5,
                GiftId = 1
            }, Session);
        }

        private async Task ReceivingGift()
        {
            await PclPacketHandler.ExecuteAsync(new PclPacket
            {
                Type = 4,
                GiftId = 1
            }, Session);
        }

        private async Task ClickingTakeOnTheParcel()
        {
            Session.LastPackets.Clear();
            await PclPacketHandler.ExecuteAsync(new PclPacket { Type = 4, GiftId = 1 }, Session);
            await PclPacketHandler.ExecuteAsync(new PclPacket { Type = 2, GiftId = 1 }, Session);
        }

        private void TheBagTheChatLineAndTheParcelShouldBeSentInThatOrder()
        {
            var sent = Session.LastPackets.ToList();
            Assert.AreEqual(3, sent.Count);
            var bag = sent[0] as IvnPacket;
            Assert.AreEqual((short)1, bag?.IvnSubPackets?.Single().VNum);
            var expectedLine = new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = Session.Character.VisualId,
                Type = SayColorType.Red,
                Message = Game18NConstString.ParcelReceived,
                ArgumentType = 2,
            };
            expectedLine.Game18NArguments.Add("1");
            expectedLine.Game18NArguments.Add(Mail.ItemInstance?.Amount ?? 0);
            PacketAssert.AreEqual(expectedLine, sent[1] as SayiPacket);
            PacketAssert.AreEqual(new ParcelPacket { Type = ParcelPacketType.Received, Box = MailBoxType.Received, Id = 1 },
                sent[2] as ParcelPacket);
        }

        private void NoParcelPacketShouldBeSent()
        {
            var packet = (ParcelPacket?)Session.LastPackets.FirstOrDefault(s => s is ParcelPacket);
            Assert.IsNull(packet);
        }

        private void DeleteParcelPacketShouldBeSent()
        {
            var packet = (ParcelPacket?)Session.LastPackets.FirstOrDefault(s => s is ParcelPacket);
            Assert.IsTrue(packet?.Type == ParcelPacketType.Deleted);
        }

        private void ReceiveParcelPacketShouldBeSent()
        {
            var packet = (ParcelPacket?)Session.LastPackets.FirstOrDefault(s => s is ParcelPacket);
            Assert.IsTrue(packet?.Type == ParcelPacketType.Received);
        }

        private void NoSpaceParcelPacketShouldBeSent() =>
            PacketAssert.AreEqual(new ParcelPacket { Type = ParcelPacketType.NotEnoughSpace, Box = MailBoxType.Received, Id = 1 },
                Session.LastPackets.OfType<ParcelPacket>().Single());

        private void TheFullInventoryWindowShouldBeShown()
        {
            PacketAssert.AreEqual(new InfoiPacket { Message = Game18NConstString.FullInventory },
                Session.LastPackets.OfType<InfoiPacket>().Single());
            Assert.IsFalse(Session.LastPackets.OfType<MsgiPacket>().Any());
        }
    }
}
