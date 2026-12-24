//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.Database.Mapping;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core.Configuration;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.GameObject.Services.TransferService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DbEquipmentOption = NosCore.Database.Entities.EquipmentOption;

namespace NosCore.GameObject.Tests.Services.TransferService
{
    [TestClass]
    public class TransferServiceTests
    {
        private TestWorld World;
        private static readonly Item Stackable = new() { Type = NoscorePocketType.Main, VNum = 1012, IsTradable = true };
        private static readonly Item Filler = new() { Type = NoscorePocketType.Main, VNum = 1013, IsTradable = true };
        private static readonly Item Other = new() { Type = NoscorePocketType.Main, VNum = 1014, IsTradable = true };
        private static readonly Item Armor = new()
        {
            Type = NoscorePocketType.Equipment, VNum = 1, IsTradable = true, ItemType = ItemType.Armor,
            EquipmentSlot = EquipmentType.Armor
        };

        private readonly IOptions<WorldConfiguration> _configuration = Options.Create(new WorldConfiguration
        {
            Database = new(),
            MasterCommunication = new(),
            BackpackSize = 2,
            MaxItemAmount = 999,
            MaxGoldAmount = 1_000_000_000,
            MaxBankGoldAmount = 100_000_000_000
        });

        private ClientSession _first;
        private ClientSession _second;
        private IDao<EquipmentOptionDto, Guid> _optionDao;
        private GameObject.Services.TransferService.TransferService _service;
        private TransferOffer _firstOffer = Nothing;
        private TransferOffer _secondOffer = Nothing;
        private List<KeyValuePair<long, IvnPacket>>? _result;
        private Mock<ISaveService> _saves;

        private InventoryItemInstance _firstStack;
        private InventoryItemInstance _secondStack;
        private InventoryItemInstance _secondOther;
        private WearableInstance _armor;
        private InventoryItemInstance _armorEntry;
        private Snapshot _before;
        private InvalidOperationException? _thrown;
        private InventoryItemInstance _picked;

        private static TransferOffer Nothing => new(0, 0, new Dictionary<InventoryItemInstance, short>());

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _first = await World.CreateSessionAsync();
            _second = await World.CreateSessionAsync();
            foreach (var session in new[] { _first, _second })
            {
                session.Character.Gold = 0;
                session.Character.BankGold = 0;
                session.Character.Inventory.Clear();
            }

            _optionDao = new Dao<DbEquipmentOption, EquipmentOptionDto, Guid>(
                NullLogger<Dao<DbEquipmentOption, EquipmentOptionDto, Guid>>.Instance, TestLocalizers.DaoLog, World.DbContextBuilder, EntityMapper.Instance);
            World.Inject(_optionDao);
            World.Inject<IShellOptionService>(World.Create<GameObject.Services.ShellOptionService.ShellOptionService>());
            World.Inject(_configuration);
            _saves = World.Freeze<Mock<ISaveService>>();
            WhenSaving().ReturnsAsync(true);
            _service = World.Create<GameObject.Services.TransferService.TransferService>();
        }

        [TestMethod]
        public async Task ATransferStoresBothCharactersTogether()
        {
            await new Spec("A transfer moves gold, bank gold and items, and stores both characters in one save")
                .GivenAsync(FirstOffersGoldAndPartOfAStack)
                .AndAsync(SecondOffersBankGoldAndAnArmorWithOptions)
                .WhenAsync(Transferring)
                .Then(TheTransferSucceeds)
                .And(BothCharactersHaveTheirNewBalances)
                .And(TheItemsAreWithTheirNewOwners)
                .And(BothAreStoredInOneSave)
                .ExecuteAsync();
        }

        [TestMethod]
        [Timeout(10_000)]
        public async Task TheMapGoesOnWhileATransferIsStored()
        {
            await new Spec("Others on the map are served while the two characters of a transfer are being stored")
                .GivenAsync(FirstOffersGoldAndPartOfAStack)
                .And(TheSaveEndsOnlyAfterOtherWorkOnTheMap)
                .WhenAsync(TransferringFromAPacket)
                .Then(TheTransferSucceeds)
                .ExecuteAsync();
        }

