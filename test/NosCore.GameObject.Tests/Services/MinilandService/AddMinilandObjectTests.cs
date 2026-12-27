//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Map;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Miniland;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.MinilandService
{
    [TestClass]
    public class AddMinilandObjectTests
    {
        private TestWorld World;
        private MinilandObjectService _minilandObjects;
        private ClientSession _session;
        private IMinilandService _minilandProvider;
        private InventoryItemInstance _minilandObject;
        private ItemGenerationService _itemProvider;

        private List<ItemDto> MinilandItems => new()
        {
            new Item { Type = NoscorePocketType.Miniland, VNum = 3000, ItemType = ItemType.Minigame, MinilandObjectPoint = 100 },
            new Item { Type = NoscorePocketType.Miniland, VNum = 3112, ItemType = ItemType.House, ItemSubType = 2, IsWarehouse = true, ItemValidTime = 3600 },
            new Item { Type = NoscorePocketType.Miniland, VNum = 3001, ItemType = ItemType.House },
            new Item { Type = NoscorePocketType.Miniland, VNum = 3002, ItemType = ItemType.House, ItemSubType = 1 },
            new Item { Type = NoscorePocketType.Miniland, VNum = 3070, ItemType = ItemType.Garden },
            new Item { Type = NoscorePocketType.Miniland, VNum = 3113, ItemType = ItemType.Terrace }
        };

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _minilandProvider = await World.OpenMinilandAsync(_session);
            _minilandObjects = World.Create<MinilandObjectService>();
            _itemProvider = World.CreateItemGenerator(MinilandItems);
        }

        [TestMethod]
        public async Task AddObjectWithoutItemShouldFail()
        {
            await new Spec("Add object without item should fail")
                .Given(MinilandIsLocked)
                .WhenAsync(AddingNonExistentObject)
                .Then(NoObjectShouldBeAdded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AddObjectWhenMinilandNotLockedShouldFail()
        {
            await new Spec("Add object when miniland not locked should fail")
                .Given(MinilandObjectExists)
                .And(MinilandIsOpen)
                .WhenAsync(AddingMinilandObject)
                .Then(ShouldReceiveInstallationOnlyLockModeMessage)
                .And(NoObjectShouldBeAdded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AddObjectWhenLockedShouldSucceed()
        {
            await new Spec("Add object when locked should succeed")
                .Given(MinilandObjectExists)
                .And(MinilandIsLocked)
                .WhenAsync(AddingMinilandObject)
                .Then(ObjectShouldBeAdded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnObjectIsOnlyPlacedFromTheOwnersMiniland()
        {
            MinilandObjectExists();
            MinilandIsLocked();
            _session.Character.MapInstance = World.GetBaseMap(1);

            await AddingMinilandObject();

            Assert.IsFalse(_minilandProvider.IsInstalled(_session.Character.CharacterId, _minilandObject));
        }

        [TestMethod]
        public async Task PlacingAnObjectShowsTheMinigamePointsLeft()
        {
            MinilandObjectExists();
            MinilandIsLocked();
            _minilandProvider.GetMiniland(_session.Character.CharacterId).MinilandPoint = 1500;

            await AddingMinilandObject();

            var points = _session.LastPackets.OfType<NosCore.Packets.ServerPackets.Miniland.MinilandPointPacket>().Single();
            Assert.AreEqual(1500, points.MinilandPoint);
        }

        [TestMethod]
        public async Task ATimedWarehousesTimeStartsWhenItIsFirstBuilt()
        {
            MinilandObjectExists_(3112);
            MinilandIsLocked();
            Assert.IsNull(_minilandObject.ItemInstance.ItemDeleteTime);
            var end = World.Clock.GetCurrentInstant().Plus(NodaTime.Duration.FromHours(1));

            await AddingMinilandObject();
            Assert.AreEqual(end, _minilandObject.ItemInstance.ItemDeleteTime);

            World.Clock.AdvanceMinutes(10);
            await _minilandObjects.RemoveAsync(_session, 0);
            await AddingMinilandObject();
            Assert.AreEqual(end, _minilandObject.ItemInstance.ItemDeleteTime);
        }

        [TestMethod]
        public async Task AddDuplicateObjectShouldFail()
        {
            await new Spec("Add duplicate object should fail")
                .Given(MinilandObjectExists)
                .And(MinilandIsLocked)
                .And(ObjectAlreadyPlaced)
                .WhenAsync(AddingMinilandObject)
                .Then(ShouldReceiveAlreadyHaveObjectMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow((short)3002)]
        [DataRow((short)3112)]
        public async Task ATerraceItemNeedsTheMainHouse(short otherBuilding)
        {
            MinilandIsLocked();
            await PlacingAsync(otherBuilding);
            _session.LastPackets.Clear();

            await PlacingAsync(3070, 1);

            Assert.IsNull(Installed(_minilandObject));
            Assert.AreEqual(Game18NConstString.MustBuildHouseFirst, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task ATerraceItemIsPlacedOnceTheMainHouseStands()
        {
            MinilandIsLocked();
            await PlacingAsync(3001);

            await PlacingAsync(3070, 1);

            Assert.IsNotNull(Installed(_minilandObject));
        }

        [TestMethod]
        public async Task AGardenItemNeedsNoHouse()
        {
            MinilandIsLocked();

            await PlacingAsync(3113);

            Assert.IsNotNull(Installed(_minilandObject));
        }

        [TestMethod]
        [DataRow((short)3001, false)]
        [DataRow((short)3002, true)]
        public async Task AHouseTakesThePlaceOfTheOneOfItsKind(short standing, bool stays)
        {
            MinilandIsLocked();
            await PlacingAsync(standing);
            var first = _minilandObject;

            await PlacingAsync(3001, 1);

            Assert.IsNotNull(Installed(_minilandObject));
            Assert.AreEqual(stays, Installed(first) != null);
        }

        private MapDesignObject? Installed(InventoryItemInstance item) =>
            _minilandProvider.GetInstalledObjects(_session.Character.CharacterId).GetValueOrDefault(item.Id);

        private async Task PlacingAsync(short vnum, short slot = 0)
        {
            MinilandObjectExists_(vnum, slot);
            await _minilandObjects.AddAsync(_session, slot, 26, 12);
        }

        private void MinilandIsLocked()
        {
            var miniland = _minilandProvider.GetMiniland(_session.Character.CharacterId);
            miniland.State = MinilandState.Lock;
        }

        private void MinilandIsOpen()
        {
            var miniland = _minilandProvider.GetMiniland(_session.Character.CharacterId);
            miniland.State = MinilandState.Open;
        }

        private void MinilandObjectExists() => MinilandObjectExists_(3000);

        private void MinilandObjectExists_(short vnum, short slot = 0)
        {
            var item = _itemProvider.Create(vnum, 1);
            _minilandObject = InventoryItemInstance.Create(item, _session.Character.CharacterId);
            _minilandObject.Type = NoscorePocketType.Miniland;
            _minilandObject.Slot = slot;
            _session.Character.Inventory[_minilandObject.Id] = _minilandObject;
        }

        private void ObjectAlreadyPlaced()
        {
            var mapObject = new MapDesignObject
            {
                MinilandObjectId = Guid.NewGuid(),
                MapX = 5,
                MapY = 5
            };
            _minilandProvider.AddMinilandObject(mapObject, _session.Character.CharacterId, _minilandObject);
        }

        private async Task AddingNonExistentObject()
        {
            var addobjPacket = new AddobjPacket
            {
                Slot = 99,
                PositionX = 5,
                PositionY = 5
            };
            await _minilandObjects.AddAsync(_session, addobjPacket.Slot, addobjPacket.PositionX, addobjPacket.PositionY);
        }

        private async Task AddingMinilandObject()
        {
            var addobjPacket = new AddobjPacket
            {
                Slot = 0,
                PositionX = 5,
                PositionY = 5
            };
            await _minilandObjects.AddAsync(_session, addobjPacket.Slot, addobjPacket.PositionX, addobjPacket.PositionY);
        }

        private void NoObjectShouldBeAdded()
        {
            Assert.AreEqual(0, _session.Character.MapInstance.MapDesignObjects.Count);
        }

        private void ObjectShouldBeAdded()
        {
            Assert.AreEqual(1, _session.Character.MapInstance.MapDesignObjects.Count);
        }

        private void ShouldReceiveInstallationOnlyLockModeMessage()
        {
            var lastPacket = (MsgiPacket?)_session.LastPackets.FirstOrDefault(s => s is MsgiPacket);
            Assert.AreEqual(Game18NConstString.InstallationOnlyLockMode, lastPacket?.Message);
        }

        private void ShouldReceiveAlreadyHaveObjectMessage()
        {
            var lastPacket = (MsgiPacket?)_session.LastPackets.FirstOrDefault(s => s is MsgiPacket);
            Assert.AreEqual(Game18NConstString.YouAlreadyHaveThisMinilandObject, lastPacket?.Message);
        }
    }
}
