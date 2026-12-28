//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao;
using NosCore.Core;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;
using NosCore.GameObject.Services.MailService;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Shared.I18N;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.MailService
{
    [TestClass]
    public class ParcelPostServiceTests
    {
        private static readonly (byte Level, byte Type, int Value)[] ShellOptions = [(1, 3, 40), (2, 7, 12)];

        private TestWorld World;
        private Mock<IMailHub> _mail;
        private readonly List<long> _shown = [];
        private IItemInstance _parcel;
        private ClientSession _session;
        private ParcelPostService _service;
        private bool _storageFails;
        private bool _optionsFail;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _mail = World.Freeze<Mock<IMailHub>>();
            _mail.Setup(m => m.ShowStoredMailAsync(It.IsAny<long>()))
                .Callback<long>(_shown.Add).ReturnsAsync(true);
            _session = await World.CreateSessionAsync();
            var items = DaoMock.Create<IItemInstanceDto?, Guid>();
            items.Setup(d => d.TryInsertOrUpdateAsync(It.IsAny<IItemInstanceDto?>()))
                .Returns((IItemInstanceDto? i) => _storageFails ? Task.FromResult<IItemInstanceDto?>(null) : World.ItemInstanceDao.TryInsertOrUpdateAsync(i));
            World.Inject(items.Object);
            var options = DaoMock.Create<EquipmentOptionDto, Guid>();
            options.Setup(d => d.Where(It.IsAny<Expression<Func<EquipmentOptionDto, bool>>>()))
                .Returns((Expression<Func<EquipmentOptionDto, bool>> p) => _optionsFail ? throw new TimeoutException() : World.EquipmentOptionDao.Where(p));
            options.Setup(d => d.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<EquipmentOptionDto>>()))
                .Returns((IEnumerable<EquipmentOptionDto> o) => World.EquipmentOptionDao.TryInsertOrUpdateAsync(o));
            World.Inject(options.Object);
            _service = World.Create<ParcelPostService>();
        }

        [TestMethod]
        [DataRow(false, false)]
        [DataRow(true, false)]
        [DataRow(true, true)]
        public async Task AMapPrizeDuringAnotherWriteSurvivesAnUnconfirmedDeparture(bool storageFails, bool stopping)
        {
            _session.Character.IsDisconnecting = true;
            var saves = Mock.Get(World.Create<ISaveService>());
            var map = World.GetBaseMap(1);
            saves.Setup(s => s.SaveAsync(_session, It.IsAny<Func<Task<bool>>>()))
                .Returns(async (ClientSession _, Func<Task<bool>> store) =>
                {
                    _storageFails = storageFails;
                    await map.Executor.RunAsync(() => _service.SendAsync(_session.Character, World.GenerateItemProvider().Create(1012, 5), 5));
                    _storageFails = false;
                    return await store();
                });

            await _service.SendAsync(_session.Character, World.GenerateItemProvider().Create(1012, 1), 1);
            if (!storageFails)
            {
                Assert.AreEqual(2, (await World.MailDao.LoadAllAsync()).Count());
                Assert.IsNotNull(_service.Held.Single().StoredMailId);
                ItIsMailedOnce();
            }

            World.SessionRegistry.Unregister(_session.ConnectedChannel.Id);
            await _service.RetryAsync(storageOnly: stopping);
            Assert.AreEqual(2, (await World.MailDao.LoadAllAsync()).Count());
            await _service.RetryAsync();
            Assert.AreEqual(2, (await World.MailDao.LoadAllAsync()).Count());
            Assert.AreEqual(stopping ? 1 : 2, _shown.Distinct().Count());
            NothingIsHeld();
        }

        [TestMethod]
        public async Task ADeferredWeaponRefundIsLoggedWithItsOptionsOnlyIfTheWriteFails()
        {
            _session.Account.PlaySessionId = Guid.NewGuid();
            var logger = World.Freeze<Mock<ILogger<ParcelPostService>>>();
            var messages = new Mock<ILogLanguageLocalizer<LogLanguageKey>>();
            messages.Setup(l => l[LogLanguageKey.PARCEL_NOT_STORED]).Returns(
                new LocalizedString(nameof(LogLanguageKey.PARCEL_NOT_STORED), "PARCEL_NOT_STORED {VNum} {Amount} {Player} {Item} {Options}"));
            World.Inject(messages.Object);
            var saves = Mock.Get(World.Create<ISaveService>());
            _service = World.Create<ParcelPostService>();
            var weapon = (WearableInstance)World.GenerateItemProvider().Create(1, 1);
            weapon.Rare = 5;
            weapon.EquipmentOptions =
                [new EquipmentOptionDto { Id = Guid.NewGuid(), WearableInstanceId = weapon.Id, Level = 1, Type = 3, Value = 40 }];
            var map = World.GetBaseMap(1);
            saves.Setup(s => s.SaveAsync(_session, It.IsAny<Func<Task<bool>>>()))
                .Returns(async (ClientSession _, Func<Task<bool>> store) =>
                {
                    await map.Executor.RunAsync(() => _service.RefundAsync(_session.Character, weapon, 1));
                    return await store();
                });

            await _service.SendAsync(_session.Character, World.GenerateItemProvider().Create(1012, 1), 1);
            Assert.AreEqual(1, _service.Held.Count);
            logger.Verify(l => l.Log(LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Never);
            saves.Setup(s => s.SaveAsync(_session)).ReturnsAsync(true);
            await World.Create<SaveDisconnectHandler>().HandleDisconnectAsync(_session);
            World.SessionRegistry.Unregister(_session.ConnectedChannel.Id);
            _storageFails = true;
            await _service.RetryAsync(storageOnly: true);

            logger.Verify(l => l.Log(LogLevel.Error, It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((state, _) => $"{state}".Contains("PARCEL_NOT_STORED")
                    && $"{state}".Contains("\"Rare\":5") && $"{state}".Contains("\"Value\":40")),
                It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
            Assert.AreEqual(1, _service.Held.Count);

            _storageFails = false;
            await _service.RetryAsync();
            NothingIsHeld();
            Assert.AreEqual(2, (await World.MailDao.LoadAllAsync()).Count());
        }

        [TestMethod]
        public async Task AParcelAfterHandOverIsStoredWithoutSavingTheOldCharacter()
        {
            World.Inject(new Channel { ClientName = "world", Host = "127.0.0.1", Port = 1337 });
            World.Freeze<Mock<IAuthHub>>().Setup(h => h.ReserveChannelChangeAsync(_session.Account.Name, It.IsAny<List<long>>(),
                _session.SessionId, It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<Guid>())).ReturnsAsync(2);
            var saves = Mock.Get(World.Create<ISaveService>());
            saves.Setup(s => s.SaveAsync(_session)).ReturnsAsync(true);
            var channels = World.Create<GameObject.Services.ChannelService.ChannelService>();
            Assert.IsTrue(await channels.MoveToMapAsync(_session, new ChannelInfo { Id = 2, Host = "127.0.0.1", Port = 1338 },
                ItModeType.ShipToAct4, 1, 2, 2));
            saves.Setup(s => s.SaveAsync(_session, It.IsAny<Func<Task<bool>>>())).ReturnsAsync(false);
            var item = World.GenerateItemProvider().Create(1012, 5);

            await _service.SendAsync(_session.Character, item, item.Amount);

            NothingIsHeld();
            ItIsMailedOnce();
            Assert.AreEqual(_session.Character.CharacterId, (await World.MailDao.LoadAllAsync()).Single().ReceiverId);
            saves.Verify(s => s.SaveAsync(_session, It.IsAny<Func<Task<bool>>>()), Times.Never);
        }

        [TestMethod]
        public async Task ASlowNotificationLeavesBothRewardsStoredAndTheShutdownRetryFreeToRun()
        {
            _storageFails = true;
            var reward = World.GenerateItemProvider().Create(1012, 1);
            await _service.SendAsync(_session.Character, reward, 1);
            await _service.SendAsync(_session.Character, reward, 1);
            Assert.AreEqual(2, _service.Held.Count);
            _storageFails = false;
            var showing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var reply = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _mail.Setup(m => m.ShowStoredMailAsync(It.IsAny<long>()))
                .Callback(() => showing.TrySetResult()).Returns(reply.Task);

            var retry = _service.RetryAsync();
            try
            {
                await showing.Task.WaitAsync(TimeSpan.FromSeconds(5));
                Assert.AreEqual(2, (await World.MailDao.LoadAllAsync()).Count());
                await _service.RetryAsync(storageOnly: true).WaitAsync(TimeSpan.FromSeconds(5));
            }
            finally
            {
                reply.SetResult(true);
                await retry;
            }

            NothingIsHeld();
        }

        [TestMethod]
        public async Task AHeldParcelIsStoredAndMailedOnceStorageWorks()
        {
            await new Spec("A held parcel is stored and mailed on the next retry")
                .GivenAsync(AParcelIsHeldAsync)
                .WhenAsync(RetryingAsync)
                .ThenAsync(TheParcelIsStoredAsync)
                .And(ItIsMailedOnce)
                .And(NothingIsHeld)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AParcelThatStillCannotBeStoredStaysHeld()
        {
            await new Spec("A parcel that still cannot be stored stays held and is not mailed")
                .GivenAsync(AParcelIsHeldAsync)
                .And(StorageFails)
                .WhenAsync(RetryingAsync)
                .Then(ItIsNotMailed)
                .And(TheParcelIsStillHeld)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHeldWeaponWhoseOptionsWereNotReadGetsThemOnRetry()
        {
            await new Spec("A held weapon whose options could not be read is stored with them on retry")
                .GivenAsync(AWeaponWithShellOptionsIsHeldWithoutThemAsync)
                .WhenAsync(RetryingAsync)
                .ThenAsync(TheParcelIsStoredAsync)
                .AndAsync(TheParcelHasTheShellOptionsAsync)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AParcelTheMasterDidNotAnswerForIsShownOnRetryWithoutASecondCopy()
        {
            await new Spec("A stored parcel the master did not answer for is shown on the next retry, and stored once")
                .Given(TheMasterDoesNotAnswer)
                .WhenAsync(SendingAParcelAsync)
                .And(TheMasterAnswersAgain)
                .AndAsync(RetryingAsync)
                .Then(ItIsMailedOnce)
                .AndAsync(OneMailIsStoredAsync)
                .And(NothingIsHeld)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARefusedMailLeavesTheParcelStoredAndNoLongerHeld()
        {
            await new Spec("A held parcel whose mail is refused is kept stored rather than retried")
                .GivenAsync(AParcelIsHeldAsync)
                .And(MailIsRefused)
                .WhenAsync(RetryingAsync)
                .ThenAsync(TheParcelIsStoredAsync)
                .And(NothingIsHeld)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AParcelTheGameSendsHasNoPlayerAsItsSender()
        {
            await new Spec("A reward that did not fit in the bag comes from the game, not from the player who gets it")
                .GivenAsync(AParcelIsHeldAsync)
                .WhenAsync(RetryingAsync)
                .ThenAsync(ItComesFromTheGameAsync)
                .ExecuteAsync();
        }

        private void StorageFails() => _storageFails = true;

        private void MailIsRefused() => _mail.Setup(m => m.ShowStoredMailAsync(It.IsAny<long>())).ReturnsAsync(false);

        private void TheMasterDoesNotAnswer() =>
            _mail.Setup(m => m.ShowStoredMailAsync(It.IsAny<long>())).ThrowsAsync(new TimeoutException());

        private void TheMasterAnswersAgain() =>
            _mail.Setup(m => m.ShowStoredMailAsync(It.IsAny<long>())).Callback<long>(_shown.Add).ReturnsAsync(true);

        private Task SendingAParcelAsync() => SendAsync(World.GenerateItemProvider().Create(1012, 5));

        private Task AParcelIsHeldAsync() => HoldAsync(World.GenerateItemProvider().Create(1012, 5));

        private async Task AWeaponWithShellOptionsIsHeldWithoutThemAsync()
        {
            var weapon = World.GenerateItemProvider().Create(1, 1);
            await World.EquipmentOptionDao.TryInsertOrUpdateAsync(ShellOptions.Select(o => new EquipmentOptionDto
            {
                Id = Guid.NewGuid(), WearableInstanceId = weapon.Id, Level = o.Level, Type = o.Type, Value = o.Value
            }).ToList()).OrThrowAsync();
            ((WearableInstance)weapon).EquipmentOptions = null;
            _optionsFail = true;
            await HoldAsync(weapon);
            _optionsFail = false;
        }

        private async Task HoldAsync(IItemInstance item)
        {
            _storageFails = true;
            await SendAsync(item);
            _storageFails = false;
            Assert.AreEqual(1, _service.Held.Count);
        }

        private async Task SendAsync(IItemInstance item)
        {
            await _service.SendAsync(_session.Character, item, item.Amount);
            _parcel = _service.Held.Single().Parcel;
        }

        private Task RetryingAsync() => _service.RetryAsync();

        private async Task TheParcelIsStoredAsync() =>
            Assert.AreEqual(1, ((await World.ItemInstanceDao.Where(i => i.Id == _parcel.Id).ToListAsync())).Count());

        private async Task TheParcelHasTheShellOptionsAsync() =>
            CollectionAssert.AreEqual(ShellOptions,
                ((await World.EquipmentOptionDao.Where(o => o.WearableInstanceId == _parcel.Id).ToListAsync()))
                .OrderBy(o => o.Level).Select(o => (o.Level, o.Type, o.Value)).ToArray());

        private void ItIsMailedOnce() => Assert.AreEqual(1, _shown.Count);

        private async Task OneMailIsStoredAsync()
        {
            var mail = (await World.MailDao.LoadAllAsync()).Single();
            Assert.AreEqual(_parcel.Id, mail.ItemInstanceId);
            Assert.AreEqual(mail.MailId, _shown.Single());
        }

        private async Task ItComesFromTheGameAsync()
        {
            var mail = (await World.MailDao.LoadAllAsync()).Single();
            Assert.AreEqual(_session.Character.CharacterId, mail.ReceiverId);
            Assert.IsNull(mail.SenderId);
            Assert.AreEqual(MailSenders.Game, mail.Title);
        }

        private void ItIsNotMailed() => Assert.AreEqual(0, _shown.Count);

        private void NothingIsHeld() => Assert.AreEqual(0, _service.Held.Count);

        private void TheParcelIsStillHeld() => Assert.AreEqual(_parcel.Id, _service.Held.Single().Parcel.Id);
    }
}
