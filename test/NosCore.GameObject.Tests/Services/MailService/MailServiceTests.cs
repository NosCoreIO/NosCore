//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using Json.More;
using Json.Patch;
using Json.Pointer;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Services.MailService;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using MailData = NosCore.GameObject.InterChannelCommunication.Messages.MailData;

namespace NosCore.GameObject.Tests.Services.MailService
{
    [TestClass]
    public class MailServiceTests
    {
        private TestWorld World;
        private IMailService Service;
        private Mock<IChannelHub> ChannelHub;
        private Mock<IParcelRegistry> ParcelRegistry;
        private List<ItemDto> Items;
        private long CharacterId = 1;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();

            ChannelHub = World.Freeze<Mock<IChannelHub>>();
            ParcelRegistry = World.Freeze<Mock<IParcelRegistry>>();
            Items = new List<ItemDto>();

            Service = World.Create<GameObject.Services.MailService.MailService>();
        }

        [TestMethod]
        public async Task GetMailsShouldReturnEmptyListWhenNoMails()
        {
            await new Spec("Get mails should return empty list when no mails")
                .Given(NoMailsExist)
                .When(GettingAllMails)
                .Then(ResultShouldBeEmptyList)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GetMailsShouldReturnMailsWhenMailsExist()
        {
            await new Spec("Get mails should return mails when mails exist")
                .Given(MailsExist)
                .When(GettingAllMails)
                .Then(ResultShouldContainMails)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GetMailsShouldReturnSpecificMailWhenIdProvided()
        {
            await new Spec("Get mails should return specific mail when ID provided")
                .Given(MailsExist)
                .And(SpecificMailExists)
                .When(GettingSpecificMail)
                .Then(ResultShouldContainOneMail)
                .ExecuteAsync();
        }

        [TestMethod]
        public void AParcelBoxNumberGivenToAnotherMailKeepsThatMail()
        {
            ParcelRegistry.Setup(s => s.GetMail(CharacterId, false, 1))
                .Returns(new MailData { MailId = 1, MailDto = new MailDto { MailId = 7 } });

            Assert.IsFalse(Service.StopShowingMail(1, CharacterId, storedMailId: 6));

            ParcelRegistry.Verify(s => s.RemoveMail(It.IsAny<long>(), It.IsAny<bool>(), It.IsAny<long>(), out It.Ref<MailData?>.IsAny),
                Times.Never);
        }

        [TestMethod]
        public async Task AMailStoredByAChannelIsShownOnce()
        {
            var mail = await StoredMailAsync(isSenderCopy: false);
            var box = new ConcurrentDictionary<long, MailData>();
            ParcelRegistry.Setup(s => s.GetMails(ReceiverId, false)).Returns(box);
            ParcelRegistry.Setup(s => s.AddMail(ReceiverId, false, It.IsAny<MailData>()))
                .Returns((long _, bool _, MailData shown) =>
                {
                    shown.MailDto.BoxNumber = 4;
                    return box.TryAdd(4, shown) ? MailListing.Added : MailListing.AlreadyListed;
                });
            World.Freeze<Mock<IPubSubHub>>().Setup(s => s.GetSubscribersAsync()).ReturnsAsync([]);
            ChannelHub.Setup(s => s.GetCommunicationChannels()).ReturnsAsync([]);

            Assert.IsTrue(await Service.ShowStoredMailAsync(mail.MailId));
            Assert.IsTrue(await Service.ShowStoredMailAsync(mail.MailId));

            Assert.AreEqual(mail.MailId, box.Single().Value.MailDto.MailId);
            ParcelRegistry.Verify(s => s.AddMail(ReceiverId, false, It.IsAny<MailData>()), Times.Once);
            Assert.AreEqual((short)4, (await World.MailDao.FirstOrDefaultAsync(s => s.MailId == mail.MailId))?.BoxNumber);
        }

        [TestMethod]
        public async Task AStoredMailTheMasterAlreadyReadIsStillToldToItsReceiver()
        {
            var mail = await StoredMailAsync(isSenderCopy: false);
            ParcelRegistry.Setup(s => s.GetMails(ReceiverId, false)).Returns(Box(mail, 4));
            var hub = World.Freeze<Mock<IPubSubHub>>();
            hub.Setup(s => s.GetSubscribersAsync()).ReturnsAsync(
                [new Subscriber { ChannelId = 1, ConnectedCharacter = new Character { Id = ReceiverId, Name = "Receiver" } }]);
            ChannelHub.Setup(s => s.GetCommunicationChannels()).ReturnsAsync([new ChannelInfo { Id = 1, Host = "localhost", Name = "Channel", Type = ServerType.WorldServer }]);

            Assert.IsTrue(await Service.ShowStoredMailAsync(mail.MailId));

            hub.Verify(s => s.SendMessageAsync(It.Is<MailData>(m => m.MailDto.MailId == mail.MailId)), Times.Once);
            ParcelRegistry.Verify(s => s.AddMail(It.IsAny<long>(), It.IsAny<bool>(), It.IsAny<MailData>()), Times.Never);
        }

        [TestMethod]
        public async Task AMailStoredByAChannelThatWentDownIsShownAfterAMinute()
        {
            var mail = await StoredMailAsync(isSenderCopy: false);
            ParcelRegistry.Setup(s => s.GetMails(ReceiverId, false)).Returns(new ConcurrentDictionary<long, MailData>());
            ParcelRegistry.Setup(s => s.AddMail(ReceiverId, false, It.IsAny<MailData>()))
                .Returns((long _, bool _, MailData shown) =>
                {
                    shown.MailDto.BoxNumber = 4;
                    return MailListing.Added;
                });
            World.Freeze<Mock<IPubSubHub>>().Setup(s => s.GetSubscribersAsync()).ReturnsAsync([]);
            ChannelHub.Setup(s => s.GetCommunicationChannels()).ReturnsAsync([]);

            await Service.ShowMissedAsync();
            ParcelRegistry.Verify(s => s.AddMail(It.IsAny<long>(), It.IsAny<bool>(), It.IsAny<MailData>()), Times.Never);
            World.Clock.AdvanceMinutes(1);
            await Service.ShowMissedAsync();
            await Service.ShowMissedAsync();

            ParcelRegistry.Verify(s => s.AddMail(ReceiverId, false, It.Is<MailData>(m => m.MailDto.MailId == mail.MailId)), Times.Once);
        }

        [TestMethod]
        public async Task TheSendersCopyOfAMailIsNotShownToItsReceiver()
        {
            await StoredMailAsync(isSenderCopy: true, senderId: CharacterId);
            World.Clock.AdvanceMinutes(1);

            await Service.ShowMissedAsync();

            ParcelRegistry.Verify(s => s.AddMail(It.IsAny<long>(), It.IsAny<bool>(), It.IsAny<MailData>()), Times.Never);
        }

        [TestMethod]
        public async Task OpeningAnUnknownMailChangesNothing()
        {
            Assert.IsNull(await Service.EditMailAsync(99, Opened()));
            ParcelRegistry.Verify(s => s.UpdateMail(It.IsAny<long>(), It.IsAny<bool>(), It.IsAny<long>(), It.IsAny<MailData>()), Times.Never);
        }

        [TestMethod]
        public async Task OpeningAMailSavesItAndRefreshesTheReceiversCopy()
        {
            var mail = await StoredMailAsync(isSenderCopy: false);
            ParcelRegistry.Setup(s => s.GetMails(ReceiverId, false)).Returns(Box(mail, 4));

            var opened = (await Service.EditMailAsync(mail.MailId, Opened())).NotNull();

            Assert.IsTrue(opened.MailDto.IsOpened);
            Assert.AreEqual(4, opened.MailId);
            Assert.AreEqual(mail.Title, opened.SenderName);
            Assert.IsTrue((await World.MailDao.FirstOrDefaultAsync(m => m.MailId == mail.MailId)).NotNull().IsOpened);
            ParcelRegistry.Verify(s => s.UpdateMail(ReceiverId, false, 4, It.Is<MailData>(m => m.MailDto.IsOpened)), Times.Once);
        }

        [TestMethod]
        public async Task OpeningASenderCopyRefreshesTheSendersBox()
        {
            var sender = await World.CreateSessionAsync();
            long senderId = sender.Character.CharacterId;
            var mail = await StoredMailAsync(isSenderCopy: true, senderId);
            ParcelRegistry.Setup(s => s.GetMails(senderId, true)).Returns(Box(mail, 2));

            var opened = (await Service.EditMailAsync(mail.MailId, Opened())).NotNull();

            Assert.AreEqual(sender.Character.Name, opened.SenderName);
            ParcelRegistry.Verify(s => s.UpdateMail(senderId, true, 2, It.IsAny<MailData>()), Times.Once);
        }

        [TestMethod]
        public async Task AMailNoLongerInTheBoxIsSavedButNotRefreshed()
        {
            var mail = await StoredMailAsync(isSenderCopy: false);
            ParcelRegistry.Setup(s => s.GetMails(ReceiverId, false)).Returns(new ConcurrentDictionary<long, MailData>());

            Assert.IsNull(await Service.EditMailAsync(mail.MailId, Opened()));

            Assert.IsTrue((await World.MailDao.FirstOrDefaultAsync(m => m.MailId == mail.MailId)).NotNull().IsOpened);
            ParcelRegistry.Verify(s => s.UpdateMail(It.IsAny<long>(), It.IsAny<bool>(), It.IsAny<long>(), It.IsAny<MailData>()), Times.Never);
        }

        private const long ReceiverId = 5;

        private static JsonPatch Opened() =>
            new(PatchOperation.Replace(JsonPointer.Parse("/IsOpened"), true.AsJsonElement().AsNode()));

        private async Task<MailDto> StoredMailAsync(bool isSenderCopy, long? senderId = null) =>
            (await World.MailDao.TryInsertOrUpdateAsync(new MailDto
            {
                MailId = 11,
                ReceiverId = ReceiverId,
                SenderId = senderId,
                IsSenderCopy = isSenderCopy,
                Title = "title",
                Message = "message",
                Date = World.Clock.GetCurrentInstant(),
            })).NotNull();

        private static ConcurrentDictionary<long, MailData> Box(MailDto mail, long slot)
        {
            var box = new ConcurrentDictionary<long, MailData>();
            box.TryAdd(slot, new MailData { MailId = slot, MailDto = mail, ReceiverName = "receiver" });
            return box;
        }

        [TestMethod]
        public async Task ServiceCanBeConstructed()
        {
            await new Spec("Service can be constructed")
                .Then(ServiceShouldNotBeNull)
                .ExecuteAsync();
        }

        private List<MailData> MailResult;

        private void NoMailsExist()
        {
            ParcelRegistry.Setup(s => s.GetMails(CharacterId, false))
                .Returns(new ConcurrentDictionary<long, MailData>());
            ParcelRegistry.Setup(s => s.GetMails(CharacterId, true))
                .Returns(new ConcurrentDictionary<long, MailData>());
        }

        private void MailsExist()
        {
            var mails = new ConcurrentDictionary<long, MailData>();
            mails.TryAdd(1, new MailData { MailDto = new MailDto { MailId = 1 } });
            mails.TryAdd(2, new MailData { MailDto = new MailDto { MailId = 2 } });
            ParcelRegistry.Setup(s => s.GetMails(CharacterId, false))
                .Returns(mails);
            ParcelRegistry.Setup(s => s.GetMails(CharacterId, true))
                .Returns(new ConcurrentDictionary<long, MailData>());
        }

        private void SpecificMailExists()
        {
            ParcelRegistry.Setup(s => s.GetMail(CharacterId, false, 1))
                .Returns(new MailData { MailDto = new MailDto { MailId = 1 } });
        }

        private void GettingAllMails()
        {
            MailResult = Service.GetMails(-1, CharacterId, false);
        }

        private void GettingSpecificMail()
        {
            MailResult = Service.GetMails(1, CharacterId, false);
        }

        private void ResultShouldBeEmptyList()
        {
            Assert.IsNotNull(MailResult);
            Assert.AreEqual(0, MailResult.Count);
        }

        private void ResultShouldContainMails()
        {
            Assert.IsNotNull(MailResult);
            Assert.AreEqual(2, MailResult.Count);
        }

        private void ResultShouldContainOneMail()
        {
            Assert.IsNotNull(MailResult);
            Assert.AreEqual(1, MailResult.Count);
        }

        private void ServiceShouldNotBeNull()
        {
            Assert.IsNotNull(Service);
        }
    }
}
