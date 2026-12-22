//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.GameObject.Ecs.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Miniland;
using NosCore.Data.StaticEntities;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.WarehouseHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.GameObject.Services.WarehouseService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Warehouse;
using NosCore.Tests.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using NodaTime;

namespace NosCore.GameObject.Tests.Services.WarehouseService
{
    [TestClass]
    public class PersonalWarehouseServiceTests
    {
        private readonly Mock<NosCore.GameObject.Services.SaveService.ISaveService> _saves = new();
        private TestWorld World;
        private ClientSession _session;
        private IItemGenerationService _items;
        private readonly Dictionary<Guid, IItemInstanceDto> _instances = new();
        private readonly List<(Guid Id, WarehouseType Type, short Slot, Guid ItemInstanceId)> _stored = new();
        private readonly Mock<ILogger<WarehouseTransferService>> _log = new();
        private ItemDeliveryService? _delivery;
        private Action? _duringDeposit;
        private bool _refuseDeposits;
        private bool _insertThrows;
        private int _writesBeforeRefusing = int.MaxValue;
        private (bool Stores, bool Throws) _depositFails;
        private bool _depositAttempted;
        private bool _readBackThrows;
        private bool _insertFailed;
        private bool _readBackFailed;

        private const short QuestItem = 1216;
        private const short TimedCostume = 187;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _items = World.CreateItemGenerator(new List<ItemDto>
            {
                new Item { Type = NoscorePocketType.Main, VNum = 1012 },
                new Item { Type = NoscorePocketType.Main, VNum = QuestItem, ItemType = ItemType.Quest1 },
                new Item { Type = NoscorePocketType.Equipment, VNum = 1, ItemType = ItemType.Weapon },
                new Item { Type = NoscorePocketType.Equipment, VNum = TimedCostume, ItemType = ItemType.Fashion, EquipmentSlot = EquipmentType.CostumeSuit, ItemValidTime = 86400 },
                new Item { Type = NoscorePocketType.Miniland, VNum = 3001, ItemType = ItemType.Minigame, MinilandObjectPoint = 21, IsWarehouse = true }
            });
            _session.Character.OpenWarehouse(WarehouseType.Warehouse);
            _saves.Setup(s => s.SaveAsync(It.IsAny<ClientSession>())).ReturnsAsync(true);
            _session.Character.OpenWarehouse(WarehouseType.PetWarehouse);
        }