        private void TheSaveEndsOnlyAfterOtherWorkOnTheMap() => WhenSaving().Returns(async () =>
        {
            Task otherWork;
            using (ExecutionContext.SuppressFlow())
            {
                otherWork = Task.Run(() => _first.Character.MapInstance.Executor.RunAsync(() => Task.CompletedTask));
            }

            await otherWork;
            return true;
        });

        private Task TransferringFromAPacket() => _first.Character.MapInstance.Executor.RunHandlerAsync(Transferring);

        [TestMethod]
        public async Task AFailedWriteLeavesBothCharactersUnchanged()
        {
            await new Spec("A write that fails puts both characters back as they were")
                .GivenAsync(FirstOffersGoldAndPartOfAStack)
                .AndAsync(SecondOffersBankGoldAndAnArmorWithOptions)
                .And(TheSaveFails)
                .WhenAsync(Transferring)
                .Then(TheTransferFails)
                .And(BothCharactersAreAsBefore)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnexpectedErrorRestoresBothCharactersAndReachesTheCaller()
        {
            await new Spec("Any other error leaves both characters as they were and is not swallowed")
                .GivenAsync(FirstOffersGoldAndPartOfAStack)
                .AndAsync(SecondOffersBankGoldAndAnArmorWithOptions)
                .And(TheSaveHasABug)
                .WhenAsync(TransferringThrows)
                .Then(TheBugReachesTheCaller)
                .And(BothCharactersAreAsBefore)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WhatArrivesDuringAFailedWriteIsKept()
        {
            await new Spec("A failed write undoes only the exchange, so what a character got meanwhile stays")
                .GivenAsync(FirstOffersGoldAndPartOfAStack)
                .AndAsync(SecondOffersBankGoldAndAnArmorWithOptions)
                .And(FirstPicksSomethingUpWhileTheFailingWriteRuns)
                .WhenAsync(Transferring)
                .Then(TheTransferFails)
                .And(FirstHasItsOwnThingsAndWhatItPickedUp)
                .And(SecondIsAsBefore)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AReceivedStackUsedDuringAFailedWriteIsNotReturnedTwice()
        {
            await new Spec("A received stack used before the rollback stays with the receiver and is not paid back")
                .GivenAsync(FirstOffersGoldAndPartOfAStack)
                .And(SecondUsesPartOfTheReceivedStackWhileTheFailingWriteRuns)
                .WhenAsync(Transferring)
                .Then(TheTransferFails)
                .And(FirstKeepsOnlyTheRestOfTheStack)
                .And(SecondKeepsWhatIsLeftOfTheReceivedStack)
                .And(TheGoldGoesBack)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATransferThatDoesNotFitLeavesEveryStackAsItWas()
        {
            await new Spec("A transfer the receiver has no room for restores every stack it touched")
                .Given(FirstOffersPartOfAStackSecondAlreadyHolds)
                .And(SecondOffersAnItemFirstHasNoRoomFor)
                .WhenAsync(Transferring)
                .Then(TheTransferFails)
                .And(BothCharactersAreAsBefore)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOfferNoLongerCoveredIsRefused()
        {
            await new Spec("An offer the giver no longer covers moves nothing")
                .GivenAsync(FirstOffersGoldAndPartOfAStack)
                .And(FirstSpendsTheirGold)
                .WhenAsync(Transferring)
                .Then(TheTransferFails)
                .And(BothCharactersAreAsBefore)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATransferredItemKeepsItsInstanceData()
        {
            await new Spec("A transferred item arrives with its instance data under a new id")
                .GivenAsync(SecondOffersBankGoldAndAnArmorWithOptions)
                .WhenAsync(Transferring)
                .Then(TheTransferSucceeds)
                .And(TheArmorKeepsItsData)
                .ExecuteAsync();
        }

        private static InventoryItemInstance Stack(Item item, short amount, ClientSession owner) =>
            InventoryItemInstance.Create(new ItemInstance(item) { Amount = amount }, owner.Character.CharacterId);

        private Task FirstOffersGoldAndPartOfAStack()
        {
            _first.Character.Gold = 1_000;
            _firstStack = World.InventoryService.AddItemToPocket(_first.Character, Stack(Stackable, 10, _first), NoscorePocketType.Main, 0).NotNull().First();
            _firstOffer = new TransferOffer(600, 0, new Dictionary<InventoryItemInstance, short> { [_firstStack] = 4 });
            _before = new Snapshot(_first, _second);
            return Task.CompletedTask;
        }

        private async Task SecondOffersBankGoldAndAnArmorWithOptions()
        {
            _second.Character.BankGold = 5_000;
            _armor = new WearableInstance(Armor, NullLogger<WearableInstance>.Instance, World.LogLanguageLocalizer)
            {
                Amount = 1,
                Rare = 5,
                Upgrade = 7,
                IsFixed = true,
                PityGauge = 12,
                ShellRarity = 3,
                DurabilityPoint = 40
            };
            _armorEntry = World.InventoryService.AddItemToPocket(_second.Character, InventoryItemInstance.Create(_armor, _second.Character.CharacterId)).NotNull().First();
            await _optionDao.TryInsertOrUpdateAsync(new EquipmentOptionDto
            {
                Id = Guid.NewGuid(), WearableInstanceId = _armor.Id, Level = 1, Type = 2, Value = 3
            }).OrThrowAsync();
            _secondOffer = new TransferOffer(0, 5_000, new Dictionary<InventoryItemInstance, short> { [_armorEntry] = 1 });
            _before = new Snapshot(_first, _second);
        }

        private void FirstOffersPartOfAStackSecondAlreadyHolds()
        {
            _firstStack = World.InventoryService.AddItemToPocket(_first.Character, Stack(Stackable, 5, _first), NoscorePocketType.Main, 0).NotNull().First();
            World.InventoryService.AddItemToPocket(_first.Character, Stack(Filler, 999, _first), NoscorePocketType.Main, 1);
            _secondStack = World.InventoryService.AddItemToPocket(_second.Character, Stack(Stackable, 10, _second), NoscorePocketType.Main, 0).NotNull().First();
            _firstOffer = new TransferOffer(0, 0, new Dictionary<InventoryItemInstance, short> { [_firstStack] = 3 });
        }

        private void SecondOffersAnItemFirstHasNoRoomFor()
        {
            _secondOther = World.InventoryService.AddItemToPocket(_second.Character, Stack(Other, 1, _second), NoscorePocketType.Main, 1).NotNull().First();
            _secondOffer = new TransferOffer(0, 0, new Dictionary<InventoryItemInstance, short> { [_secondOther] = 1 });
            _before = new Snapshot(_first, _second);
        }

        private void FirstSpendsTheirGold()
        {
            _first.Character.Gold = 100;
            _before = new Snapshot(_first, _second);
        }

        private void FirstPicksSomethingUpWhileTheFailingWriteRuns() =>
            WhenSaving().Callback(() =>
            {
                _first.Character.Gold += 50;
                _picked = World.InventoryService.AddItemToPocket(_first.Character, Stack(Other, 2, _first)).NotNull().First();
            }).ReturnsAsync(false);

        private void SecondUsesPartOfTheReceivedStackWhileTheFailingWriteRuns() =>
            WhenSaving().Callback(() =>
            {
                var received = _second.Character.Inventory.Values.Single(i => i.ItemInstance.ItemVNum == Stackable.VNum);
                _second.Character.Inventory.TryConsume(received, 1);
            }).ReturnsAsync(false);

        private void FirstHasItsOwnThingsAndWhatItPickedUp()
        {
            var inventory = _first.Character.Inventory;
            Assert.AreEqual(1_050L, _first.Character.Gold);
            Assert.AreEqual(0L, _first.Character.BankGold);
            Assert.AreEqual((short)10, inventory[_firstStack.ItemInstanceId].ItemInstance.Amount);
            Assert.AreEqual((short)2, inventory[_picked.ItemInstanceId].ItemInstance.Amount);
            Assert.AreEqual(2, inventory.Count);
        }

        private void SecondIsAsBefore()
        {
            Assert.AreEqual(0L, _second.Character.Gold);
            Assert.AreEqual(5_000L, _second.Character.BankGold);
            Assert.AreSame(_armorEntry, _second.Character.Inventory.Values.Single());
        }

        private void FirstKeepsOnlyTheRestOfTheStack() =>
            Assert.AreEqual((short)6, _first.Character.Inventory.Values.Single().ItemInstance.Amount);

        private void SecondKeepsWhatIsLeftOfTheReceivedStack() =>
            Assert.AreEqual((short)3, _second.Character.Inventory.Values.Single().ItemInstance.Amount);

        private void TheGoldGoesBack()
        {
            Assert.AreEqual(1_000L, _first.Character.Gold);
            Assert.AreEqual(0L, _second.Character.Gold);
        }

        private void TheSaveFails() => WhenSaving().ReturnsAsync(false);

        private void TheSaveHasABug() => WhenSaving().ThrowsAsync(new InvalidOperationException());

        private Moq.Language.Flow.ISetup<ISaveService, Task<bool>> WhenSaving() =>
            _saves.Setup(s => s.SaveTogetherAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<PlayerComponentBundle>()));

        private async Task TransferringThrows()
        {
            try
            {
                await Transferring();
            }
            catch (InvalidOperationException e)
            {
                _thrown = e;
            }
        }

        private void TheBugReachesTheCaller() => Assert.IsNotNull(_thrown);

        private async Task Transferring() =>
            _result = await _service.TransferAsync(_first.Character, _firstOffer, _second.Character, _secondOffer);

        private void TheTransferSucceeds() => Assert.IsNotNull(_result);

        private void TheTransferFails() => Assert.IsNull(_result);

        private void BothAreStoredInOneSave()
        {
            var (first, second) = (_first.Character, _second.Character);
            _saves.Verify(s => s.SaveTogetherAsync(first, second), Times.Once);
        }

        private void BothCharactersHaveTheirNewBalances()
        {
            Assert.AreEqual(400L, _first.Character.Gold);
            Assert.AreEqual(600L, _second.Character.Gold);
            Assert.AreEqual(5_000L, _first.Character.BankGold);
            Assert.AreEqual(0L, _second.Character.BankGold);
        }

        private void TheItemsAreWithTheirNewOwners()
        {
            Assert.AreEqual((short)6, _firstStack.ItemInstance.Amount);
            Assert.AreEqual((short)4, _second.Character.Inventory.Values.Single().ItemInstance.Amount);
            var armor = (WearableInstance)_first.Character.Inventory.Values.Single(i => i.ItemInstance.ItemVNum == Armor.VNum).ItemInstance;
            Assert.IsTrue(armor.HasChangedOptions);
            Assert.AreEqual(3, armor.EquipmentOptions.NotNull().Single().Value);
            Assert.AreEqual(armor.Id, armor.EquipmentOptions.NotNull().Single().WearableInstanceId);
        }

        private void TheArmorKeepsItsData()
        {
            var received = (WearableInstance)_first.Character.Inventory.Values.Single().ItemInstance;
            Assert.AreNotSame(_armor, received);
            Assert.AreNotEqual(_armor.Id, received.Id);
            Assert.AreEqual(_armor.Rare, received.Rare);
            Assert.AreEqual(_armor.Upgrade, received.Upgrade);
            Assert.AreEqual(_armor.IsFixed, received.IsFixed);
            Assert.AreEqual(_armor.PityGauge, received.PityGauge);
            Assert.AreEqual(_armor.ShellRarity, received.ShellRarity);
            Assert.AreEqual(_armor.DurabilityPoint, received.DurabilityPoint);
            Assert.AreEqual(0, _second.Character.Inventory.Count);
        }

        private void BothCharactersAreAsBefore() => _before.AssertUnchanged(_first, _second);

        private sealed class Snapshot
        {
            private readonly List<(long Gold, long BankGold, List<(Guid Id, short Vnum, short Amount, short Slot)> Items)> _state;

            public Snapshot(params ClientSession[] sessions) => _state = sessions.Select(Capture).ToList();

            private static (long, long, List<(Guid, short, short, short)>) Capture(ClientSession session) =>
                (session.Character.Gold, session.Character.BankGold,
                    session.Character.Inventory.Values
                        .Select(i => (i.ItemInstanceId, i.ItemInstance.ItemVNum, i.ItemInstance.Amount, i.Slot))
                        .OrderBy(i => i.ItemInstanceId).ToList());

            public void AssertUnchanged(params ClientSession[] sessions)
            {
                for (var i = 0; i < sessions.Length; i++)
                {
                    var now = Capture(sessions[i]);
                    Assert.AreEqual(_state[i].Gold, now.Item1);
                    Assert.AreEqual(_state[i].BankGold, now.Item2);
                    CollectionAssert.AreEqual(_state[i].Items, now.Item3);
                }
            }
        }
    }
}
