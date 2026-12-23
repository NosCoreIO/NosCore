//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.MapItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BushiKingDefenceService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.ClientPackets.Drops;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.MapItem
{
    [TestClass]
    public class BushiKingDropPickupHandlerTests
    {
        // Any item of the test data lies on the map; the raid's drop is told by the number the pick-up carries.
        private const short LyingItem = 1012;
        private const short RaidDrop = 5953;

        private TestWorld World;
        private ClientSession _session;
        private Mock<IBushiKingDefenceService> _raid;
        private MapItemComponentBundle _drop;
        private long _dropId;
        private MapInstanceType _mapType;
        private ISessionGroup _sessions;
        private readonly Mock<ISessionGroup> _room = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _raid = World.Freeze<Mock<IBushiKingDefenceService>>();
            _mapType = _session.Character.MapInstance.MapInstanceType;
            _sessions = _session.Character.MapInstance.Sessions;
            var item = World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(
                World.GenerateItemProvider().Create(LyingItem, 1), _session.Character.CharacterId)).NotNull().First().ItemInstance;
            _drop = World.Create<ItemDropService>().PutItem(_session, item, 1).NotNull();
            _dropId = _drop.VisualId;
            _session.Character.MapInstance.Sessions = _room.Object;
        }

        [TestCleanup]
        public void Cleanup()
        {
            _session.Character.MapInstance.MapInstanceType = _mapType;
            _session.Character.MapInstance.Sessions = _sessions;
        }

        [TestMethod]
        public async Task ARaidDropPickedUpInTheRaidGoesToTheRaid()
        {
            await new Spec("A soldier's drop picked up in the Bushi King Defence raid leaves the field and is handed to the raid")
                .Given(ThePlayerIsInTheRaid)
                .WhenAsync(PickingUpItem_Async, RaidDrop)
                .Then(TheDropShouldBeGoneFromTheMap)
                .And(TheRaidShouldBeTold_WasPickedUp, RaidDrop)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnythingElsePickedUpInTheRaidIsLeftToTheOtherHandlers()
        {
            await new Spec("An item that is not one of the raid's drops is not taken by the raid")
                .Given(ThePlayerIsInTheRaid)
                .WhenAsync(PickingUpItem_Async, LyingItem)
                .Then(TheDropShouldStayOnTheMap)
                .And(TheRaidShouldBeToldNothing)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARaidDropPickedUpElsewhereIsLeftToTheOtherHandlers()
        {
            await new Spec("The same item picked up outside the raid is not taken by the raid")
                .WhenAsync(PickingUpItem_Async, RaidDrop)
                .Then(TheDropShouldStayOnTheMap)
                .And(TheRaidShouldBeToldNothing)
                .ExecuteAsync();
        }

        private void ThePlayerIsInTheRaid() =>
            _session.Character.MapInstance.MapInstanceType = MapInstanceType.BushiKingDefenceInstance;

        private Task PickingUpItem_Async(short vNum) =>
            World.Create<BushiKingDropPickupHandler>().Handle(new MapItemPickedUpEvent(
                _session, _drop.VisualId, vNum, 1, _drop.ItemInstance,
                new GetPacket { PickerType = VisualType.Player, PickerId = _session.Character.CharacterId, VisualId = _drop.VisualId }));

        private void TheDropShouldBeGoneFromTheMap()
        {
            Assert.IsNull(_session.Character.MapInstance.TryGetMapItem(_dropId));
            PacketAssert.AreEqual(new ServerGetPacket
            {
                VisualType = VisualType.Player,
                VisualId = _session.Character.CharacterId,
                ItemId = _dropId,
            }, _room.Invocations.SelectMany(i => i.Arguments)
                .SelectMany(a => a is IEnumerable<IPacket> many ? many : a is IPacket one ? new[] { one } : [])
                .OfType<ServerGetPacket>().Single());
        }

        private void TheDropShouldStayOnTheMap() =>
            Assert.IsNotNull(_session.Character.MapInstance.TryGetMapItem(_dropId));

        private void TheRaidShouldBeTold_WasPickedUp(short vNum) => _raid.Verify(r => r.CollectAsync(_session, vNum), Times.Once);

        private void TheRaidShouldBeToldNothing() =>
            _raid.Verify(r => r.CollectAsync(It.IsAny<ClientSession>(), It.IsAny<short>()), Times.Never);
    }
}
