//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.InventoryService
{
    [TestClass]
    public class ParcelRecoveryServiceTests
    {
        private const long CharacterId = 7;
        private static readonly (byte Level, byte Type, int Value)[] ShellOptions = [(1, 3, 40), (2, 7, 12)];

        private TestWorld World;
        private Mock<IMailHub> _mail;
        private List<MailRequest> _sent = [];
        private IItemInstance _parcel;
        private Guid _optionsOf;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _mail = World.Freeze<Mock<IMailHub>>();
            _mail.Setup(m => m.SendMailAsync(It.IsAny<MailRequest>()))
                .Callback<MailRequest>(r => _sent.Add(r)).ReturnsAsync(true);
        }

        [TestMethod]
        public async Task AHeldParcelIsStoredAndMailedOnceStorageWorks()
        {
            await new Spec("A held parcel is stored and mailed on the next retry")
                .Given(AParcelIsHeldWithItsMail)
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
                .Given(StorageFails)
                .And(AParcelIsHeldWithItsMail)
                .WhenAsync(RetryingAsync)
                .Then(ItIsNotMailed)
                .And(TheParcelIsStillHeld)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AParcelWhoseMailMayHaveGoneOutIsStoredWithoutAnotherMail()
        {
            await new Spec("A parcel whose mail may already have been sent is stored without a second mail")
                .Given(AParcelIsHeldWithoutItsMail)
                .WhenAsync(RetryingAsync)
                .ThenAsync(TheParcelIsStoredAsync)
                .And(ItIsNotMailed)
                .And(NothingIsHeld)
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
        public async Task ARefusedMailLeavesTheParcelStoredAndNoLongerHeld()
        {
            await new Spec("A held parcel whose mail is refused is kept stored rather than retried")
                .Given(MailIsRefused)
                .And(AParcelIsHeldWithItsMail)
                .WhenAsync(RetryingAsync)
                .ThenAsync(TheParcelIsStoredAsync)
                .And(NothingIsHeld)
                .ExecuteAsync();
        }

        private void StorageFails() =>
            World.Freeze<Mock<IDao<IItemInstanceDto?, Guid>>>()
                .Setup(d => d.TryInsertOrUpdateAsync(It.IsAny<IItemInstanceDto?>())).ReturnsAsync((IItemInstanceDto?)null);

        private void MailIsRefused() =>
            _mail.Setup(m => m.SendMailAsync(It.IsAny<MailRequest>())).ReturnsAsync(false);

        private void AParcelIsHeldWithItsMail() => Hold(World.GenerateItemProvider().Create(1012, 5), true, []);

        private void AParcelIsHeldWithoutItsMail() => Hold(World.GenerateItemProvider().Create(1012, 5), false, []);

        private async Task AWeaponWithShellOptionsIsHeldWithoutThemAsync()
        {
            var weapon = World.GenerateItemProvider().Create(1, 1);
            await World.EquipmentOptionDao.TryInsertOrUpdateAsync(ShellOptions.Select(o => new EquipmentOptionDto
            {
                Id = Guid.NewGuid(), WearableInstanceId = weapon.Id, Level = o.Level, Type = o.Type, Value = o.Value
            }).ToList()).OrThrowAsync();
            var parcel = (IItemInstance)weapon.Clone();
            parcel.Id = Guid.NewGuid();
            ((WearableInstance)parcel).EquipmentOptions = null;
            _optionsOf = weapon.Id;
            Hold(parcel, true, null);
        }

        private void Hold(IItemInstance parcel, bool withMail, List<EquipmentOptionDto>? options)
        {
            _parcel = parcel;
            Service().Hold(new HeldParcel(CharacterId, parcel, _optionsOf == Guid.Empty ? parcel.Id : _optionsOf, options,
                withMail ? new MailRequest { Mail = new MailDto { ReceiverId = CharacterId, ItemInstanceId = parcel.Id } } : null));
        }

        private IParcelRecoveryService? _service;

        private IParcelRecoveryService Service() => _service ??= World.Create<ParcelRecoveryService>();

        private Task RetryingAsync() => Service().RetryAsync();

        private async Task TheParcelIsStoredAsync() =>
            Assert.AreEqual(1, ((await World.ItemInstanceDao.Where(i => i.Id == _parcel.Id).ToListAsync())).Count());

        private async Task TheParcelHasTheShellOptionsAsync() =>
            CollectionAssert.AreEqual(ShellOptions,
                ((await World.EquipmentOptionDao.Where(o => o.WearableInstanceId == _parcel.Id).ToListAsync()))
                .OrderBy(o => o.Level).Select(o => (o.Level, o.Type, o.Value)).ToArray());

        private void ItIsMailedOnce() => Assert.AreEqual(_parcel.Id, _sent.Single().Mail.ItemInstanceId);

        private void ItIsNotMailed() => Assert.AreEqual(0, _sent.Count);

        private void NothingIsHeld() => Assert.AreEqual(0, Service().Held.Count);

        private void TheParcelIsStillHeld() => Assert.AreEqual(_parcel.Id, Service().Held.Single().Parcel.Id);
    }
}
