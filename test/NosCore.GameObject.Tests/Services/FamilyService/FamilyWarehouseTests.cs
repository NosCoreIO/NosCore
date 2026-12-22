//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Ecs.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Miniland;
using NosCore.Data.StaticEntities;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.WarehouseHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.GameObject.Services.WarehouseService;
using NosCore.Packets.ClientPackets.Families;
using NosCore.Packets.ClientPackets.Warehouse;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Warehouse;
using NosCore.Tests.Shared;
using NodaTime;
using NosCore.Packets.ServerPackets.Chats;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using FamilyAuthority = NosCore.Data.Enumerations.Family.FamilyAuthority;
using FamilyLogType = NosCore.Data.Enumerations.Family.FamilyLogType;
using NosCore.Data.Enumerations.Audit;

namespace NosCore.GameObject.Tests.Services.FamilyService
{
    [TestClass]
    public class FamilyWarehouseTests
    {
        private readonly Mock<NosCore.GameObject.Services.SaveService.ISaveService> _saves = new();
        private TestWorld World;
        private const long FamilyId = 9;
        private ClientSession _session;
        private IItemGenerationService _items;
        private readonly Dictionary<Guid, IItemInstanceDto> _instances = new();
        private readonly List<(Guid Id, short Slot, Guid ItemInstanceId)> _stored = new();
        private bool _takenElsewhere;
        private readonly Dictionary<Guid, short> _stackOutcomes = new();
        private Action? _stackReplyLost;
        private const short QuestItem = 1216;
        private Action? _beforeTheDepositFails;
        private readonly Mock<IFamilyLogService> _log = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _saves.Setup(s => s.SaveAsync(It.IsAny<ClientSession>())).ReturnsAsync(true);
            _items = World.CreateItemGenerator(new List<ItemDto>
            {
                new Item { Type = NoscorePocketType.Main, VNum = 1012, IsTradable = true },
                new Item { Type = NoscorePocketType.Main, VNum = 1013 },
                new Item { Type = NoscorePocketType.Main, VNum = QuestItem, ItemType = ItemType.Quest1, IsTradable = true },
                new Item { Type = NoscorePocketType.Equipment, VNum = 1, ItemType = ItemType.Weapon, IsTradable = true },
                new Item { Type = NoscorePocketType.Equipment, VNum = 2, ItemType = ItemType.Fashion, IsTradable = true }
            });
            JoinFamily(FamilyAuthority.Head, 21);
            _session.Character.OpenWarehouse(WarehouseType.FamilyWareHouse);
        }

        private void JoinFamily(FamilyAuthority authority, byte warehouseSize,
            FamilyAuthorityType memberRights = FamilyAuthorityType.NONE)
        {
            _session.Character.Family = new GameObject.Services.FamilyService.Family
            {
                FamilyId = FamilyId,
                FamilyLevel = 7,
                WarehouseSize = warehouseSize,
                MemberAuthorityType = memberRights,
                Members = new List<FamilyCharacterDto>
                {
                    new() { FamilyId = FamilyId, CharacterId = _session.Character.CharacterId, Authority = authority }
                }
            };
        }

