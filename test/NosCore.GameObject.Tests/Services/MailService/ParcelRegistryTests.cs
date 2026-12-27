//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MailService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using NosCore.Data.WebApi;

namespace NosCore.GameObject.Tests.Services.MailService
{
    [TestClass]
    public class ParcelRegistryTests
    {
        private TestWorld World;
        private const long SenderId = 1;
        private const long ReceiverId = 2;
        private const short Seed = 1012;
        private const short Part = 2038;
        private const short Armor = 1;
        private const int MailCount = 10;

        private readonly List<ItemDto> _items = new()
        {
            new Item { VNum = Seed, Type = NoscorePocketType.Main, ItemType = ItemType.Main },
            new Item { VNum = Part, Type = NoscorePocketType.Etc, ItemType = ItemType.Part },
            new Item { VNum = Armor, Type = NoscorePocketType.Equipment, ItemType = ItemType.Armor }
        };

        private readonly List<MailDto> _storedMails = new();
        private readonly List<IItemInstanceDto?> _storedItems = new();
        private Mock<IDao<CharacterDto, long>> _characters;
        private Mock<IDao<MailDto, long>> _mails;
        private Mock<IDao<IItemInstanceDto?, Guid>> _itemInstances;
        private readonly Mock<IPubSubHub> _pubSubHub = new();
        private ParcelRegistry _registry;
        private long _lastMailId;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();

            var characters = new[]
            {
                new CharacterDto { CharacterId = SenderId, Name = "Sender" },
                new CharacterDto { CharacterId = ReceiverId, Name = "Receiver" }
            };
            _characters = DaoMock.Create<CharacterDto, long>();
            _characters.Setup(s => s.FirstOrDefaultAsync(It.IsAny<Expression<Func<CharacterDto, bool>>>()))
                .Returns<Expression<Func<CharacterDto, bool>>>(async predicate =>
                {
                    await Task.Delay(20);
                    return characters.AsQueryable().FirstOrDefault(predicate);
                });
            _characters.Setup(s => s.Where(It.IsAny<Expression<Func<CharacterDto, bool>>>()))
                .Returns((Expression<Func<CharacterDto, bool>> predicate) => (characters.AsQueryable().Where(predicate).ToList()).AsAsyncQueryable());