        private IPersonalWarehouseService Service()
        {
            var hub = new Mock<IWarehouseHub>();
            hub.Setup(s => s.GetWarehouseItems(null, It.IsAny<long?>(), It.IsAny<WarehouseType>(), It.IsAny<byte?>()))
                .ReturnsAsync((Guid? _, long? _, WarehouseType type, byte? slot) =>
                {
                    if (_readBackThrows && _depositAttempted)
                    {
                        _readBackFailed = true;
                        throw new TimeoutException();
                    }

                    return _stored.Where(s => s.Type == type && (slot == null || s.Slot == slot))
                        .Select(s => new WarehouseLink
                        {
                            WarehouseItemId = s.Id,
                            Slot = s.Slot,
                            ItemInstance = new ItemInstanceDto { Id = s.ItemInstanceId }
                        }).ToList();
                });
            hub.Setup(s => s.AddWarehouseItemAsync(It.IsAny<WareHouseDepositRequest>()))
                .ReturnsAsync((WareHouseDepositRequest r) =>
                {
                    _duringDeposit?.Invoke();
                    _depositAttempted = true;
                    if (_refuseDeposits)
                    {
                        return false;
                    }

                    if (_depositFails is { Stores: false, Throws: true })
                    {
                        throw new TimeoutException();
                    }

                    _stored.Add((Guid.NewGuid(), r.WarehouseType, r.Slot, r.ItemInstance.NotNull().Id));
                    if (_depositFails.Throws)
                    {
                        throw new TimeoutException();
                    }
                    return true;
                });
            hub.Setup(s => s.TakeWarehouseItemAsync(It.IsAny<Guid>(), It.IsAny<short>()))
                .Returns(async (Guid id, short amount) =>
                {
                    var index = _stored.FindIndex(s => s.Id == id);
                    var instance = _instances[_stored[index].ItemInstanceId];
                    if (amount == instance.Amount)
                    {
                        _stored.RemoveAt(index);
                        _instances.Remove(instance.Id);
                        var options = (await World.EquipmentOptionDao.Where(o => o.WearableInstanceId == instance.Id).ToListAsync())
                            .Select(o => o.Id).ToList();
                        if (options.Count > 0)
                        {
                            await World.EquipmentOptionDao.TryDeleteAsync(options).OrThrowAsync();
                        }
                    }
                    else
                    {
                        instance.Amount -= amount;
                    }

                    return true;
                });
            hub.Setup(s => s.ReturnWarehouseItemAsync(It.IsAny<long>(), It.IsAny<WarehouseType>(), It.IsAny<short>(),
                    It.IsAny<ItemInstanceDto>()))
                .ReturnsAsync((long _, WarehouseType type, short slot, ItemInstanceDto item) =>
                {
                    _stored.Add((Guid.NewGuid(), type, slot, item.Id));
                    return true;
                });
            hub.Setup(s => s.MoveWarehouseItemAsync(It.IsAny<long>(), It.IsAny<WarehouseType>(), It.IsAny<short>(), It.IsAny<short>()))
                .ReturnsAsync((long _, WarehouseType type, short from, short to) =>
                {
                    var source = _stored.Single(s => s.Type == type && s.Slot == from);
                    var destination = _stored.FindIndex(s => s.Type == type && s.Slot == to);
                    if (destination >= 0)
                    {
                        _stored[destination] = _stored[destination] with { Slot = from };
                    }

                    _stored[_stored.IndexOf(source)] = source with { Slot = to };
                    return true;
                });

            hub.Setup(s => s.StackWarehouseItemAsync(It.IsAny<long>(), It.IsAny<WarehouseType>(), It.IsAny<short>(),
                    It.IsAny<short>(), It.IsAny<short>(), It.IsAny<short>(), It.IsAny<Guid>()))
                .ReturnsAsync((long _, WarehouseType type, short slot, short vnum, short amount, short max, Guid _) =>
                {
                    var stack = At(type, slot);
                    var added = (short)Math.Min(amount, max - stack.Amount);
                    stack.Amount += added;
                    return added;
                });
            hub.Setup(s => s.MergeWarehouseItemAsync(It.IsAny<long>(), It.IsAny<WarehouseType>(), It.IsAny<short>(),
                    It.IsAny<short>(), It.IsAny<short>(), It.IsAny<short>()))
                .ReturnsAsync((long _, WarehouseType type, short from, short to, short amount, short max) =>
                {
                    var source = At(type, from);
                    var destination = At(type, to);
                    var moved = (short)Math.Min(Math.Min(amount, source.Amount), max - destination.Amount);
                    destination.Amount += moved;
                    source.Amount -= moved;
                    if (source.Amount == 0)
                    {
                        _stored.RemoveAll(s => s.Type == type && s.Slot == from);
                    }

                    return moved;
                });

            var instances = DaoMock.Create<IItemInstanceDto?, Guid>();
            instances.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IItemInstanceDto?>()))
                .ReturnsAsync((IItemInstanceDto? i) =>
                {
                    if (_insertThrows)
                    {
                        _insertFailed = true;
                        throw new TimeoutException();
                    }

                    if (_writesBeforeRefusing-- <= 0)
                    {
                        return null;
                    }

                    return _instances[i.NotNull().Id] = i.NotNull();
                });
            instances.Setup(s => s.TryDeleteAsync(It.IsAny<Guid>()))
                .ReturnsAsync((Guid id) => _instances.Remove(id, out var removed) ? removed : null);
            instances.Setup(s => s.FirstOrDefaultAsync(It.IsAny<Expression<Func<IItemInstanceDto?, bool>>>()))
                .ReturnsAsync((Expression<Func<IItemInstanceDto?, bool>> p) => _instances.Values.FirstOrDefault(p.Compile()));

            World.UseReal<IShellOptionService, GameObject.Services.ShellOptionService.ShellOptionService>();
            World.Inject<IItemDeliveryService>(_delivery ??= World.Create<ItemDeliveryService>());
            World.Inject(hub.Object);
            World.Inject(instances.Object);
            World.Inject(_items);
            World.Inject(_saves.Object);
            World.Inject(_log.Object);
            return new PersonalWarehouseService(World.Create<WarehouseTransferService>());
        }

        private void OwnsAMinilandWarehouse()
        {
            var warehouse = InventoryItemInstance.Create(_items.Create(3001, 1), _session.Character.CharacterId);
            warehouse.Type = NoscorePocketType.Miniland;
            _session.Character.Inventory[warehouse.Id] = warehouse;
        }

        private void HasThePartnerBackpack() =>
            _session.Character.StaticBonusList.Add(new StaticBonusDto
            {
                CharacterId = _session.Character.CharacterId,
                StaticBonusType = StaticBonusType.PetBackPack
            });

        private void Holds(short vnum, short amount) =>
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_items.Create(vnum, amount), _session.Character.CharacterId));

        private void Store(WarehouseType type, short vnum, short amount, short slot)
        {
            var item = _items.Create(vnum, amount);
            _instances[item.Id] = item;
            _stored.Add((Guid.NewGuid(), type, slot, item.Id));
        }

        private void StoreWornCostume(short slot, Duration left)
        {
            Store(WarehouseType.Warehouse, TimedCostume, 1, slot);
            At(WarehouseType.Warehouse, slot).ItemDeleteTime = World.Clock.GetCurrentInstant().Plus(left);
        }

        private void ThePlayerIsToldTheItemDisappeared() =>
            PacketAssert.AreEqual(_session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.ItemDisappeared, 2,
                TimedCostume.ToString()), _session.LastPackets.OfType<SayiPacket>().Single());

        private IItemInstanceDto At(WarehouseType type, short slot) =>
            _instances[_stored.Single(s => s.Type == type && s.Slot == slot).ItemInstanceId];

        private Task DepositAsync(short amount, short newSlot, bool partnerBackpack = false) =>
            Service().DepositAsync(_session, partnerBackpack ? WarehouseType.PetWarehouse : WarehouseType.Warehouse,
                PocketType.Main, 0, amount, newSlot);

        [TestMethod]
        public async Task TheMinilandWarehouseOpensWithTheSizeOfTheWarehouseOwned()
        {
            OwnsAMinilandWarehouse();
            Store(WarehouseType.Warehouse, 1012, 5, 3);

            await Service().OpenAsync(_session, WarehouseType.Warehouse);

            var stash = _session.LastPackets.OfType<StashAllPacket>().Single();
            Assert.AreEqual(21, stash.WarehouseSize);
            Assert.AreEqual(3, stash.Items.NotNull().Single().Slot);
        }

        [TestMethod]
        public async Task AQuestItemStaysInTheBagAndTheWarehouseSaysWhy()
        {
            OwnsAMinilandWarehouse();
            Holds(QuestItem, 1);

            await DepositAsync(1, 0);

            Assert.AreEqual(0, _stored.Count);
            Assert.AreEqual(1, _session.Character.Inventory.CountItem(QuestItem));
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.CannotStoreInWarehouse },
                _session.LastPackets.OfType<MsgiPacket>().Single());
        }

        [TestMethod]
        public async Task ADepositWithNoWarehouseOpenIsIgnored()
        {
            OwnsAMinilandWarehouse();
            Holds(1012, 10);
            _session.Character.CloseWarehouses();

            await DepositAsync(4, 2);

            Assert.AreEqual(0, _stored.Count);
            Assert.AreEqual(10, _session.Character.Inventory.CountItem(1012));
        }

        [TestMethod]
        public async Task OpeningTheWarehouseAllowsDeposits()
        {
            OwnsAMinilandWarehouse();
            Holds(1012, 10);
            _session.Character.CloseWarehouses();

            await Service().OpenAsync(_session, WarehouseType.Warehouse);
            await DepositAsync(4, 2);

            Assert.AreEqual(4, At(WarehouseType.Warehouse, 2).Amount);
        }

        [TestMethod]
        public async Task DepositingPartOfAStackKeepsTheRestInTheBag()
        {
            OwnsAMinilandWarehouse();
            Holds(1012, 10);

            await DepositAsync(4, 2);

            Assert.AreEqual(4, At(WarehouseType.Warehouse, 2).Amount);
            Assert.AreEqual(6, _session.Character.Inventory.CountItem(1012));
            Assert.AreEqual(2, _session.LastPackets.OfType<StashClientPacket>().Single().Items.NotNull().Single().Slot);
            _saves.Verify(s => s.SaveAsync(_session), Times.Once, "the bag is stored with the deposit");
        }

        [TestMethod]
        public async Task ADepositTheBagCannotSaveGoesBackToTheBag()
        {
            OwnsAMinilandWarehouse();
            Holds(1012, 10);
            _saves.Setup(s => s.SaveAsync(_session)).ReturnsAsync(false);

            await DepositAsync(4, 2);

            Assert.IsEmpty(_stored);
            Assert.AreEqual(10, _session.Character.Inventory.CountItem(1012));
            Assert.IsFalse(_session.LastPackets.OfType<StashClientPacket>().Any());
        }

        [TestMethod]
        public async Task ADepositOntoAStackTheBagCannotSaveGoesBackToTheBag()
        {
            OwnsAMinilandWarehouse();
            Store(WarehouseType.Warehouse, 1012, 5, 2);
            Holds(1012, 10);
            _saves.Setup(s => s.SaveAsync(_session)).ReturnsAsync(false);

            await DepositAsync(4, 2);

            Assert.AreEqual(5, At(WarehouseType.Warehouse, 2).Amount);
            Assert.AreEqual(10, _session.Character.Inventory.CountItem(1012));
        }

        [TestMethod]
        public async Task AWithdrawalTheBagCannotSaveGoesBackToTheWarehouse()
        {
            OwnsAMinilandWarehouse();
            Store(WarehouseType.Warehouse, 1012, 5, 3);
            _saves.Setup(s => s.SaveAsync(_session)).ReturnsAsync(false);

            await Service().WithdrawAsync(_session, WarehouseType.Warehouse, 3, 5);

            Assert.AreEqual(5, At(WarehouseType.Warehouse, 3).Amount);
            Assert.AreEqual(0, _session.Character.Inventory.CountItem(1012));
        }

        [TestMethod]
        public async Task ADepositShowsTheWarehouseSlotBeforeTheBag()
        {
            OwnsAMinilandWarehouse();
            Holds(1012, 10);

            await DepositAsync(4, 2);

            var sent = _session.LastPackets.Where(p => p is StashClientPacket or IvnPacket).ToList();
            Assert.AreEqual(2, sent.Count);
            Assert.AreEqual(2, (sent[0] as StashClientPacket).NotNull().Items.NotNull().Single().Slot);
            Assert.AreEqual(6, (sent[1] as IvnPacket).NotNull().IvnSubPackets.NotNull().OfType<IvnSubPacket>().Single().RareAmount);
        }

        [TestMethod]
        public async Task ADepositWhoseSourceIsTakenMeanwhileIsNotDuplicated()
        {
            OwnsAMinilandWarehouse();
            Holds(1012, 10);
            var source = _session.Character.Inventory.LoadBySlotAndType(0, NoscorePocketType.Main).NotNull();
            var takenElsewhere = false;
            _duringDeposit = () => takenElsewhere = _session.Character.Inventory.TryConsume(source, 10);

            await DepositAsync(10, 2);

            var stored = _stored.Sum(s => _instances[s.ItemInstanceId].Amount);
            Assert.AreEqual(10, stored + (takenElsewhere ? 10 : 0) + _session.Character.Inventory.CountItem(1012));
        }

        [TestMethod]
        public async Task ADepositTheWarehouseRefusesLeavesTheItemInTheBag()
        {
            OwnsAMinilandWarehouse();
            Holds(1012, 10);
            _refuseDeposits = true;

            await DepositAsync(10, 2);

            Assert.AreEqual(0, _stored.Count);
            Assert.AreEqual((short?)10, _session.Character.Inventory.LoadBySlotAndType(0, NoscorePocketType.Main)?.ItemInstance.Amount);
        }

        [TestMethod]
        public async Task ADepositWhoseCopyCannotBeWrittenLeavesTheItemInTheBag()
        {
            OwnsAMinilandWarehouse();
            Holds(1012, 10);
            _insertThrows = true;

            await DepositIgnoringFailureAsync(10, 2);

            Assert.IsTrue(_insertFailed, "the copy's write failed");
            Assert.AreEqual(0, _stored.Count);
            Assert.AreEqual(10, _session.Character.Inventory.CountItem(1012));
        }

        [TestMethod]
        public async Task ADepositTheWarehouseFailsBeforeStoringLeavesTheItemInTheBag()
        {
            OwnsAMinilandWarehouse();
            Holds(1012, 10);
            _depositFails = (Stores: false, Throws: true);

            await DepositIgnoringFailureAsync(10, 2);

            Assert.IsTrue(_depositAttempted, "the warehouse call was made and failed");
            Assert.AreEqual(0, _stored.Count);
            Assert.AreEqual(10, _session.Character.Inventory.CountItem(1012));
        }

        [TestMethod]
        public async Task ADepositTheWarehouseStoredBeforeFailingStaysInTheWarehouseOnly()
        {
            OwnsAMinilandWarehouse();
            Holds(1012, 10);
            _depositFails = (Stores: true, Throws: true);

            await DepositIgnoringFailureAsync(10, 2);

            Assert.IsTrue(_depositAttempted, "the warehouse call was made and failed");
            Assert.AreEqual(10, At(WarehouseType.Warehouse, 2).Amount);
            Assert.AreEqual(0, _session.Character.Inventory.CountItem(1012));
        }

        [TestMethod]
        public async Task ADepositWhoseOutcomeCannotBeReadBackIsKeptOnceAndNotGivenBack()
        {
            OwnsAMinilandWarehouse();
            Holds(1012, 10);
            _depositFails = (Stores: false, Throws: true);
            _readBackThrows = true;

            await DepositIgnoringFailureAsync(10, 2);

            Assert.IsTrue(_readBackFailed, "the read-back failed");
            Assert.AreEqual(0, _session.Character.Inventory.CountItem(1012));
            Assert.AreEqual(10, _instances.Values.Where(i => i.ItemVNum == 1012).Sum(i => i.Amount), "the copy is kept for recovery");
            _saves.Verify(s => s.SaveAsync(_session), Times.Once, "the bag is stored without the deposited amount");
        }

        [TestMethod]
        public async Task AnUnconfirmedDepositWhoseBagCannotBeSavedIsLogged()
        {
            OwnsAMinilandWarehouse();
            Holds(1012, 10);
            _depositFails = (Stores: false, Throws: true);
            _readBackThrows = true;
            _saves.Setup(s => s.SaveAsync(_session)).ReturnsAsync(false);

            await DepositIgnoringFailureAsync(10, 2);

            Assert.IsTrue(_readBackFailed, "the read-back failed");
            _log.Verify(l => l.Log(LogLevel.Error, It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((state, _) => $"{state}".Contains("DEPOSIT_DEBIT_NOT_SAVED")),
                It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
        }

        private async Task DepositIgnoringFailureAsync(short amount, short newSlot)
        {
            try
            {
                await DepositAsync(amount, newSlot);
            }
            catch (TimeoutException)
            {
            }
        }

        [TestMethod]
        public async Task WithoutAMinilandWarehouseNothingCanBeStored()
        {
            Holds(1012, 10);

            await DepositAsync(10, 0);

            Assert.AreEqual(0, _stored.Count);
            Assert.AreEqual(10, _session.Character.Inventory.CountItem(1012));
        }

        [TestMethod]
        public async Task DepositingBeyondTheWarehouseSizeDoesNothing()
        {
            OwnsAMinilandWarehouse();
            Holds(1012, 10);

            await DepositAsync(10, 21);

            Assert.AreEqual(0, _stored.Count);
        }

        [TestMethod]
        public async Task ABoundItemCanBeKeptInTheOwnWarehouse()
        {
            OwnsAMinilandWarehouse();
            var weapon = _items.Create(1, 1);
            weapon.BoundCharacterId = _session.Character.CharacterId;
            World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(weapon, _session.Character.CharacterId));

            await Service().DepositAsync(_session, WarehouseType.Warehouse, PocketType.Equipment, 0, 1, 0);

            Assert.AreEqual(1, At(WarehouseType.Warehouse, 0).ItemVNum);
        }

        private static readonly (byte Level, byte Type, int Value)[] ShellOptions = [(1, 3, 40), (2, 7, 12)];

        private async Task<IItemInstance> AWeaponWithOptionsAsync()
        {
            var weapon = _items.Create(1, 1);
            await World.EquipmentOptionDao.TryInsertOrUpdateAsync(ShellOptions.Select(o => new EquipmentOptionDto
            {
                Id = Guid.NewGuid(), WearableInstanceId = weapon.Id, Level = o.Level, Type = o.Type, Value = o.Value
            }).ToList()).OrThrowAsync();
            return weapon;
        }

        private async Task HasTheShellOptionsAsync(Guid itemInstanceId) =>
            CollectionAssert.AreEqual(ShellOptions,
                ((await World.EquipmentOptionDao.Where(o => o.WearableInstanceId == itemInstanceId).ToListAsync()))
                .OrderBy(o => o.Level).Select(o => (o.Level, o.Type, o.Value)).ToArray());

        [TestMethod]
        public async Task ADepositedWeaponKeepsItsShellOptions()
        {
            OwnsAMinilandWarehouse();
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(await AWeaponWithOptionsAsync(), _session.Character.CharacterId));

            await Service().DepositAsync(_session, WarehouseType.Warehouse, PocketType.Equipment, 0, 1, 0);

            await HasTheShellOptionsAsync(At(WarehouseType.Warehouse, 0).Id);
        }

        [TestMethod]
        public async Task AWithdrawnWeaponKeepsItsShellOptions()
        {
            OwnsAMinilandWarehouse();
            var weapon = await AWeaponWithOptionsAsync();
            _instances[weapon.Id] = weapon;
            _stored.Add((Guid.NewGuid(), WarehouseType.Warehouse, 0, weapon.Id));

            await Service().WithdrawAsync(_session, WarehouseType.Warehouse, 0, 1);

            await HasTheShellOptionsAsync(_session.Character.Inventory.LoadBySlotAndType(0, NoscorePocketType.Equipment).NotNull()
                .ItemInstanceId);
        }

        [TestMethod]
        public async Task AWeaponThatDoesNotFitInTheBagGoesBackWithItsShellOptions()
        {
            OwnsAMinilandWarehouse();
            while (World.InventoryService.AddItemToPocket(_session.Character,
                       InventoryItemInstance.Create(_items.Create(1, 1), _session.Character.CharacterId)) is { Count: > 0 })
            {
            }

            var weapon = await AWeaponWithOptionsAsync();
            _instances[weapon.Id] = weapon;
            _stored.Add((Guid.NewGuid(), WarehouseType.Warehouse, 0, weapon.Id));

            await Service().WithdrawAsync(_session, WarehouseType.Warehouse, 0, 1);

            await HasTheShellOptionsAsync(At(WarehouseType.Warehouse, 0).Id);
        }

        [TestMethod]
        public async Task AWeaponThatDoesNotFitGoesBackEvenWhenItsRowCannotBeWrittenAgain()
        {
            OwnsAMinilandWarehouse();
            while (World.InventoryService.AddItemToPocket(_session.Character,
                       InventoryItemInstance.Create(_items.Create(1, 1), _session.Character.CharacterId)) is { Count: > 0 })
            {
            }

            var weapon = await AWeaponWithOptionsAsync();
            _instances[weapon.Id] = weapon;
            _stored.Add((Guid.NewGuid(), WarehouseType.Warehouse, 0, weapon.Id));
            _writesBeforeRefusing = 1;

            await Service().WithdrawAsync(_session, WarehouseType.Warehouse, 0, 1);

            await HasTheShellOptionsAsync(At(WarehouseType.Warehouse, 0).Id);
        }

        [TestMethod]
        public async Task WithdrawingPartOfAStackLeavesTheRest()
        {
            OwnsAMinilandWarehouse();
            Store(WarehouseType.Warehouse, 1012, 5, 3);

            await Service().WithdrawAsync(_session, WarehouseType.Warehouse, 3, 2);

            Assert.AreEqual(3, At(WarehouseType.Warehouse, 3).Amount);
            Assert.AreEqual(2, _session.Character.Inventory.CountItem(1012));
            _saves.Verify(s => s.SaveAsync(_session), Times.Once, "the bag is stored with the withdrawal");
        }

        [TestMethod]
        public async Task MovingOntoAnotherItemSwapsThem()
        {
            OwnsAMinilandWarehouse();
            Store(WarehouseType.Warehouse, 1012, 5, 3);
            Store(WarehouseType.Warehouse, 1, 1, 4);

            await Service().MoveAsync(_session, WarehouseType.Warehouse, 3, 5, 4);

            Assert.AreEqual(1012, At(WarehouseType.Warehouse, 4).ItemVNum);
            Assert.AreEqual(1, At(WarehouseType.Warehouse, 3).ItemVNum);
        }

        [TestMethod]
        public async Task DepositingOntoTheSameItemAddsToItsStack()
        {
            OwnsAMinilandWarehouse();
            Store(WarehouseType.Warehouse, 1012, 5, 2);
            Holds(1012, 10);

            await DepositAsync(4, 2);

            Assert.AreEqual(9, At(WarehouseType.Warehouse, 2).Amount);
            Assert.AreEqual(1, _stored.Count);
            Assert.AreEqual(6, _session.Character.Inventory.CountItem(1012));
            Assert.AreEqual(9, _session.LastPackets.OfType<StashClientPacket>().Single().Items.NotNull().Single().Amount);
            _saves.Verify(s => s.SaveAsync(_session), Times.Once, "the bag is stored with the deposit");
        }

        [TestMethod]
        public async Task DepositingOntoAFullStackOnlyMovesWhatFits()
        {
            OwnsAMinilandWarehouse();
            Store(WarehouseType.Warehouse, 1012, 995, 2);
            Holds(1012, 10);

            await DepositAsync(10, 2);

            Assert.AreEqual(999, At(WarehouseType.Warehouse, 2).Amount);
            Assert.AreEqual(6, _session.Character.Inventory.CountItem(1012));
        }

        [TestMethod]
        public async Task DepositingOntoAnotherItemLeavesBothWhereTheyAre()
        {
            OwnsAMinilandWarehouse();
            Store(WarehouseType.Warehouse, 1, 1, 2);
            Holds(1012, 10);

            await DepositAsync(4, 2);

            Assert.AreEqual(1, At(WarehouseType.Warehouse, 2).ItemVNum);
            Assert.AreEqual(10, _session.Character.Inventory.CountItem(1012));
        }

        [TestMethod]
        public async Task MovingOntoTheSameItemAddsToItsStack()
        {
            OwnsAMinilandWarehouse();
            Store(WarehouseType.Warehouse, 1012, 5, 3);
            Store(WarehouseType.Warehouse, 1012, 7, 4);

            await Service().MoveAsync(_session, WarehouseType.Warehouse, 3, 2, 4);

            Assert.AreEqual(3, At(WarehouseType.Warehouse, 3).Amount);
            Assert.AreEqual(9, At(WarehouseType.Warehouse, 4).Amount);
        }

        [TestMethod]
        public async Task MovingAWholeStackOntoTheSameItemEmptiesItsSlot()
        {
            OwnsAMinilandWarehouse();
            Store(WarehouseType.Warehouse, 1012, 5, 3);
            Store(WarehouseType.Warehouse, 1012, 7, 4);

            await Service().MoveAsync(_session, WarehouseType.Warehouse, 3, 5, 4);

            Assert.AreEqual(12, At(WarehouseType.Warehouse, 4).Amount);
            Assert.IsFalse(_stored.Any(s => s.Slot == 3));
            var slots = _session.LastPackets.OfType<StashClientPacket>().Select(p => p.Items.NotNull().Single()).ToList();
            Assert.AreEqual(2, slots.Count);
            Assert.AreEqual(3, slots[1].Slot);
            Assert.AreEqual(0, slots[1].VNum);
        }

        [TestMethod]
        public async Task ThePartnerBackpackHoldsFiftyItemsOnceBought()
        {
            HasThePartnerBackpack();
            Store(WarehouseType.PetWarehouse, 1012, 5, 49);

            await Service().OpenAsync(_session, WarehouseType.PetWarehouse);

            var stash = _session.LastPackets.OfType<PStashAllPacket>().Single();
            Assert.AreEqual(50, stash.WarehouseSize);
            Assert.AreEqual(49, stash.Items.NotNull().Single().Slot);
        }

        [TestMethod]
        public async Task DepositingIntoThePartnerBackpackKeepsItApartFromTheWarehouse()
        {
            OwnsAMinilandWarehouse();
            HasThePartnerBackpack();
            Holds(1012, 10);

            await DepositAsync(10, 30, partnerBackpack: true);

            Assert.AreEqual(10, At(WarehouseType.PetWarehouse, 30).Amount);
            Assert.IsFalse(_stored.Any(s => s.Type == WarehouseType.Warehouse));
            Assert.AreEqual(30, _session.LastPackets.OfType<PStashClientPacket>().Single().Items.NotNull().Single().Slot);
        }

        [TestMethod]
        public async Task WithoutThePartnerBackpackNothingGoesIntoIt()
        {
            OwnsAMinilandWarehouse();
            Holds(1012, 10);

            await DepositAsync(10, 0, partnerBackpack: true);

            Assert.AreEqual(0, _stored.Count);
        }

        [TestMethod]
        public async Task WithdrawingFromThePartnerBackpackTakesFromIt()
        {
            HasThePartnerBackpack();
            Store(WarehouseType.PetWarehouse, 1012, 5, 3);
            Store(WarehouseType.Warehouse, 1012, 7, 3);

            await Service().WithdrawAsync(_session, WarehouseType.PetWarehouse, 3, 5);

            Assert.AreEqual(5, _session.Character.Inventory.CountItem(1012));
            Assert.AreEqual(7, At(WarehouseType.Warehouse, 3).Amount);
            Assert.IsFalse(_stored.Any(s => s.Type == WarehouseType.PetWarehouse));
        }

        [TestMethod]
        public async Task OpeningTheWarehouseTakesOutATimedItemWhoseTimeRanOut()
        {
            OwnsAMinilandWarehouse();
            StoreWornCostume(2, Duration.FromMinutes(-1));
            Store(WarehouseType.Warehouse, 1012, 5, 3);

            await Service().OpenAsync(_session, WarehouseType.Warehouse);

            Assert.AreEqual(3, _session.LastPackets.OfType<StashAllPacket>().Single().Items.NotNull().Single().Slot);
            Assert.IsFalse(_stored.Any(s => s.Slot == 2));
            ThePlayerIsToldTheItemDisappeared();
        }

        [TestMethod]
        public async Task ATimedItemWithTimeLeftStaysInTheWarehouse()
        {
            OwnsAMinilandWarehouse();
            StoreWornCostume(2, Duration.FromHours(1));

            await Service().OpenAsync(_session, WarehouseType.Warehouse);

            Assert.AreEqual(2, _session.LastPackets.OfType<StashAllPacket>().Single().Items.NotNull().Single().Slot);
            Assert.IsFalse(_session.LastPackets.OfType<SayiPacket>().Any());
        }

        [TestMethod]
        public async Task WithdrawingATimedItemWhoseTimeRanOutEmptiesTheSlotInstead()
        {
            OwnsAMinilandWarehouse();
            StoreWornCostume(2, Duration.FromHours(1));
            World.Clock.AdvanceHours(2);

            await Service().WithdrawAsync(_session, WarehouseType.Warehouse, 2, 1);

            Assert.AreEqual(0, _session.Character.Inventory.CountItem(TimedCostume));
            Assert.AreEqual(0, _stored.Count);
            PacketAssert.AreEqual(new StashClientPacket { Items = [((IItemInstance?)null).GenerateWarehouseSubPacket(2)] },
                _session.LastPackets.OfType<StashClientPacket>().Single());
            ThePlayerIsToldTheItemDisappeared();
        }
    }
}
