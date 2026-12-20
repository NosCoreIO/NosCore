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
    public class RemoveMinilandObjectTests
    {
        private TestWorld World;
        private MinilandObjectService _minilandObjects;
        private ClientSession _session;
        private IMinilandService _minilandProvider;
        private InventoryItemInstance _minilandObject;
        private ItemGenerationService _itemProvider;

        private List<ItemDto> MinilandItems => new()
        {
            new Item { Type = NoscorePocketType.Miniland, VNum = 3000, ItemType = ItemType.Minigame, MinilandObjectPoint = 100 }
        };

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            await World.MinilandDao.TryInsertOrUpdateAsync(new MinilandDto()
            {
                OwnerId = _session.Character.CharacterId,
            }).OrThrowAsync();
            await World.SeedMinilandEntrancesAsync();
            _minilandProvider = new NosCore.GameObject.Services.MinilandService.MinilandService(World.MapInstanceAccessorService,
                World.FriendHub.Object,
                new List<MapDto> {new NosCore.GameObject.Map.Map
                {
                    MapId = 20001,
                    NameI18NKey = "miniland",
                    Data = new byte[] {}
                }},
                World.MinilandDao,
                World.MinilandObjectDao, World.PortalDao, World.Create<MinilandRegistry>());
            await _minilandProvider.InitializeAsync(_session.Character, World.MapInstanceGeneratorService);
            var miniland = _minilandProvider.GetMiniland(_session.Character.CharacterId);
            var mapInstance = World.GetMap(miniland.MapInstanceId);
            _session.Character.MapInstance = mapInstance;
            _minilandObjects = new MinilandObjectService(_minilandProvider, new Mock<NosCore.GameObject.Services.WarehouseService.IPersonalWarehouseService>().Object, new Mock<IMinigameRewardService>().Object);
            _itemProvider = World.CreateItemGenerator(MinilandItems);
        }

        [TestMethod]
        public async Task RemoveObjectWithoutItemShouldFail()
        {
            await new Spec("Remove object without item should fail")
                .Given(MinilandIsLocked)
                .WhenAsync(RemovingNonExistentObject)
                .Then(NothingShouldChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RemoveObjectWhenMinilandNotLockedShouldFail()
        {
            await new Spec("Remove object when miniland not locked should fail")
                .Given(MinilandObjectExistsAndPlaced)
                .And(MinilandIsOpen)
                .WhenAsync(RemovingMinilandObject)
                .Then(ShouldReceiveRemoveOnlyLockModeMessage)
                .And(ObjectShouldStillExist)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RemoveObjectWhenLockedShouldSucceed()
        {
            await new Spec("Remove object when locked should succeed")
                .Given(MinilandObjectExistsAndPlaced)
                .And(MinilandIsLocked)
                .WhenAsync(RemovingMinilandObject)
                .Then(ObjectShouldBeRemoved)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMinigameHoldingGiftBoxesStays()
        {
            await new Spec("A minigame still holding gift boxes cannot be taken away")
                .Given(MinilandObjectExistsAndPlaced)
                .And(TheMinigameHoldsAGiftBox)
                .And(MinilandIsLocked)
                .WhenAsync(RemovingMinilandObject)
                .Then(ShouldReceiveEarningsMessage)
                .And(ObjectShouldStillExist)
                .ExecuteAsync();
        }

        private void TheMinigameHoldsAGiftBox() =>
            _session.Character.MapInstance.MapDesignObjects[_minilandObject.Id].AddBox(2);

        private void ShouldReceiveEarningsMessage() =>
            Assert.AreEqual(Game18NConstString.CannotDeleteMinigameWithEarnings,
                _session.LastPackets.OfType<MsgiPacket>().Single().Message);

        [TestMethod]
        public async Task AnObjectTakenAwayIsNoLongerStored()
        {
            await new Spec("An object taken away does not come back with the next visit")
                .Given(MinilandObjectExistsAndPlaced)
                .AndAsync(ThePlacedObjectIsStored)
                .And(MinilandIsLocked)
                .WhenAsync(RemovingMinilandObject)
                .Then(NoPlacedObjectShouldBeStored)
                .ExecuteAsync();
        }

        private async Task ThePlacedObjectIsStored() =>
            await World.MinilandObjectDao.TryInsertOrUpdateAsync(
                _session.Character.MapInstance.MapDesignObjects[_minilandObject.Id]).OrThrowAsync();

        private void NoPlacedObjectShouldBeStored() =>
            Assert.IsFalse(World.MinilandObjectDao.LoadAll().Any());

        [TestMethod]
        public async Task RemoveNonPlacedObjectShouldFail()
        {
            await new Spec("Remove non placed object should fail")
                .Given(MinilandObjectExistsButNotPlaced)
                .And(MinilandIsLocked)
                .WhenAsync(RemovingMinilandObject)
                .Then(NothingShouldChange)
                .ExecuteAsync();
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

        private void MinilandObjectExistsAndPlaced()
        {
            var item = _itemProvider.Create(3000, 1);
            _minilandObject = InventoryItemInstance.Create(item, _session.Character.CharacterId);
            _minilandObject.Type = NoscorePocketType.Miniland;
            _minilandObject.Slot = 0;
            _session.Character.Inventory[_minilandObject.Id] = _minilandObject;

            var mapObject = new MapDesignObject
            {
                MinilandObjectId = Guid.NewGuid(),
                MapX = 5,
                MapY = 5
            };
            _minilandProvider.AddMinilandObject(mapObject, _session.Character.CharacterId, _minilandObject);
        }

        private void MinilandObjectExistsButNotPlaced()
        {
            var item = _itemProvider.Create(3000, 1);
            _minilandObject = InventoryItemInstance.Create(item, _session.Character.CharacterId);
            _minilandObject.Type = NoscorePocketType.Miniland;
            _minilandObject.Slot = 0;
            _session.Character.Inventory[_minilandObject.Id] = _minilandObject;
        }

        private async Task RemovingNonExistentObject()
        {
            var rmvobjPacket = new RmvobjPacket
            {
                Slot = 99
            };
            await _minilandObjects.RemoveAsync(_session, rmvobjPacket.Slot);
        }

        private async Task RemovingMinilandObject()
        {
            var rmvobjPacket = new RmvobjPacket
            {
                Slot = 0
            };
            await _minilandObjects.RemoveAsync(_session, rmvobjPacket.Slot);
        }

        private void NothingShouldChange()
        {
            var msgiPacket = _session.LastPackets.FirstOrDefault(s => s is MsgiPacket);
            Assert.IsNull(msgiPacket);
        }

        private void ObjectShouldStillExist()
        {
            Assert.AreEqual(1, _session.Character.MapInstance.MapDesignObjects.Count);
        }

        private void ObjectShouldBeRemoved()
        {
            Assert.AreEqual(0, _session.Character.MapInstance.MapDesignObjects.Count);
        }

        private void ShouldReceiveRemoveOnlyLockModeMessage()
        {
            var lastPacket = (MsgiPacket?)_session.LastPackets.FirstOrDefault(s => s is MsgiPacket);
            Assert.AreEqual(Game18NConstString.RemoveOnlyLockMode, lastPacket?.Message);
        }
    }
}
