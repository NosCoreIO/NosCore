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
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.Networking.ClientSession;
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

        private TestWorld World;
        private ClientSession Session;
        private ClientSession Other;
        private Mock<IMailHub> MailHub;
        private readonly List<MailRequest> _mails = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Other = await World.CreateSessionAsync();
            MailHub = World.Freeze<Mock<IMailHub>>();
            TheMailServiceAccepts_(true);
            Session.LastPackets.Clear();
        }

        [TestMethod]
        public async Task PendingItemsAreSentInTheOrderTheyWereBought()
        {
            await new Spec("Every pending item is sent, the oldest purchase first")
                .GivenAsync(_WasBought_MinutesAgo, Bread, 1)
                .AndAsync(_WasBought_MinutesAgo, Juice, 10)
                .WhenAsync(DeliveringThePendingItems)
                .Then(TheMailsCarry_, new[] { Juice, Bread })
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
                .Then(NoMailIsSent)
                .And(TheOtherCharactersItemIsStillPending)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemAlreadyDeliveredIsNotSentAgain()
        {
            await new Spec("An item delivered earlier is not sent a second time")
                .GivenAsync(AnItemWasAlreadyDelivered)
                .WhenAsync(DeliveringThePendingItems)
                .Then(NoMailIsSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMailThatFailsLeavesTheItemPending()
        {
            await new Spec("When the mail cannot be sent the item stays pending and no thanks are given")
                .GivenAsync(_WasBought_MinutesAgo, Juice, 1)
                .And(TheMailServiceAccepts_, false)
                .WhenAsync(DeliveringThePendingItems)
                .Then(TheItemIsStillPending)
                .And(NoThanksAreSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedItemIsSentOnTheNextSync()
        {
            await new Spec("An item whose mail failed is sent on the next sync")
                .GivenAsync(_WasBought_MinutesAgo, Juice, 1)
                .And(TheMailServiceAccepts_, false)
                .AndAsync(DeliveringThePendingItems)
                .And(TheMailServiceAccepts_, true)
                .WhenAsync(DeliveringThePendingItems)
                .Then(EveryDeliveryIsMarkedDelivered)
                .And(ThanksAreSentFor_, new[] { Juice })
                .ExecuteAsync();
        }

        private void TheMailServiceAccepts_(bool accepted)
        {
            _mails.Clear();
            MailHub.Setup(h => h.SendMailAsync(It.IsAny<MailRequest>()))
                .Callback<MailRequest>(_mails.Add)
                .ReturnsAsync(accepted);
        }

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
            World.Create<MallDeliveryService>().DeliverPendingAsync(Session.Character);

        private void TheMailsCarry_(short[] vnums) =>
            CollectionAssert.AreEqual(vnums, _mails.Select(m => m.VNum ?? 0).ToArray());

        private void NoMailIsSent() => Assert.AreEqual(0, _mails.Count);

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
