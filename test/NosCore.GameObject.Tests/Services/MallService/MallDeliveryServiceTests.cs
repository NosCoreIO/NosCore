//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MailService;
using NosCore.GameObject.Services.MallService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.MallService
{
    [TestClass]
    public class MallDeliveryServiceTests
    {
        private const short Juice = 1012;
        private const short Bread = 1013;
        private const short UnknownItem = 32000;

        private TestWorld World;
        private ClientSession Session;
        private ClientSession Other;
        private Mock<IMailHub> MailHub;
        private MallDeliveryService Service;
        private ParcelPostService Post;
        private readonly List<long> _shown = [];
        private bool _storageFails;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Other = await World.CreateSessionAsync();
            MailHub = World.Freeze<Mock<IMailHub>>();
            TheMasterAnswers();
            var items = DaoMock.Create<IItemInstanceDto?, Guid>();
            items.Setup(d => d.TryInsertOrUpdateAsync(It.IsAny<IItemInstanceDto?>()))
                .Returns((IItemInstanceDto? i) => _storageFails ? Task.FromResult<IItemInstanceDto?>(null) : World.ItemInstanceDao.TryInsertOrUpdateAsync(i));
            World.Inject(items.Object);
            Post = World.Create<ParcelPostService>();
            World.Inject<IParcelPostService>(Post);
            Service = World.Create<MallDeliveryService>();
            Session.LastPackets.Clear();
        }

        [TestMethod]
        public async Task PendingItemsAreSentInTheOrderTheyWereBought()
        {
            await new Spec("Every pending item is sent, the oldest purchase first")
                .GivenAsync(_WasBought_MinutesAgo, Bread, 1)
                .AndAsync(_WasBought_MinutesAgo, Juice, 10)
                .WhenAsync(DeliveringThePendingItems)
                .ThenAsync(TheParcelsHold_, new[] { Juice, Bread })
                .AndAsync(EveryParcelComesFromTheNosMall)
                .And(EveryDeliveryIsMarkedDelivered)
                .And(ThanksAreSentFor_, new[] { Juice, Bread })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherCharactersItemStaysWhereItIs()
        {
            await new Spec("An item paid for by another character is not sent to this one")
                .GivenAsync(AnItemWasBoughtForTheOtherCharacter)
                .WhenAsync(DeliveringThePendingItems)
                .ThenAsync(NoParcelIsStored)
                .And(TheOtherCharactersItemIsStillPending)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemAlreadyDeliveredIsNotSentAgain()
        {
            await new Spec("An item delivered earlier is not sent a second time")
                .GivenAsync(AnItemWasAlreadyDelivered)
                .WhenAsync(DeliveringThePendingItems)
                .ThenAsync(NoParcelIsStored)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AParcelThatCannotBeStoredLeavesTheItemPending()
        {
            await new Spec("When the parcel cannot be stored the item stays pending and no thanks are given")
                .GivenAsync(_WasBought_MinutesAgo, Juice, 1)
                .And(StorageFails)
                .WhenAsync(DeliveringThePendingItems)
                .Then(TheItemIsStillPending)
                .And(NoThanksAreSent)
                .And(NothingIsHeldInMemory)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedItemIsSentOnTheNextSync()
        {
            await new Spec("An item whose parcel could not be stored is sent on the next sync")
                .GivenAsync(_WasBought_MinutesAgo, Juice, 1)
                .And(StorageFails)
                .AndAsync(DeliveringThePendingItems)
                .And(StorageWorksAgain)
                .WhenAsync(DeliveringThePendingItems)
                .ThenAsync(TheParcelsHold_, new[] { Juice })
                .And(EveryDeliveryIsMarkedDelivered)
                .And(ThanksAreSentFor_, new[] { Juice })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemBoughtWhileTheMasterIsDownArrivesOnce()
        {
            await new Spec("An item delivered while the master server is down is stored once, and shown when the master is back")
                .GivenAsync(_WasBought_MinutesAgo, Juice, 1)
                .And(TheMasterDoesNotAnswer)
                .AndAsync(DeliveringThePendingItems)
                .AndAsync(DeliveringThePendingItems)
                .And(TheMasterAnswers)
                .WhenAsync(HeldParcelsAreRetried)
                .ThenAsync(TheParcelsHold_, new[] { Juice })
                .And(EveryDeliveryIsMarkedDelivered)
                .AndAsync(TheParcelIsShownOnce)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnknownItemDoesNotHoldUpTheOthers()
        {
            await new Spec("An item the server does not know stays pending, and the ones bought after it are sent")
                .GivenAsync(_WasBought_MinutesAgo, UnknownItem, 10)
                .AndAsync(_WasBought_MinutesAgo, Juice, 1)
                .WhenAsync(DeliveringThePendingItems)
                .ThenAsync(TheParcelsHold_, new[] { Juice })
                .And(Only_IsStillPending, UnknownItem)
                .ExecuteAsync();
        }

        private void TheMasterAnswers() =>
            MailHub.Setup(h => h.ShowStoredMailAsync(It.IsAny<long>())).Callback<long>(_shown.Add).ReturnsAsync(true);

        private void TheMasterDoesNotAnswer() =>
            MailHub.Setup(h => h.ShowStoredMailAsync(It.IsAny<long>())).ThrowsAsync(new TimeoutException());

        private void StorageFails() => _storageFails = true;

        private void StorageWorksAgain() => _storageFails = false;

        private Task HeldParcelsAreRetried() => Post.RetryAsync();

        private Task _WasBought_MinutesAgo(short vnum, int minutes) =>
            StoreAsync(Session.Character.CharacterId, vnum, minutes, null);

        private Task AnItemWasBoughtForTheOtherCharacter() =>
            StoreAsync(Other.Character.CharacterId, Juice, 1, null);

        private Task AnItemWasAlreadyDelivered() =>
            StoreAsync(Session.Character.CharacterId, Juice, 10, World.Clock.GetCurrentInstant());

        private async Task StoreAsync(long characterId, short vnum, int minutesAgo, Instant? deliveredAt) =>
            Assert.IsNotNull(await World.MallDeliveryDao.TryInsertOrUpdateAsync(new MallDeliveryDto
            {
                Id = Guid.NewGuid(),
                CharacterId = characterId,
                VNum = vnum,
                Amount = 1,
                CreatedAt = World.Clock.GetCurrentInstant().Minus(Duration.FromMinutes(minutesAgo)),
                DeliveredAt = deliveredAt,
            }));

        private Task DeliveringThePendingItems() =>
            Service.DeliverPendingAsync(Session.Character);

        private async Task TheParcelsHold_(short[] vnums)
        {
            var items = (await World.ItemInstanceDao.LoadAllAsync()).ToDictionary(i => i.NotNull().Id, i => i.NotNull().ItemVNum);
            CollectionAssert.AreEqual(vnums, (await ParcelsAsync()).Select(m => items[m.ItemInstanceId ?? Guid.Empty]).ToArray());
        }

        private async Task EveryParcelComesFromTheNosMall() =>
            Assert.IsTrue((await ParcelsAsync()).All(m => m.Title == MailSenders.NosMall && m.SenderId == null));

        private async Task NoParcelIsStored() => Assert.AreEqual(0, (await ParcelsAsync()).Count);

        private async Task TheParcelIsShownOnce() => Assert.AreEqual((await ParcelsAsync()).Single().MailId, _shown.Single());

        private void NothingIsHeldInMemory() => Assert.AreEqual(0, Post.Held.Count);

        private void Only_IsStillPending(short vnum) =>
            Assert.AreEqual(vnum, Deliveries(Session).Single(d => d.DeliveredAt == null).VNum);

        private async Task<List<MailDto>> ParcelsAsync() =>
            (await World.MailDao.LoadAllAsync()).OrderBy(m => m.MailId).ToList();

        private void EveryDeliveryIsMarkedDelivered() =>
            Assert.IsTrue(Deliveries(Session).All(d => d.DeliveredAt == World.Clock.GetCurrentInstant()));

        private void TheItemIsStillPending() => Assert.IsNull(Deliveries(Session).Single().DeliveredAt);

        private void TheOtherCharactersItemIsStillPending() => Assert.IsNull(Deliveries(Other).Single().DeliveredAt);

        private void ThanksAreSentFor_(short[] vnums)
        {
            var thanks = Session.LastPackets.OfType<InfoiPacket>().ToList();
            Assert.AreEqual(vnums.Length, thanks.Count);
            for (var i = 0; i < vnums.Length; i++)
            {
                PacketAssert.AreEqual(new InfoiPacket
                {
                    Message = Game18NConstString.ThanksPurchaseInNosmall,
                    ArgumentType = 1,
                    Game18NArguments = { vnums[i] }
                }, thanks[i]);
            }
        }

        private void NoThanksAreSent() => Assert.AreEqual(0, Session.LastPackets.OfType<InfoiPacket>().Count());

        private List<MallDeliveryDto> Deliveries(ClientSession session) =>
            World.MallDeliveryDao.LoadAll().Where(d => d.CharacterId == session.Character.CharacterId).ToList();
    }
}
