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
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Dao;
using NosCore.Packets.Enumerations;
using NosCore.Data.StaticEntities;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.MinilandService
{
    [TestClass]
    public class MinilandObjectTests
    {
        private TestWorld World;
        private GameObject.Services.MinilandService.MinilandService _service;
        private ClientSession _session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            await World.SeedMinilandEntrancesAsync();
            _service = World.CreateMinilandService();
        }

        private static InventoryItemInstance MinilandItem(long characterId, ItemType type = ItemType.Garden, byte subType = 0,
            short effectValue = 0, bool warehouse = false, int points = 0)
        {
            var item = InventoryItemInstance.Create(new ItemInstance(new Item
            {
                VNum = 3000,
                Type = NoscorePocketType.Miniland,
                ItemType = type,
                ItemSubType = subType,
                EffectValue = effectValue,
                Width = 2,
                Height = 3,
                IsWarehouse = warehouse,
                MinilandObjectPoint = points,
            }), characterId);
            item.Slot = 4;
            item.Type = NoscorePocketType.Miniland;
            return item;
        }

        private Task<Miniland> OpenedAsync() => _service.InitializeAsync(_session.Character, World.MapInstanceGeneratorService);

        private GameObject.Services.MapInstanceGenerationService.MapInstance TheMiniland(Miniland miniland) =>
            World.MapInstanceAccessorService.GetMapInstance(miniland.MapInstanceId).NotNull();

        [TestMethod]
        public async Task AFirstVisitCreatesTheMinilandRow()
        {
            var miniland = await OpenedAsync();

            var ownerId = _session.Character.CharacterId;
            var row = await World.MinilandDao.FirstOrDefaultAsync(s => s.OwnerId == ownerId);
            Assert.IsNotNull(row);
            Assert.AreEqual(MinilandState.Open, row.State);
            Assert.AreEqual(3800, row.WelcomeMusicInfo);
            Assert.AreEqual(_session.Character.Name, miniland.CharacterName);
        }

        [TestMethod]
        public async Task OpeningTheMinilandAgainKeepsTheSameMap()
        {
            var first = await OpenedAsync();
            var second = await OpenedAsync();

            Assert.AreEqual(first.MapInstanceId, second.MapInstanceId);
        }

        [TestMethod]
        public async Task AMinilandIsFoundByItsMap()
        {
            var miniland = await OpenedAsync();

            Assert.AreSame(miniland, _service.GetMinilandFromMapInstanceId(miniland.MapInstanceId));
            Assert.IsNull(_service.GetMinilandFromMapInstanceId(Guid.NewGuid()));
        }

        [TestMethod]
        public void APlayerWithoutAMinilandHasNoPortals()
        {
            Assert.AreEqual(0, _service.GetMinilandPortals(_session.Character.CharacterId).Count);
        }

        [TestMethod]
        public async Task APlacedObjectTakesItsItemsLookAndSize()
        {
            var miniland = await OpenedAsync();
            var item = MinilandItem(_session.Character.CharacterId, effectValue: 77, warehouse: true);

            _service.AddMinilandObject(new MapDesignObject { MapX = 5, MapY = 6 }, _session.Character.CharacterId, item);

            var placed = TheMiniland(miniland).MapDesignObjects[item.Id];
            Assert.AreEqual((short)77, placed.Effect);
            Assert.AreEqual((byte)2, placed.Width);
            Assert.AreEqual((byte)3, placed.Height);
            Assert.IsTrue(placed.IsWarehouse);
            Assert.AreEqual(item.Slot, placed.Slot);
            Assert.AreEqual((short)5, placed.MapX);
        }

        [TestMethod]
        [DataRow((byte)0, (short)24, (short)7)]
        [DataRow((byte)1, (short)21, (short)4)]
        [DataRow((byte)2, (short)31, (short)3)]
        public async Task AHouseStandsOnItsOwnPlot(byte subType, short x, short y)
        {
            var miniland = await OpenedAsync();
            var house = MinilandItem(_session.Character.CharacterId, ItemType.House, subType);

            _service.AddMinilandObject(new MapDesignObject { MapX = 1, MapY = 1 }, _session.Character.CharacterId, house);

            var placed = TheMiniland(miniland).MapDesignObjects[house.Id];
            Assert.AreEqual(x, placed.MapX);
            Assert.AreEqual(y, placed.MapY);
        }

        [TestMethod]
        public async Task AHouseLetsMoreVisitorsInWhileItStands()
        {
            var miniland = await OpenedAsync();
            var house = MinilandItem(_session.Character.CharacterId, ItemType.House, points: 25);

            _service.AddMinilandObject(new MapDesignObject(), _session.Character.CharacterId, house);
            Assert.AreEqual((byte)25, miniland.MaxVisitors);

            await _service.RemoveMinilandObjectAsync(_session.Character.CharacterId, house);
            Assert.AreEqual(Miniland.DefaultMaxVisitors, miniland.MaxVisitors);
        }

        [TestMethod]
        [DataRow(ItemType.House, true)]
        [DataRow(ItemType.Garden, false)]
        public async Task OnlyAHouseLetsMoreVisitorsIn(ItemType type, bool warehouse)
        {
            var miniland = await OpenedAsync();
            var item = MinilandItem(_session.Character.CharacterId, type, warehouse: warehouse, points: 50);

            _service.AddMinilandObject(new MapDesignObject(), _session.Character.CharacterId, item);

            Assert.AreEqual(Miniland.DefaultMaxVisitors, miniland.MaxVisitors);
        }

        [TestMethod]
        public void NothingIsPlacedWithoutAMiniland()
        {
            _service.AddMinilandObject(new MapDesignObject(), _session.Character.CharacterId, MinilandItem(_session.Character.CharacterId));

            Assert.IsNull(_service.GetMinilandFromMapInstanceId(Guid.Empty));
        }

        [TestMethod]
        public async Task APickedUpObjectLeavesTheMinilandOnce()
        {
            var miniland = await OpenedAsync();
            var item = MinilandItem(_session.Character.CharacterId);
            _service.AddMinilandObject(new MapDesignObject(), _session.Character.CharacterId, item);

            Assert.IsNotNull(await _service.RemoveMinilandObjectAsync(_session.Character.CharacterId, item));
            Assert.IsNull(await _service.RemoveMinilandObjectAsync(_session.Character.CharacterId, item));
            Assert.IsFalse(TheMiniland(miniland).MapDesignObjects.ContainsKey(item.Id));
        }

        [TestMethod]
        public async Task PickingUpWithoutAMinilandReturnsNothing()
        {
            Assert.IsNull(await _service.RemoveMinilandObjectAsync(_session.Character.CharacterId, MinilandItem(_session.Character.CharacterId)));
        }

        [TestMethod]
        public async Task ClosingTheMinilandSavesWhereEachObjectStands()
        {
            await OpenedAsync();
            var item = MinilandItem(_session.Character.CharacterId);
            var placed = new MapDesignObject { MinilandObjectId = Guid.NewGuid(), MapX = 12, MapY = 13 };
            _service.AddMinilandObject(placed, _session.Character.CharacterId, item);

            await _service.DeleteMinilandAsync(_session.Character.CharacterId);

            var saved = await World.MinilandObjectDao.FirstOrDefaultAsync(s => s.MinilandObjectId == placed.MinilandObjectId);
            Assert.IsNotNull(saved);
            Assert.AreEqual((short)12, saved.MapX);
            Assert.AreEqual((short)13, saved.MapY);
        }

        [TestMethod]
        public async Task OpeningTheMinilandPutsBackTheSavedObjects()
        {
            var item = MinilandItem(_session.Character.CharacterId);
            _session.Character.Inventory[item.ItemInstanceId] = item;
            await World.MinilandObjectDao.TryInsertOrUpdateAsync(new MinilandObjectDto
            {
                MinilandObjectId = Guid.NewGuid(),
                InventoryItemInstanceId = item.Id,
                MapX = 8,
                MapY = 9,
            }).OrThrowAsync();

            var miniland = await OpenedAsync();

            var placed = TheMiniland(miniland).MapDesignObjects[item.Id];
            Assert.AreEqual((short)8, placed.MapX);
            Assert.AreEqual((short)9, placed.MapY);
        }
    }
}