        private FamilyWarehouseService Service()
        {
            var hub = new Mock<IWarehouseHub>();
            hub.Setup(s => s.GetWarehouseItems(null, FamilyId, WarehouseType.FamilyWareHouse, It.IsAny<byte?>()))
                .ReturnsAsync((Guid? _, long? _, WarehouseType _, byte? slot) => _stored.Where(s => slot == null || s.Slot == slot).Select(s => new WarehouseLink
                {
                    WarehouseItemId = s.Id,
                    Slot = s.Slot,
                    ItemInstance = new ItemInstanceDto { Id = s.ItemInstanceId }
                }).ToList());
            hub.Setup(s => s.AddWarehouseItemAsync(It.IsAny<WareHouseDepositRequest>()))
                .ReturnsAsync((WareHouseDepositRequest r) =>
                {
                    _stored.Add((Guid.NewGuid(), r.Slot, r.ItemInstance.NotNull().Id));
                    if (_beforeTheDepositFails is { } meanwhile)
                    {
                        meanwhile();
                        throw new TimeoutException();
                    }

                    return true;
                });
            hub.Setup(s => s.DeleteWarehouseItemAsync(It.IsAny<Guid>()))
                .ReturnsAsync((Guid id) => !_takenElsewhere && _stored.RemoveAll(s => s.Id == id) == 1);
            hub.Setup(s => s.MoveWarehouseItemAsync(FamilyId, WarehouseType.FamilyWareHouse, It.IsAny<short>(), It.IsAny<short>()))
                .ReturnsAsync((long _, WarehouseType _, short from, short to) =>
                {
                    var source = _stored.Single(s => s.Slot == from);
                    var destination = _stored.FindIndex(s => s.Slot == to);
                    if (destination >= 0)
                    {
                        _stored[destination] = (_stored[destination].Id, from, _stored[destination].ItemInstanceId);
                    }

                    _stored[_stored.IndexOf(source)] = (source.Id, to, source.ItemInstanceId);
                    return true;
                });

            hub.Setup(s => s.TakeWarehouseItemAsync(It.IsAny<Guid>(), It.IsAny<short>()))
                .ReturnsAsync((Guid id, short amount) =>
                {
                    var index = _stored.FindIndex(s => s.Id == id);
                    if (_takenElsewhere || index < 0 || amount <= 0)
                    {
                        return false;
                    }

                    var instance = _instances[_stored[index].ItemInstanceId];
                    if (amount > instance.Amount)
                    {
                        return false;
                    }

                    if (amount == instance.Amount)
                    {
                        _stored.RemoveAt(index);
                    }
                    else
                    {
                        instance.Amount -= amount;
                    }

                    return true;
                });
            hub.Setup(s => s.ReturnWarehouseItemAsync(FamilyId, WarehouseType.FamilyWareHouse, It.IsAny<short>(), It.IsAny<ItemInstanceDto>()))
                .ReturnsAsync((long _, WarehouseType _, short slot, ItemInstanceDto item) =>
                {
                    var existing = _stored.FindIndex(s => s.Slot == slot);
                    if (existing >= 0 && _instances[_stored[existing].ItemInstanceId].ItemVNum == item.ItemVNum)
                    {
                        _instances[_stored[existing].ItemInstanceId].Amount += item.Amount;
                        return true;
                    }

                    _stored.Add((Guid.NewGuid(), slot, item.Id));
                    return true;
                });
            hub.Setup(s => s.StackWarehouseItemAsync(FamilyId, WarehouseType.FamilyWareHouse, It.IsAny<short>(), It.IsAny<short>(),
                    It.IsAny<short>(), It.IsAny<short>(), It.IsAny<Guid>()))
                .ReturnsAsync((long _, WarehouseType _, short slot, short _, short amount, short max, Guid operationId) =>
                {
                    var stack = At(slot);
                    var added = (short)Math.Min(amount, max - stack.Amount);
                    stack.Amount += added;
                    _stackOutcomes[operationId] = added;
                    if (_stackReplyLost is { } meanwhile)
                    {
                        meanwhile();
                        throw new TimeoutException();
                    }

                    return added;
                });
            hub.Setup(s => s.SettleWarehouseStackAsync(It.IsAny<Guid>()))
                .ReturnsAsync((Guid operationId) => _stackOutcomes.GetValueOrDefault(operationId));
            hub.Setup(s => s.SplitWarehouseItemAsync(FamilyId, WarehouseType.FamilyWareHouse, It.IsAny<short>(), It.IsAny<short>(), It.IsAny<ItemInstanceDto>()))
                .ReturnsAsync((long _, WarehouseType _, short from, short to, ItemInstanceDto split) =>
                {
                    if (_stored.Any(s => s.Slot == to))
                    {
                        return false;
                    }

                    _instances[_stored.Single(s => s.Slot == from).ItemInstanceId].Amount -= split.Amount;
                    _stored.Add((Guid.NewGuid(), to, split.Id));
                    return true;
                });

            var instances = DaoMock.Create<IItemInstanceDto?, Guid>();
            instances.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IItemInstanceDto?>()))
                .ReturnsAsync((IItemInstanceDto? i) => _instances[i.NotNull().Id] = i.NotNull());
            instances.Setup(s => s.FirstOrDefaultAsync(It.IsAny<Expression<Func<IItemInstanceDto?, bool>>>()))
                .ReturnsAsync((Expression<Func<IItemInstanceDto?, bool>> p) => _instances.Values.FirstOrDefault(p.Compile()));

            return new FamilyWarehouseService(new WarehouseTransferService(World.InventoryService, hub.Object, instances.Object,
                DaoMock.Create<InventoryItemInstanceDto, Guid>().Object, _items, _saves.Object,
                World.Create<ItemDeliveryService>(), World.Create<NosCore.GameObject.Services.ShellOptionService.ShellOptionService>(),
                NullLogger<WarehouseTransferService>.Instance, World.LogLanguageLocalizer, World.Clock, World.WorldConfiguration, World.ActionLog.Object), _log.Object, World.Clock,
                new Mock<NosCore.GameObject.Services.MinilandService.IMinilandService>().Object);
        }

        private void Store(short vnum, short amount, short slot)
        {
            var item = _items.Create(vnum, amount);
            _instances[item.Id] = item;
            _stored.Add((Guid.NewGuid(), slot, item.Id));
        }

        private IItemInstanceDto At(short slot) => _instances[_stored.Single(s => s.Slot == slot).ItemInstanceId];

        private static Game18NConstString? LastInfo(ClientSession session) =>
            session.LastPackets.OfType<InfoiPacket>().LastOrDefault()?.Message;

        [TestMethod]
        public async Task OpeningShowsTheSizeAndTheStoredItems()
        {
            Store(1012, 5, 3);

            await Service().OpenAsync(_session);

            var stash = _session.LastPackets.OfType<FStashAllPacket>().Single();
            Assert.AreEqual(21, stash.WarehouseSize);
            Assert.AreEqual(3, stash.Items.NotNull().Single().Slot);
        }

        [TestMethod]
        public async Task OpeningTakesOutATimedItemWhoseTimeRanOut()
        {
            Store(2, 1, 4);
            At(4).ItemDeleteTime = World.Clock.GetCurrentInstant().Minus(Duration.FromMinutes(1));
            Store(1012, 5, 3);

            await Service().OpenAsync(_session);

            Assert.AreEqual(3, _session.LastPackets.OfType<FStashAllPacket>().Single().Items.NotNull().Single().Slot);
            Assert.IsFalse(_stored.Any(s => s.Slot == 4));
            Assert.AreEqual(Game18NConstString.ItemDisappeared, _session.LastPackets.OfType<SayiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task AStoredItemIsFoundByItsSlot()
        {
            Store(1012, 5, 3);

            Assert.AreEqual((short?)1012, (await Service().GetItemAsync(_session, 3))?.ItemVNum);
            Assert.IsNull(await Service().GetItemAsync(_session, 4));
        }

        [TestMethod]
        public async Task AMemberWhoCannotOpenTheWarehouseIsNotShownItsItems()
        {
            JoinFamily(FamilyAuthority.Member, 21);
            Store(1012, 5, 3);

            Assert.IsNull(await Service().GetItemAsync(_session, 3));
        }

        [TestMethod]
        public async Task AFamilyWithoutAWarehouseCannotOpenOne()
        {
            JoinFamily(FamilyAuthority.Head, 0);

            await Service().OpenAsync(_session);

            Assert.AreEqual(Game18NConstString.NotQualifiedForWarehouse, LastInfo(_session));
            Assert.IsFalse(_session.LastPackets.OfType<FStashAllPacket>().Any());
        }

        [TestMethod]
        public async Task DepositingMovesPartOfAStackIntoTheWarehouse()
        {
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_items.Create(1012, 10), _session.Character.CharacterId));

            await Service().DepositAsync(_session, PocketType.Main, 0, 4, 2);

            Assert.AreEqual(4, At(2).Amount);
            Assert.AreEqual(6, _session.Character.Inventory.LoadBySlotAndType(0, NoscorePocketType.Main).NotNull().ItemInstance.Amount);
            var name = _session.Character.Name;
            _log.Verify(s => s.AddAsync(FamilyId, FamilyLogType.WareHouseAdded, name, (short)1012, (short)4), Times.Once);
            Assert.AreEqual((short)4, World.RecordedActions().Single(r => r.Action.Type == PlayerActionType.WarehouseDeposited
                && r.Action.Warehouse == WarehouseType.FamilyWareHouse).Action.Amount);
        }

        [TestMethod]
        public async Task TheHistoryNamesWhatANearlyFullStackTook()
        {
            var max = World.WorldConfiguration.Value.MaxItemAmount;
            Store(1012, (short)(max - 4), 0);
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_items.Create(1012, 10), _session.Character.CharacterId));

            await Service().DepositAsync(_session, PocketType.Main, 0, 10, 0);

            Assert.AreEqual(max, At(0).Amount);
            Assert.AreEqual(6, _session.Character.Inventory.LoadBySlotAndType(0, NoscorePocketType.Main).NotNull().ItemInstance.Amount);
            var name = _session.Character.Name;
            _log.Verify(s => s.AddAsync(FamilyId, FamilyLogType.WareHouseAdded, name, (short)1012, (short)4), Times.Once);
        }

        [TestMethod]
        public async Task ADepositTheWarehouseKeepsAfterAFailedSaveIsInTheHistory()
        {
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_items.Create(1012, 10), _session.Character.CharacterId));
            _saves.Setup(s => s.SaveAsync(It.IsAny<ClientSession>())).ReturnsAsync(false);
            _takenElsewhere = true;

            await Service().DepositAsync(_session, PocketType.Main, 0, 4, 0);

            Assert.AreEqual(4, At(0).Amount);
            var name = _session.Character.Name;
            _log.Verify(s => s.AddAsync(FamilyId, FamilyLogType.WareHouseAdded, name, (short)1012, (short)4), Times.Once);
        }

        [TestMethod]
        public async Task ALostAnswerTakesWhatTheDepositAddedEvenWhenTheStackChangedMeanwhile()
        {
            var max = World.WorldConfiguration.Value.MaxItemAmount;
            Store(1012, (short)(max - 4), 0);
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_items.Create(1012, 10), _session.Character.CharacterId));
            _stackReplyLost = () => At(0).Amount -= 50;

            await Service().DepositAsync(_session, PocketType.Main, 0, 10, 0);

            Assert.AreEqual(max - 50, At(0).Amount);
            Assert.AreEqual(6, _session.Character.Inventory.LoadBySlotAndType(0, NoscorePocketType.Main).NotNull().ItemInstance.Amount);
            var name = _session.Character.Name;
            _log.Verify(s => s.AddAsync(FamilyId, FamilyLogType.WareHouseAdded, name, (short)1012, (short)4), Times.Once);
        }

        [TestMethod]
        public async Task DepositingAWholeStackEmptiesTheInventorySlot()
        {
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_items.Create(1012, 10), _session.Character.CharacterId));

            await Service().DepositAsync(_session, PocketType.Main, 0, 10, 0);

            Assert.AreEqual(10, At(0).Amount);
            Assert.IsNull(_session.Character.Inventory.LoadBySlotAndType(0, NoscorePocketType.Main));
        }

        [TestMethod]
        public async Task DepositingBeyondTheWarehouseSizeDoesNothing()
        {
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_items.Create(1012, 10), _session.Character.CharacterId));

            await Service().DepositAsync(_session, PocketType.Main, 0, 10, 21);

            Assert.AreEqual(0, _stored.Count);
            Assert.AreEqual(0, World.RecordedActions().Count);
        }

        [TestMethod]
        public async Task ADepositWithTheFamilyWarehouseClosedIsIgnored()
        {
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_items.Create(1012, 10), _session.Character.CharacterId));

            _session.Character.CloseWarehouse(WarehouseType.FamilyWareHouse);
            await Service().DepositAsync(_session, PocketType.Main, 0, 10, 0);

            Assert.AreEqual(0, _stored.Count);
            Assert.AreEqual(10, _session.Character.Inventory.CountItem(1012));
        }

        [TestMethod]
        public async Task NothingIsDepositedWhileTheOwnShopIsOpen()
        {
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_items.Create(1012, 10), _session.Character.CharacterId));
            _session.Character.Occupation = OccupationState.KeepingShop;

            await Service().DepositAsync(_session, PocketType.Main, 0, 10, 0);

            Assert.AreEqual(0, _stored.Count);
            Assert.AreEqual(10, _session.Character.Inventory.CountItem(1012));
        }

        [TestMethod]
        public async Task NothingIsWithdrawnWhileTheOwnShopIsOpen()
        {
            Store(1012, 5, 3);
            _session.Character.Occupation = OccupationState.KeepingShop;

            await Service().WithdrawAsync(_session, 3, 5);

            Assert.AreEqual(5, At(3).Amount);
            Assert.AreEqual(0, _session.Character.Inventory.CountItem(1012));
        }

        [TestMethod]
        public async Task NothingIsMovedWhileTheOwnShopIsOpen()
        {
            Store(1012, 5, 3);
            _session.Character.Occupation = OccupationState.KeepingShop;

            await Service().MoveAsync(_session, 3, 5, 4);

            Assert.AreEqual(5, At(3).Amount);
        }

        [TestMethod]
        public async Task JoiningAnotherFamilyClosesTheWarehouseOpenedForTheFirst()
        {
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_items.Create(1012, 10), _session.Character.CharacterId));
            JoinFamily(FamilyAuthority.Head, 21);
            _session.Character.Family.NotNull().FamilyId = FamilyId + 1;

            await Service().DepositAsync(_session, PocketType.Main, 0, 10, 0);

            Assert.AreEqual(0, _stored.Count);
        }

        [TestMethod]
        public async Task AMemberWithoutRightsCannotDeposit()
        {
            JoinFamily(FamilyAuthority.Member, 21);
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_items.Create(1012, 10), _session.Character.CharacterId));

            await Service().DepositAsync(_session, PocketType.Main, 0, 10, 0);

            Assert.AreEqual(Game18NConstString.NotQualifiedForWarehouse, LastInfo(_session));
            Assert.AreEqual(0, _stored.Count);
        }

        [TestMethod]
        public async Task AMemberAllowedToPutCannotTakeOut()
        {
            JoinFamily(FamilyAuthority.Member, 21, FamilyAuthorityType.PUT);
            Store(1012, 5, 3);

            await Service().WithdrawAsync(_session, 3, 5);

            Assert.AreEqual(Game18NConstString.NotQualifiedForWarehouse, LastInfo(_session));
            Assert.AreEqual(1, _stored.Count);
        }

        [TestMethod]
        public async Task ADepositMovedByAnotherMemberBeforeItIsReadBackStaysInTheWarehouseOnly()
        {
            Holds(1012, 10);
            _beforeTheDepositFails = () => _stored[0] = (_stored[0].Id, 5, _stored[0].ItemInstanceId);

            await DepositIgnoringFailureAsync(10, 2);

            Assert.AreEqual(0, _session.Character.Inventory.CountItem(1012));
            Assert.AreEqual(10, _instances[_stored.Single(s => s.Slot == 5).ItemInstanceId].Amount);
        }

        [TestMethod]
        public async Task ADepositTakenOutByAnotherMemberBeforeItIsReadBackIsNotGivenBack()
        {
            Holds(1012, 10);
            _beforeTheDepositFails = () =>
            {
                _instances.Remove(_stored[0].ItemInstanceId);
                _stored.RemoveAt(0);
            };

            await DepositIgnoringFailureAsync(10, 2);

            Assert.AreEqual(0, _session.Character.Inventory.CountItem(1012));
        }

        private void Holds(short vnum, short amount) =>
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_items.Create(vnum, amount), _session.Character.CharacterId));

        private async Task DepositIgnoringFailureAsync(short amount, short warehouseSlot)
        {
            try
            {
                await Service().DepositAsync(_session, PocketType.Main, 0, amount, warehouseSlot);
            }
            catch (TimeoutException)
            {
            }
        }

        [TestMethod]
        public async Task WithdrawingPartOfAStackLeavesTheRest()
        {
            Store(1012, 5, 3);

            await Service().WithdrawAsync(_session, 3, 2);

            Assert.AreEqual(3, At(3).Amount);
            Assert.AreEqual(2, _session.Character.Inventory.CountItem(1012));
            var name = _session.Character.Name;
            _log.Verify(s => s.AddAsync(FamilyId, FamilyLogType.WareHouseRemoved, name, (short)1012, (short)2), Times.Once);
            var withdrawn = World.RecordedActions().Single(r => r.Action.Type == PlayerActionType.WarehouseWithdrawn).Action;
            Assert.AreEqual((short)2, withdrawn.Amount);
            Assert.AreEqual(WarehouseType.FamilyWareHouse, withdrawn.Warehouse);
        }

        private void RemovedToday(int byThisMember, int byOthers)
        {
            var name = _session.Character.Name;
            _log.Setup(s => s.GetWarehouseRemovalsSinceAsync(FamilyId, It.IsAny<Instant>()))
                .ReturnsAsync(Enumerable.Repeat(name, byThisMember).Concat(Enumerable.Repeat("Other", byOthers))
                    .Select(s => new FamilyLogDto { FamilyId = FamilyId, FamilyLogType = FamilyLogType.WareHouseRemoved, FirstArgument = s })
                    .ToList());
        }

        [TestMethod]
        public async Task AMemberWhoTookOutAHundredItemsTodayIsRefused()
        {
            JoinFamily(FamilyAuthority.Member, 21, FamilyAuthorityType.ALL);
            Store(1012, 5, 3);
            RemovedToday(100, 0);

            await Service().WithdrawAsync(_session, 3, 5);

            Assert.AreEqual(Game18NConstString.FamilyWarehouseUsageDailyLimitReachedPerPlayer, LastInfo(_session));
            Assert.AreEqual(1, _stored.Count);
            Assert.AreEqual(0, World.RecordedActions().Count);
        }

        [TestMethod]
        public async Task AMemberStillTakesOutWhileOthersMadeTheRemovals()
        {
            JoinFamily(FamilyAuthority.Member, 21, FamilyAuthorityType.ALL);
            Store(1012, 5, 3);
            RemovedToday(99, 100);

            await Service().WithdrawAsync(_session, 3, 5);

            Assert.AreEqual(5, _session.Character.Inventory.CountItem(1012));
        }

        [TestMethod]
        public async Task AFamilyWithTwoHundredRemovalsTodayRefusesItsMembers()
        {
            JoinFamily(FamilyAuthority.Assistant, 21);
            Store(1012, 5, 3);
            RemovedToday(0, 200);

            await Service().WithdrawAsync(_session, 3, 5);

            Assert.AreEqual(Game18NConstString.FamilyWarehouseUsageDailyLimitReachedPerFamily, LastInfo(_session));
            Assert.AreEqual(1, _stored.Count);
        }

        [TestMethod]
        public async Task TheHeadTakesOutPastTheDailyLimits()
        {
            Store(1012, 5, 3);
            RemovedToday(100, 200);

            await Service().WithdrawAsync(_session, 3, 5);

            Assert.AreEqual(5, _session.Character.Inventory.CountItem(1012));
        }

        [TestMethod]
        public async Task TheDailyCountStartsAtTheLastFiveAm()
        {
            JoinFamily(FamilyAuthority.Member, 21, FamilyAuthorityType.ALL);
            Store(1012, 5, 3);
            RemovedToday(0, 0);
            var now = World.Clock.GetCurrentInstant();
            var zone = DateTimeZoneProviders.Tzdb.GetSystemDefault();

            await Service().WithdrawAsync(_session, 3, 5);

            _log.Verify(s => s.GetWarehouseRemovalsSinceAsync(FamilyId, It.Is<Instant>(since =>
                since <= now && since > now - Duration.FromDays(1)
                && since.InZone(zone).TimeOfDay == new LocalTime(5, 0))), Times.Once);
        }

        [TestMethod]
        public async Task WithdrawingAWholeStackFreesTheSlot()
        {
            Store(1012, 5, 3);

            await Service().WithdrawAsync(_session, 3, 5);

            Assert.AreEqual(0, _stored.Count);
            Assert.AreEqual(5, _session.Character.Inventory.CountItem(1012));
        }

        [TestMethod]
        public async Task AnUntradableItemCannotBeDeposited()
        {
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_items.Create(1013, 10), _session.Character.CharacterId));

            await Service().DepositAsync(_session, PocketType.Main, 0, 10, 0);

            Assert.AreEqual(0, _stored.Count);
            Assert.AreEqual(10, _session.Character.Inventory.CountItem(1013));
            _log.VerifyNoOtherCalls();
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.CannotPutInWarehouse },
                _session.LastPackets.OfType<MsgiPacket>().Single());
        }

        [TestMethod]
        public async Task AQuestItemStaysInTheBagAndTheWarehouseSaysWhy()
        {
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_items.Create(QuestItem, 1), _session.Character.CharacterId));

            await Service().DepositAsync(_session, PocketType.Main, 0, 1, 0);

            Assert.AreEqual(0, _stored.Count);
            Assert.AreEqual(1, _session.Character.Inventory.CountItem(QuestItem));
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.CannotStoreInWarehouse },
                _session.LastPackets.OfType<MsgiPacket>().Single());
        }

        [TestMethod]
        public async Task ABoundItemCannotBeDeposited()
        {
            var costume = _items.Create(2, 1);
            costume.BoundCharacterId = _session.Character.CharacterId;
            World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(costume, _session.Character.CharacterId));

            await Service().DepositAsync(_session, PocketType.Equipment, 0, 1, 0);

            Assert.AreEqual(0, _stored.Count);
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.CannotPutInWarehouse },
                _session.LastPackets.OfType<MsgiPacket>().Single());
        }

        [TestMethod]
        public async Task AStackAlreadyTakenFromAnotherSessionIsNotGivenTwice()
        {
            Store(1012, 5, 3);
            _takenElsewhere = true;

            await Service().WithdrawAsync(_session, 3, 5);

            Assert.AreEqual(0, _session.Character.Inventory.CountItem(1012));
        }

        [TestMethod]
        public async Task WithdrawingIntoAFullInventoryKeepsTheItemInTheWarehouse()
        {
            while (World.InventoryService.AddItemToPocket(_session.Character,
                       InventoryItemInstance.Create(_items.Create(1013, 999), _session.Character.CharacterId)) is { Count: > 0 })
            {
            }

            Store(1012, 5, 3);

            await Service().WithdrawAsync(_session, 3, 5);

            Assert.AreEqual(0, _session.Character.Inventory.CountItem(1012));
            Assert.AreEqual(5, At(3).Amount);
            Assert.AreEqual(Game18NConstString.NotEnoughSpace, _session.LastPackets.OfType<MsgiPacket>().Last().Message);
            _log.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task TheHistoryWindowsUpdateButtonResendsTheHistory()
        {
            _log.Setup(s => s.GetWarehouseHistoryAsync(FamilyId)).ReturnsAsync(new List<FamilyLogDto>
            {
                new()
                {
                    FamilyId = FamilyId,
                    FamilyLogType = FamilyLogType.WareHouseAdded,
                    FirstArgument = "Tester",
                    SecondArgument = "2072",
                    ThirdArgument = "1",
                    Timestamp = World.Clock.GetCurrentInstant()
                }
            });

            await Service().OpenHistoryAsync(_session);

            var entry = _session.LastPackets.OfType<FslogStcPacket>().Single().Entries?.Single();
            Assert.IsNotNull(entry);
            Assert.AreEqual(FamilyWarehouseLogType.Deposit, entry.Type);
            Assert.AreEqual(2072, entry.ItemVNum);
        }

        [TestMethod]
        public async Task MovingOntoAnotherItemSwapsThem()
        {
            Store(1012, 5, 3);
            Store(1, 1, 4);

            await Service().MoveAsync(_session, 3, 5, 4);

            Assert.AreEqual(1012, At(4).ItemVNum);
            Assert.AreEqual(1, At(3).ItemVNum);
        }

        [TestMethod]
        public async Task MovingPartOfAStackToAnEmptySlotSplitsIt()
        {
            Store(1012, 5, 3);

            await Service().MoveAsync(_session, 3, 2, 6);

            Assert.AreEqual(3, At(3).Amount);
            Assert.AreEqual(2, At(6).Amount);
        }
    }
}
