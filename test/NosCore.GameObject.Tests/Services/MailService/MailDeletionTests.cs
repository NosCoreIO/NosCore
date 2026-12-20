//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core;
using NosCore.Data.Dto;
using NosCore.Packets.Enumerations;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Services.MailService;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using Character = NosCore.Data.WebApi.Character;

namespace NosCore.GameObject.Tests.Services.MailService
{
    [TestClass]
    public class MailDeletionTests
    {
        private const long ReceiverId = 5;
        private const long BoxSlot = 3;

        private TestWorld World;
        private IMailService Service;
        private Mock<IParcelRegistry> ParcelRegistry;
        private Mock<IPubSubHub> PubSubHub;
        private MailDto Mail = new();
        private ItemInstanceDto? Attachment;
        private bool Deleted;
        private List<MailData> Mails = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            ParcelRegistry = World.Freeze<Mock<IParcelRegistry>>();
            PubSubHub = World.Freeze<Mock<IPubSubHub>>();
            World.Freeze<Mock<IChannelHub>>().Setup(s => s.GetCommunicationChannels()).ReturnsAsync(
            [
                new ChannelInfo { Id = 1, Host = "localhost", Type = ServerType.WorldServer },
                new ChannelInfo { Id = 2, Host = "localhost", Type = ServerType.LoginServer }
            ]);
            PubSubHub.Setup(s => s.GetSubscribersAsync()).ReturnsAsync(new List<Subscriber>());
            ParcelRegistry.Setup(s => s.GetMails(It.IsAny<long>(), It.IsAny<bool>()))
                .Returns(() => new ConcurrentDictionary<long, MailData>());
            Service = World.Create<GameObject.Services.MailService.MailService>();
        }

        [TestMethod]
        public async Task DeletingANoteTellsTheConnectedReceiver()
        {
            await new Spec("Deleting a note tells the connected receiver")
                .GivenAsync(TheReceiverHasANote)
                .And(TheReceiverIsPlayingOnChannel_, 1L)
                .WhenAsync(TheReceiverDeletesIt)
                .Then(TheDeletionShouldBeAccepted)
                .AndAsync(TheMailShouldBeGoneFromTheDatabase)
                .And(TheBoxSlotShouldBeFreed)
                .And(TheReceiverShouldBeToldTheSlotIsEmpty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AReceiverOnlyConnectedToTheLoginServerIsNotTold()
        {
            await new Spec("A receiver only connected to the login server is not told")
                .GivenAsync(TheReceiverHasANote)
                .And(TheReceiverIsPlayingOnChannel_, 2L)
                .WhenAsync(TheReceiverDeletesIt)
                .Then(TheDeletionShouldBeAccepted)
                .And(NobodyShouldBeTold)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DeletingAParcelDeletesItsAttachment()
        {
            await new Spec("Deleting a parcel deletes its attachment")
                .GivenAsync(TheReceiverHasAParcel)
                .And(TheReceiverIsPlayingOnChannel_, 1L)
                .WhenAsync(TheReceiverDeletesIt)
                .Then(TheDeletionShouldBeAccepted)
                .AndAsync(TheAttachmentShouldBeGone)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DeletingAMailAlreadyGoneFromTheDatabaseIsRefused()
        {
            await new Spec("Deleting a mail already gone from the database is refused")
                .Given(TheBoxStillShowsAMailTheDatabaseLost)
                .WhenAsync(TheReceiverDeletesIt)
                .Then(TheDeletionShouldBeRefused)
                .And(TheBoxSlotShouldBeKept)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DeletingAnEmptySlotIsRefused()
        {
            await new Spec("Deleting an empty slot is refused")
                .WhenAsync(TheReceiverDeletesIt)
                .Then(TheDeletionShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AskingForAnEmptySlotGivesNoMail()
        {
            await new Spec("Asking for an empty slot gives no mail")
                .When(TheReceiverAsksForTheSlot)
                .Then(NoMailShouldBeGiven)
                .ExecuteAsync();
        }

        private async Task TheReceiverHasANote()
        {
            Mail = (await World.MailDao.TryInsertOrUpdateAsync(new MailDto
            {
                ReceiverId = ReceiverId,
                Title = "title",
                Message = "message"
            })).NotNull();
            ParcelRegistry.Setup(s => s.GetMail(ReceiverId, false, BoxSlot)).Returns(new MailData
            {
                MailId = BoxSlot, MailDto = Mail, ReceiverName = "receiver", ItemInstance = Attachment
            });
        }

        private async Task TheReceiverHasAParcel()
        {
            Attachment = (ItemInstanceDto)(await World.ItemInstanceDao.TryInsertOrUpdateAsync(new ItemInstanceDto
            {
                Id = Guid.NewGuid(), ItemVNum = 1012, Amount = 1
            })).NotNull();
            await TheReceiverHasANote();
        }

        private void TheBoxStillShowsAMailTheDatabaseLost() =>
            ParcelRegistry.Setup(s => s.GetMail(ReceiverId, false, BoxSlot)).Returns(new MailData
            {
                MailId = BoxSlot, MailDto = new MailDto { MailId = 404, ReceiverId = ReceiverId }, ReceiverName = "receiver"
            });

        private void TheReceiverIsPlayingOnChannel_(long channelId) =>
            PubSubHub.Setup(s => s.GetSubscribersAsync()).ReturnsAsync(
            [
                new Subscriber
                {
                    ChannelId = channelId,
                    ConnectedCharacter = new Character { Id = ReceiverId, Name = "receiver" }
                }
            ]);

        private async Task TheReceiverDeletesIt() => Deleted = await Service.DeleteMailAsync(BoxSlot, ReceiverId, false);

        private void TheReceiverAsksForTheSlot() => Mails = Service.GetMails(BoxSlot, ReceiverId, false);

        private void TheDeletionShouldBeAccepted() => Assert.IsTrue(Deleted);

        private void TheDeletionShouldBeRefused() => Assert.IsFalse(Deleted);

        private async Task TheMailShouldBeGoneFromTheDatabase() =>
            Assert.IsNull(await World.MailDao.FirstOrDefaultAsync(s => s.MailId == Mail.MailId));

        private async Task TheAttachmentShouldBeGone()
        {
            var id = Attachment.NotNull().Id;
            Assert.IsNull(await World.ItemInstanceDao.FirstOrDefaultAsync(s => s.Id == id));
        }

        private void TheBoxSlotShouldBeFreed() =>
            ParcelRegistry.Verify(s => s.RemoveMail(ReceiverId, false, BoxSlot, out It.Ref<MailData?>.IsAny), Times.Once);

        private void TheBoxSlotShouldBeKept() =>
            ParcelRegistry.Verify(s => s.RemoveMail(It.IsAny<long>(), It.IsAny<bool>(), It.IsAny<long>(), out It.Ref<MailData?>.IsAny),
                Times.Never);

        private void TheReceiverShouldBeToldTheSlotIsEmpty() =>
            PubSubHub.Verify(s => s.SendMessageAsync(It.Is<DeleteMailData>(d =>
                d.CharacterId == ReceiverId && d.MailId == BoxSlot && d.Box == MailBoxType.Received)), Times.Once);

        private void NobodyShouldBeTold() =>
            PubSubHub.Verify(s => s.SendMessageAsync(It.IsAny<IMessage>()), Times.Never);

        private void NoMailShouldBeGiven() => Assert.AreEqual(0, Mails.Count);
    }
}