            _itemInstances = DaoMock.Create<IItemInstanceDto?, Guid>();
            _itemInstances.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IItemInstanceDto?>()))
                .Returns<IItemInstanceDto?>(Task.FromResult);
            _itemInstances.Setup(s => s.FirstOrDefaultAsync(It.IsAny<Expression<Func<IItemInstanceDto?, bool>>>()))
                .Returns(async () =>
                {
                    await Task.Delay(20);
                    return null;
                });
            _itemInstances.Setup(s => s.Where(It.IsAny<Expression<Func<IItemInstanceDto?, bool>>>()))
                .Returns((Expression<Func<IItemInstanceDto?, bool>> predicate) => (_storedItems.AsQueryable().Where(predicate).ToList()).AsAsyncQueryable());

            _mails = DaoMock.Create<MailDto, long>();
            _mails.Setup(s => s.LoadAllAsync()).ReturnsAsync(() => _storedMails);
            _mails.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<MailDto>()))
                .Returns<MailDto>(mail =>
                {
                    if (mail.MailId == 0)
                    {
                        mail.MailId = Interlocked.Increment(ref _lastMailId);
                    }

                    return Task.FromResult<MailDto?>(mail);
                });
        }

        [TestMethod]
        public async Task MailsSentTogetherToOneCharacterAreAllKept()
        {
            await new Spec("Mails sent together to one character are all kept")
                .GivenAsync(TheRegistryIsStartedAsync)
                .WhenAsync(SeveralGiftsAreSentAtOnce)
                .Then(TheReceiverShouldHaveEveryGift)
                .And(EveryGiftShouldHaveItsOwnId)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task StoredMailsAreAvailableAsSoonAsTheRegistryExists()
        {
            await new Spec("Stored mails are available as soon as the registry exists")
                .Given(AMailIsStored)
                .WhenAsync(TheRegistryIsStartedAsync)
                .Then(TheStoredMailShouldBeListed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AStoredMailKeepsItsNumber()
        {
            await new Spec("A stored mail keeps the number it was listed with, and one without a number gets the next")
                .Given(AMail_IsStoredWithNumber_, 1L, null as short?)
                .And(AMail_IsStoredWithNumber_, 2L, (short?)4)
                .And(AMail_IsStoredWithNumber_, 3L, (short?)2)
                .WhenAsync(TheRegistryIsStartedAsync)
                .Then(Mail_HasNumber_, 1L, 5L)
                .And(Mail_HasNumber_, 2L, 4L)
                .And(Mail_HasNumber_, 3L, 2L)
                .And(OnlyMail_IsSavedWithItsNumber, 1L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AStoredParcelIsListedWithItsItemsPocket()
        {
            await new Spec("A stored parcel's listing ends with the pocket its item goes to, not the item's type")
                .Given(AParcelOf_IsStored, Part)
                .And(AParcelOf_IsStored, Armor)
                .WhenAsync(TheRegistryIsStartedAsync)
                .Then(TheParcelOf_ShouldBeListedFor_, Part, PocketType.Etc)
                .And(TheParcelOf_ShouldBeListedFor_, Armor, PocketType.Equipment)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASentParcelIsListedWithItsItemsPocket()
        {
            await new Spec("A parcel sent while the registry runs is listed with the pocket its item goes to")
                .GivenAsync(TheRegistryIsStartedAsync)
                .WhenAsync(SeveralGiftsAreSentAtOnce)
                .Then(TheParcelOf_ShouldBeListedFor_, Seed, PocketType.Main)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AParcelShownByTwoRequestsAtOnceIsListedOnce()
        {
            await new Spec("A stored parcel two requests show at the same time is listed once, and its receiver told once")
                .GivenAsync(TheRegistryIsStartedAsync)
                .And(AParcelOf_IsStored, Seed)
                .WhenAsync(TheStoredParcelIsShownTwiceAtOnce)
                .Then(TheReceiverHasOneParcel)
                .And(TheReceiverIsToldOnce)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CharactersWithoutMailTakeNoRoom()
        {
            await TheRegistryIsStartedAsync();

            Assert.AreEqual(0, _registry.GetMails(SenderId, false).Count);
            Assert.AreSame(_registry.GetMails(SenderId, false), _registry.GetMails(ReceiverId, true));
            Assert.IsFalse(_registry.RemoveMail(SenderId, false, 0, out _));
        }

        private async Task TheStoredParcelIsShownTwiceAtOnce()
        {
            var parcel = _storedMails.Single();
            parcel.SenderId = null;
            _mails.Setup(s => s.FirstOrDefaultAsync(It.IsAny<Expression<Func<MailDto, bool>>>()))
                .ReturnsAsync(() => new MailDto
                {
                    MailId = parcel.MailId, ReceiverId = parcel.ReceiverId, Title = parcel.Title, ItemInstanceId = parcel.ItemInstanceId
                });
            // Holds both requests until each has found the parcel not listed yet.
            var bothLooked = new TaskCompletionSource();
            var looking = 0;
            _itemInstances.Setup(s => s.FirstOrDefaultAsync(It.IsAny<Expression<Func<IItemInstanceDto?, bool>>>()))
                .Returns(async () =>
                {
                    if (Interlocked.Increment(ref looking) == 2)
                    {
                        bothLooked.SetResult();
                    }

                    await bothLooked.Task;
                    return _storedItems.Single();
                });
            var channels = new Mock<IChannelHub>();
            channels.Setup(s => s.GetCommunicationChannels()).ReturnsAsync(
                [new ChannelInfo { Id = 1, Host = "localhost", Name = "Channel", Type = ServerType.WorldServer }]);
            _pubSubHub.Setup(s => s.GetSubscribersAsync()).ReturnsAsync(
                [new Subscriber { ChannelId = 1, ConnectedCharacter = new Character { Id = ReceiverId, Name = "Receiver" } }]);
            var service = new GameObject.Services.MailService.MailService(_mails.Object, _itemInstances.Object, _pubSubHub.Object,
                channels.Object, new ItemCatalog(_items), World.CreateItemGenerator(_items), _registry, _characters.Object, World.Clock);

            var shown = await Task.WhenAll(service.ShowStoredMailAsync(parcel.MailId), service.ShowStoredMailAsync(parcel.MailId))
                .WaitAsync(TimeSpan.FromSeconds(10));

            Assert.IsTrue(shown.All(s => s));
        }

        private void TheReceiverHasOneParcel() => Assert.AreEqual(1, _registry.GetMails(ReceiverId, false).Count);

        private void TheReceiverIsToldOnce() => _pubSubHub.Verify(s => s.SendMessageAsync(It.IsAny<MailData>()), Times.Once);

        private void AParcelOf_IsStored(short vnum)
        {
            var item = new ItemInstanceDto { Id = Guid.NewGuid(), ItemVNum = vnum, Amount = 1 };
            _storedItems.Add(item);
            _storedMails.Add(new MailDto
            {
                MailId = _storedMails.Count + 1, SenderId = SenderId, ReceiverId = ReceiverId, Title = "gift",
                ItemInstanceId = item.Id
            });
        }

        private void TheParcelOf_ShouldBeListedFor_(short vnum, PocketType pocket)
        {
            var parcel = (ParcelPacket)_registry.GetMails(ReceiverId, false).Values
                .First(s => s.ItemInstance?.ItemVNum == vnum)
                .GeneratePost(MailBoxType.Received);
            Assert.AreEqual((short)pocket, parcel.ParcelAttachment.NotNull().ItemType);
        }

        private void AMail_IsStoredWithNumber_(long mailId, short? number) =>
            _storedMails.Add(new MailDto
            {
                MailId = mailId, ReceiverId = ReceiverId, SenderId = SenderId, Title = "Title", Message = "Message", BoxNumber = number
            });

        private void Mail_HasNumber_(long mailId, long number) =>
            Assert.AreEqual(number, _registry.GetMails(ReceiverId, false).Values.Single(s => s.MailDto.MailId == mailId).MailId);

        private void OnlyMail_IsSavedWithItsNumber(long mailId) =>
            _mails.Verify(s => s.TryInsertOrUpdateAsync(It.Is<IEnumerable<MailDto>>(m => m.Single().MailId == mailId && m.Single().BoxNumber == 5)), Times.Once);

        private void AMailIsStored()
        {
            _storedMails.Add(new MailDto { MailId = 1, SenderId = SenderId, ReceiverId = ReceiverId, Title = "note" });
        }

        private async Task TheRegistryIsStartedAsync()
        {
            _registry = new ParcelRegistry(_characters.Object, _mails.Object, new ItemCatalog(_items), _itemInstances.Object);
            await _registry.LoadAsync();
        }

        private async Task SeveralGiftsAreSentAtOnce()
        {
            var channels = new Mock<IChannelHub>();
            channels.Setup(s => s.GetCommunicationChannels()).ReturnsAsync(new List<ChannelInfo>());
            var pubSubHub = new Mock<IPubSubHub>();
            pubSubHub.Setup(s => s.GetSubscribersAsync()).ReturnsAsync(new List<Subscriber>());
            var service = new GameObject.Services.MailService.MailService(_mails.Object, _itemInstances.Object,
                pubSubHub.Object, channels.Object, new ItemCatalog(_items),
                World.CreateItemGenerator(_items),
                _registry, _characters.Object, World.Clock);

            var results = await Task.WhenAll(Enumerable.Range(0, MailCount).Select(_ => Task.Run(() =>
                service.SendMailAsync(new MailDto { SenderId = SenderId, ReceiverId = ReceiverId, Title = "gift" },
                    Seed, 1, 0, 0))));
            Assert.IsTrue(results.All(sent => sent));
        }

        private void TheReceiverShouldHaveEveryGift()
        {
            Assert.AreEqual(MailCount, _registry.GetMails(ReceiverId, false).Count);
        }

        private void EveryGiftShouldHaveItsOwnId()
        {
            var mails = _registry.GetMails(ReceiverId, false);
            Assert.IsTrue(mails.All(s => s.Key == s.Value.MailId));
            Assert.AreEqual(MailCount, mails.Values.Select(s => s.MailDto.MailId).Distinct().Count());
        }

        private void TheStoredMailShouldBeListed()
        {
            var mail = _registry.GetMail(ReceiverId, false, 0);
            Assert.IsNotNull(mail);
            Assert.AreEqual("Sender", mail.SenderName);
            Assert.AreEqual("Receiver", mail.ReceiverName);
        }
    }
}
