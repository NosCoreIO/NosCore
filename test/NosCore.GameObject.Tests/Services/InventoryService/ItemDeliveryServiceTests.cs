//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ItemGenerationService.Item;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Packets.Interfaces;
using NosCore.Data.Enumerations;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MailService;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.InventoryService
{
    [TestClass]
    public class ItemDeliveryServiceTests
    {
        private TestWorld World;
        private ClientSession _session;
        private Mock<IMailHub> _mail;
        private Mock<ILogger<ParcelPostService>> _logger;
        private IParcelPostService _post;
        private ItemDeliveryService _delivery;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _mail = World.Freeze<Mock<IMailHub>>();
            _mail.Setup(m => m.ShowStoredMailAsync(It.IsAny<long>())).ReturnsAsync(true);
            _logger = World.Freeze<Mock<ILogger<ParcelPostService>>>();
            _delivery = Delivery();
        }

        private ItemDeliveryService Delivery()
        {
            _post = World.Create<ParcelPostService>();
            World.Inject(_post);
            return World.Create<ItemDeliveryService>();
        }

        [TestMethod]
        public async Task AnItemReturnedWhileItsSlotIsTakenIsShownInBothSlots()
        {
            var source = Holds(1012, 1);
            Assert.IsTrue(_session.Character.Inventory.TryConsume(source, 1));
            var taker = Holds(1013, 1);
            _session.LastPackets.Clear();

            await _delivery.ReturnConsumedAsync(_session.Character, source, 1);

            var refreshed = _session.LastPackets.OfType<IvnPacket>().SelectMany(p => p.IvnSubPackets ?? []).ToList();
            Assert.AreEqual(taker.Slot, refreshed[0].Slot);
            Assert.AreEqual((short)1013, refreshed[0].VNum);
            Assert.AreEqual(source.Slot, refreshed[1].Slot);
            Assert.AreEqual((short)1012, refreshed[1].VNum);
            Assert.AreNotEqual(taker.Slot, source.Slot);
        }

        [TestMethod]
        public async Task AStoredPaymentIsRefundedWhenThePurchaseAndNextSaveFail()
        {
            World.Inject<IItemDeliveryService>(_delivery);
            var saves = Mock.Get(World.Create<ISaveService>());
            saves.SetupSequence(s => s.SaveAsync(_session)).ReturnsAsync(true).ReturnsAsync(false);
            saves.Setup(s => s.SaveAsync(_session, It.IsAny<Func<Task<bool>>>())).ReturnsAsync(false);
            var item = Holds(1012, 1);
            var bag = World.Create<BagTransferService>();
            Assert.IsFalse(await bag.PayThenAsync(_session, new Payment(Item: item), () =>
            {
                FillMain();
                return Task.FromResult(false);
            }));

            Assert.AreEqual(1, _post.Held.Count);
            World.SessionRegistry.Unregister(_session.ConnectedChannel.Id);
            await _post.RetryAsync();
            await _post.RetryAsync();

            Assert.AreEqual((short)1012, (await ParcelAsync()).ItemVNum);
            Assert.IsEmpty(_post.Held);
        }

        [TestMethod]
        public async Task AnItemReturnedToAFullInventoryIsSentToTheParcelBox()
        {
            var source = ConsumedFromAFullBag(1012, 1);

            await _delivery.ReturnConsumedAsync(_session.Character, source, 1);

            var parcel = await ParcelAsync();
            Assert.AreEqual((short)1012, parcel.ItemVNum);
            Assert.AreEqual((short)1, parcel.Amount);
        }

        [TestMethod]
        public async Task WhatALeavingPlayerIsGivenIsSentToTheParcelBox()
        {
            _session.Character.IsDisconnecting = true;

            await _delivery.GiveAsync(_session.Character, World.GenerateItemProvider().Create(1012, 5));

            Assert.AreEqual(0, _session.Character.Inventory.CountItem(1012));
            var parcel = await ParcelAsync();
            Assert.AreEqual(((short)1012, (short)5), (parcel.ItemVNum, parcel.Amount));
            Assert.AreEqual(_session.Character.CharacterId, (await World.MailDao.LoadAllAsync()).Single().ReceiverId);
        }

        [TestMethod]
        public async Task WhatAPlayerIsGivenWhileChangingChannelIsSentToTheParcelBox()
        {
            _session.Character.Sender = _session;
            Assert.IsTrue(await _session.Departure.StartAsync(TimeSpan.FromSeconds(1)));

            await _delivery.GiveAsync(_session.Character, World.GenerateItemProvider().Create(1012, 5));

            Assert.AreEqual(0, _session.Character.Inventory.CountItem(1012));
            Assert.AreEqual((short)5, (await ParcelAsync()).Amount);
        }

        [TestMethod]
        public async Task ALeavingPlayerIsOfferedNothing()
        {
            _session.Character.IsDisconnecting = true;

            Assert.IsFalse(await _delivery.OfferAsync(_session.Character, World.GenerateItemProvider().Create(1012, 5)));

            Assert.AreEqual(0, _session.Character.Inventory.CountItem(1012));
            Assert.AreEqual(0, await KeptAsync(1012));
        }

        [TestMethod]
        public async Task ALeavingPlayerAlwaysHasRoom()
        {
            await ParcelBoxHoldsAsync(World.WorldConfiguration.Value.ParcelBoxSize);
            _session.Character.IsDisconnecting = true;

            Assert.IsTrue(await _delivery.HasRoomForAsync(_session.Character, [World.GenerateItemProvider().Create(1012, 5)]));
        }

        [TestMethod]
        public async Task AGivenItemIsPostedToAFullParcelBox()
        {
            await ParcelBoxHoldsAsync(World.WorldConfiguration.Value.ParcelBoxSize);
            FillMain();

            await _delivery.GiveAsync(_session.Character, World.GenerateItemProvider().Create(1012, 5));

            Assert.AreEqual((short)1012, (await ParcelAsync()).ItemVNum);
        }

        [TestMethod]
        public async Task AGivenItemWhoseLineCannotBeSentIsPostedAllTheSame()
        {
            FillMain();
            var sender = new Mock<IPacketSender>();
            sender.Setup(s => s.SendPacketAsync(It.IsAny<IPacket?>())).ThrowsAsync(new TimeoutException());
            _session.Character.Sender = sender.Object;

            await Assert.ThrowsExactlyAsync<TimeoutException>(() =>
                _delivery.GiveAsync(_session.Character, World.GenerateItemProvider().Create(1012, 5)));

            Assert.AreEqual((short)1012, (await ParcelAsync()).ItemVNum);
        }

        [TestMethod]
        public async Task AFailedParcelSendKeepsTheItemAndLogsIt()
        {
            _mail.Setup(m => m.ShowStoredMailAsync(It.IsAny<long>())).ReturnsAsync(false);
            var source = ConsumedFromAFullBag(1012, 1);

            await _delivery.ReturnConsumedAsync(_session.Character, source, 1);

            Assert.AreEqual(1, await KeptAsync(1012));
            ErrorWasLogged();
        }

        [TestMethod]
        public async Task AParcelSendThatThrowsKeepsTheItemAndLogsIt()
        {
            _mail.Setup(m => m.ShowStoredMailAsync(It.IsAny<long>())).ThrowsAsync(new TimeoutException());
            var source = ConsumedFromAFullBag(1012, 1);

            await _delivery.ReturnConsumedAsync(_session.Character, source, 1);

            Assert.AreEqual(1, await KeptAsync(1012));
            ErrorWasLogged();
        }

        [TestMethod]
        public async Task AnAmountReturnedToAFullStackNeverGoesAboveTheStackLimit()
        {
            var source = Holds(1012, 999);
            Assert.IsTrue(_session.Character.Inventory.TryConsume(source, 100));
            Holds(1012, 100);

            await _delivery.ReturnConsumedAsync(_session.Character, source, 100);

            Assert.IsTrue(_session.Character.Inventory.Values.All(i => i.ItemInstance.Amount <= 999));
            Assert.AreEqual(1099, _session.Character.Inventory.CountItem(1012));
        }

        [TestMethod]
        public async Task WhatAFullStackCannotTakeBackGoesToTheParcelBox()
        {
            var source = Holds(1012, 999);
            Assert.IsTrue(_session.Character.Inventory.TryConsume(source, 100));
            Holds(1012, 100);
            FillMain();

            await _delivery.ReturnConsumedAsync(_session.Character, source, 100);

            Assert.AreEqual(999, source.ItemInstance.Amount);
            Assert.AreEqual((short)100, (await ParcelAsync()).Amount);
        }

        [TestMethod]
        public async Task AReturnWhoseRefreshFailsStillReachesTheParcelBox()
        {
            var source = ConsumedFromAFullBag(1012, 1);
            var sender = new Mock<IPacketSender>();
            sender.Setup(s => s.SendPacketAsync(It.IsAny<IPacket?>())).ThrowsAsync(new TimeoutException());
            sender.Setup(s => s.SendPacketsAsync(It.IsAny<IEnumerable<IPacket?>>())).ThrowsAsync(new TimeoutException());
            _session.Character.Sender = sender.Object;

            await Assert.ThrowsExactlyAsync<TimeoutException>(() => _delivery.ReturnConsumedAsync(_session.Character, source, 1));

            Assert.AreEqual((short)1012, (await ParcelAsync()).ItemVNum);
        }

        [TestMethod]
        public async Task AParcelThatCannotBeStoredIsLoggedAsLost()
        {
            var items = World.Freeze<Mock<IDao<IItemInstanceDto?, Guid>>>();
            items.Setup(d => d.TryInsertOrUpdateAsync(It.IsAny<IItemInstanceDto?>())).ReturnsAsync((IItemInstanceDto?)null);
            var delivery = Delivery();
            var source = ConsumedFromAFullBag(1012, 1);

            await delivery.ReturnConsumedAsync(_session.Character, source, 1);

            _mail.Verify(m => m.ShowStoredMailAsync(It.IsAny<long>()), Times.Never);
            _logger.Verify(l => l.Log(LogLevel.Error, It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((state, _) => $"{state}".Contains("PARCEL_NOT_STORED")),
                It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
        }

        [TestMethod]
        public async Task AParcelThatCannotBeStoredIsHeldForARetryWithItsMail()
        {
            var items = World.Freeze<Mock<IDao<IItemInstanceDto?, Guid>>>();
            items.Setup(d => d.TryInsertOrUpdateAsync(It.IsAny<IItemInstanceDto?>())).ReturnsAsync((IItemInstanceDto?)null);
            var delivery = Delivery();
            var source = ConsumedFromAFullBag(1012, 1);

            await delivery.ReturnConsumedAsync(_session.Character, source, 1);

            var parcel = _post.Held.Single();
            Assert.AreEqual((short)1012, parcel.Parcel.ItemVNum);
            Assert.AreEqual((short)1, parcel.Parcel.Amount);
            Assert.AreEqual(_session.Character.CharacterId, parcel.CharacterId);
            Assert.AreEqual(parcel.Parcel.Id, parcel.Mail.ItemInstanceId);
        }

        [TestMethod]
        public async Task AStoredParcelTheMasterDidNotAnswerForIsHeldToBeShown()
        {
            _mail.Setup(m => m.ShowStoredMailAsync(It.IsAny<long>())).ThrowsAsync(new TimeoutException());
            var source = ConsumedFromAFullBag(1012, 1);

            await _delivery.ReturnConsumedAsync(_session.Character, source, 1);

            Assert.AreEqual((await World.MailDao.LoadAllAsync()).Single().MailId, _post.Held.Single().StoredMailId);
        }

        [TestMethod]
        public async Task AWeaponWhoseOptionsCannotBeReadIsHeldForARetry()
        {
            var options = World.Freeze<Mock<IDao<EquipmentOptionDto, Guid>>>();
            options.Setup(d => d.Where(It.IsAny<System.Linq.Expressions.Expression<Func<EquipmentOptionDto, bool>>>()))
                .Throws(new TimeoutException());
            var delivery = Delivery();
            var inventory = _session.Character.Inventory;
            while (inventory.CountItemInAnPocket(NoscorePocketType.Equipment) < World.InventoryService.GetMaxSlots(_session.Character, NoscorePocketType.Equipment))
            {
                Holds(1, 1);
            }

            await delivery.GiveAsync(_session.Character, World.GenerateItemProvider().Create(1, 1));

            _mail.Verify(m => m.ShowStoredMailAsync(It.IsAny<long>()), Times.Never);
            var parcel = _post.Held.Single();
            Assert.AreEqual((short)1, parcel.Parcel.ItemVNum);
            Assert.IsNull(((WearableInstance)parcel.Parcel).EquipmentOptions);
        }

        [TestMethod]
        public async Task ARewardThatDoesNotFitReachesTheParcelBoxAsTheItemGenerated()
        {
            var inventory = _session.Character.Inventory;
            while (inventory.CountItemInAnPocket(NoscorePocketType.Equipment) < World.InventoryService.GetMaxSlots(_session.Character, NoscorePocketType.Equipment))
            {
                Holds(1, 1);
            }

            await _delivery.GiveAsync(_session.Character, World.GenerateItemProvider().Create(1, 1, 0, 0, 3));

            var parcel = await ParcelAsync();
            Assert.AreEqual((short)1, parcel.ItemVNum);
            Assert.AreEqual((short)3, parcel.Design);
        }

        [TestMethod]
        public async Task ARewardWhoseParcelIsRefusedIsKeptAndLogged()
        {
            _mail.Setup(m => m.ShowStoredMailAsync(It.IsAny<long>())).ReturnsAsync(false);
            FillMain();

            await _delivery.GiveAsync(_session.Character, World.GenerateItemProvider().Create(1012, 5));

            Assert.AreEqual(1, await KeptAsync(1012));
            ErrorWasLogged();
        }

        [TestMethod]
        public async Task AnOfferedItemThatDoesNotFitStaysOutOfTheBagAndTheParcelBox()
        {
            FillMain();
            _session.LastPackets.Clear();

            var landed = await _delivery.OfferAsync(_session.Character, World.GenerateItemProvider().Create(1012, 5));

            Assert.IsFalse(landed);
            Assert.AreEqual(0, _session.Character.Inventory.CountItem(1012));
            _mail.Verify(m => m.ShowStoredMailAsync(It.IsAny<long>()), Times.Never);
            Assert.IsFalse(_session.LastPackets.OfType<IvnPacket>().Any());
            PacketAssert.AreEqual(_session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotEnoughSpace),
                _session.LastPackets.OfType<SayiPacket>().Single());
        }

        [TestMethod]
        public async Task AnOfferedItemThatFitsLandsWithItsLine()
        {
            var landed = await _delivery.OfferAsync(_session.Character, World.GenerateItemProvider().Create(1012, 5));

            Assert.IsTrue(landed);
            Assert.AreEqual(5, _session.Character.Inventory.CountItem(1012));
            Assert.AreEqual((short)1012, _session.LastPackets.OfType<IvnPacket>().Single().IvnSubPackets.NotNull().Single().VNum);
            PacketAssert.AreEqual(_session.Character.GenerateSayi(SayColorType.Green, Game18NConstString.ReceivedThisItem,
                2, "1012", (short)5), _session.LastPackets.OfType<SayiPacket>().Single());
        }

        [TestMethod]
        public async Task AGivenLineReplacesTheOneNamingTheItem()
        {
            var line = _session.Character.GenerateSayi(SayColorType.Red, Game18NConstString.RaidBoxReceived);

            await _delivery.GiveAsync(_session.Character, World.GenerateItemProvider().Create(1012, 5), line);

            Assert.AreSame(line, _session.LastPackets.OfType<SayiPacket>().Single());
        }

        [TestMethod]
        public async Task AGivenItemThatDoesNotFitSaysItsLineAndArrivesAsAParcel()
        {
            FillMain();
            _session.LastPackets.Clear();
            var line = _session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.ReceivedThisItem);

            await _delivery.GiveAsync(_session.Character, World.GenerateItemProvider().Create(1012, 5), line);

            Assert.AreEqual((short)5, (await ParcelAsync()).Amount);
            Assert.AreSame(line, _session.LastPackets.OfType<SayiPacket>().Single());
        }

        [TestMethod]
        [DataRow(1, true)]
        [DataRow(2, false)]
        public async Task ItemsTheBagCannotTakeNeedAParcelPlaceEach(int items, bool expected)
        {
            FillMain();
            await ParcelBoxHoldsAsync(World.WorldConfiguration.Value.ParcelBoxSize - 1);
            _session.LastPackets.Clear();

            var room = await _delivery.HasRoomForAsync(_session.Character,
                Enumerable.Range(0, items).Select(_ => World.GenerateItemProvider().Create(1012, 5)).ToList());

            Assert.AreEqual(expected, room);
            Assert.AreEqual(expected ? 0 : 1, _session.LastPackets.OfType<InfoiPacket>().Count());
        }

        [TestMethod]
        public async Task ItemsThatFitTheBagNeedNoParcelPlace()
        {
            await ParcelBoxHoldsAsync(World.WorldConfiguration.Value.ParcelBoxSize);

            Assert.IsTrue(await _delivery.HasRoomForAsync(_session.Character, [World.GenerateItemProvider().Create(1012, 5)]));
        }

        [TestMethod]
        public async Task ARewardReachesTheParcelBoxWhileTheMasterDoesNotAnswer()
        {
            _mail.Setup(m => m.GetMails(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<bool>())).ThrowsAsync(new TimeoutException());
            _mail.Setup(m => m.ShowStoredMailAsync(It.IsAny<long>())).ThrowsAsync(new TimeoutException());
            FillMain();

            await _delivery.GiveAsync(_session.Character, World.GenerateItemProvider().Create(1012, 5));

            Assert.AreEqual((short)5, (await ParcelAsync()).Amount);
        }

        [TestMethod]
        public async Task AHeldParcelTakesAPlaceInTheParcelBox()
        {
            var items = World.Freeze<Mock<IDao<IItemInstanceDto?, Guid>>>();
            items.Setup(d => d.TryInsertOrUpdateAsync(It.IsAny<IItemInstanceDto?>())).ReturnsAsync((IItemInstanceDto?)null);
            var delivery = Delivery();

            await delivery.ReturnConsumedAsync(_session.Character, ConsumedFromAFullBag(1012, 1), 1);

            Assert.AreEqual(1, await _post.CountAsync(_session.Character.CharacterId));
        }

        [TestMethod]
        public async Task AFixedPrizeKeepsItsParcelWhenThePlayerLeavesDuringTheCount()
        {
            FillMain();
            var player = _session.Character;
            var count = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            var post = new Mock<IParcelPostService>();
            post.Setup(p => p.CountAsync(player.CharacterId)).Returns(count.Task);
            World.Inject(post.Object);
            var delivery = World.Create<ItemDeliveryService>();

            var check = delivery.HasRoomForAsync(player, [World.GenerateItemProvider().Create(1012, 5)]);
            Assert.IsFalse(check.IsCompleted);
            await World.LogBackInAsync(_session);
            count.SetResult(World.WorldConfiguration.Value.ParcelBoxSize - 1);

            Assert.IsTrue(player.HasLeft);
            Assert.IsTrue(await check);
        }

        [TestMethod]
        public async Task NotesDoNotTakeAPlaceInTheParcelBox()
        {
            FillMain();
            await StoreMailsAsync(World.WorldConfiguration.Value.ParcelBoxSize, withItem: false);

            Assert.IsTrue(await _delivery.HasRoomForAsync(_session.Character, [World.GenerateItemProvider().Create(1012, 5)]));
        }

        [TestMethod]
        public async Task SentParcelsDoNotTakeAPlaceInTheParcelBox()
        {
            FillMain();
            await StoreMailsAsync(World.WorldConfiguration.Value.ParcelBoxSize, isSenderCopy: true);

            Assert.IsTrue(await _delivery.HasRoomForAsync(_session.Character, [World.GenerateItemProvider().Create(1012, 5)]));
        }

        [TestMethod]
        public async Task AReturnedItemIsNeverRefusedByAFullParcelBox()
        {
            var source = ConsumedFromAFullBag(1012, 1);
            await ParcelBoxHoldsAsync(World.WorldConfiguration.Value.ParcelBoxSize);

            await _delivery.ReturnConsumedAsync(_session.Character, source, 1);

            Assert.AreEqual((short)1012, (await ParcelAsync()).ItemVNum);
        }

        private Task ParcelBoxHoldsAsync(int parcels) => StoreMailsAsync(parcels);

        private async Task StoreMailsAsync(int count, bool withItem = true, bool isSenderCopy = false)
        {
            for (var i = 0; i < count; i++)
            {
                var item = World.GenerateItemProvider().Create(1013, 1);
                if (withItem)
                {
                    Assert.IsNotNull(await World.ItemInstanceDao.TryInsertOrUpdateAsync(item));
                }

                Assert.IsNotNull(await World.MailDao.TryInsertOrUpdateAsync(new MailDto
                {
                    ReceiverId = _session.Character.CharacterId, SenderId = _session.Character.CharacterId, IsSenderCopy = isSenderCopy,
                    ItemInstanceId = withItem ? item.Id : null, Title = "Parcel", Message = string.Empty
                }));
            }
        }

        private InventoryItemInstance ConsumedFromAFullBag(short vnum, short amount)
        {
            var source = Holds(vnum, amount);
            Assert.IsTrue(_session.Character.Inventory.TryConsume(source, amount));
            FillMain();
            return source;
        }

        private void FillMain()
        {
            var inventory = _session.Character.Inventory;
            while (inventory.CountItemInAnPocket(NoscorePocketType.Main) < World.InventoryService.GetMaxSlots(_session.Character, NoscorePocketType.Main))
            {
                Holds(1013, 999);
            }
        }

        private async Task<IItemInstanceDto> ParcelAsync()
        {
            var id = (await World.MailDao.LoadAllAsync()).MaxBy(m => m.MailId).NotNull().ItemInstanceId;
            return (await World.ItemInstanceDao.FirstOrDefaultAsync(i => i.Id == id)).NotNull();
        }

        private async Task<int> KeptAsync(short vnum) =>
            ((await World.ItemInstanceDao.Where(i => i.ItemVNum == vnum).ToListAsync())).Count();

        private void ErrorWasLogged() =>
            _logger.Verify(l => l.Log(LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.AtLeastOnce);

        private InventoryItemInstance Holds(short vnum, short amount)
        {
            var entry = InventoryItemInstance.Create(World.GenerateItemProvider().Create(vnum, amount), _session.Character.CharacterId);
            World.InventoryService.AddItemToPocket(_session.Character, entry);
            return entry;
        }
    }
}
