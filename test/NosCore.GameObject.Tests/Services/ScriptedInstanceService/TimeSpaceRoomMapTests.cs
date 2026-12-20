//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Map;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.TimeSpaces;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ScriptedInstanceService
{
    [TestClass]
    public class TimeSpaceRoomMapTests
    {
        private TestWorld World;
        private ClientSession _session;
        private ClientSession _partner;
        private ScriptedInstanceRun _run;
        private ScriptedInstanceDefinition? _definition;
        private readonly Dictionary<int, MapInstance> _rooms = [];
        private readonly Dictionary<int, Mock<ISessionGroup>> _roomSessions = [];

        private sealed class Script : InstanceScript
        {
            public Script(ScriptedInstanceDefinition definition) => Definition = definition;

            public override void OnFirstEnter(IInstanceRun run) => run.StartClock(TimeSpan.FromSeconds(60));
        }

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _partner = await World.CreateSessionAsync();
        }

        [TestMethod]
        public async Task TheMapIsAsLargeAsTheGridOfRooms()
        {
            await new Spec("The map window opens as wide and as tall as the grid the rooms are drawn on")
                .Given(AThreeRoomTimeSpaceAt_, "0.8 4.9 2.10")
                .WhenAsync(ThePlayerEntersRoom_, 1)
                .Then(TheMapShouldOpen_Wide_Tall, (short)5, (short)11)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheFirstRoomShowsEveryRoomAndOpensTheMap()
        {
            await new Spec("Entering a time-space shows every room, the one entered as found, marks the player there and opens the map")
                .Given(AThreeRoomTimeSpace)
                .WhenAsync(ThePlayerEntersRoom_, 1)
                .Then(ThePlayerShouldBeShownRooms_, "3.11.0 3.10.1 3.9.1")
                .And(ThePlayerShouldBeMarkedAt_, 3, 11)
                .And(TheMapShouldOpen_Times, 1)
                .And(TheMapShouldCarryTimeSpace_, (short)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFoundRoomIsFilledInForTheWholeRun()
        {
            await new Spec("Walking into a room nobody had found fills it in for the run and moves the marker, without reopening the map")
                .Given(AThreeRoomTimeSpace)
                .AndAsync(ThePlayerEntersRoom_, 1)
                .WhenAsync(ThePlayerEntersRoom_, 2)
                .Then(TheRunShouldBeShownRooms_, "3.10.0")
                .And(ThePlayerShouldBeMarkedAt_, 3, 10)
                .And(TheMapShouldOpen_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GoingBackToAFoundRoomOnlyMovesTheMarker()
        {
            await new Spec("Walking back into a room already found only moves the marker")
                .Given(AThreeRoomTimeSpace)
                .AndAsync(ThePlayerEntersRoom_, 1)
                .AndAsync(ThePlayerEntersRoom_, 2)
                .WhenAsync(ThePlayerEntersRoom_, 1)
                .Then(ThePlayerShouldBeShownRooms_, "")
                .And(TheRunShouldBeShownRooms_, "")
                .And(ThePlayerShouldBeMarkedAt_, 3, 11)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APartnerArrivingLaterSeesWhatTheRunFound()
        {
            await new Spec("A party member entering after rooms were found sees those rooms as found and gets the map opened")
                .Given(AThreeRoomTimeSpace)
                .AndAsync(ThePlayerEntersRoom_, 1)
                .AndAsync(ThePlayerEntersRoom_, 2)
                .WhenAsync(ThePartnerEntersRoom_, 1)
                .Then(ThePartnerShouldBeShownRooms_, "3.11.0 3.10.0 3.9.1")
                .And(TheMapShouldOpenForThePartner)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OutsideARunTheMarkerIsCleared()
        {
            await new Spec("Entering a map that belongs to no run clears the room marker")
                .WhenAsync(ThePlayerEntersAnOrdinaryMap)
                .Then(ThePlayerShouldBeMarkedAt_, 0, -1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnInstantCombatClearsTheMarker()
        {
            await new Spec("Entering an Instant Combat clears the room marker and draws no room map")
                .Given(ARunWithoutARoomMapMarking_, RoomMarker.Cleared)
                .WhenAsync(ThePlayerEntersRoom_, 2)
                .Then(ThePlayerShouldBeMarkedAt_, 0, -1)
                .And(ThePlayerShouldBeShownRooms_, "")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARaidMarksTheRoomWithoutAMap()
        {
            await new Spec("Entering a raid room marks that room and draws no room map")
                .Given(ARunWithoutARoomMapMarking_, RoomMarker.Room)
                .WhenAsync(ThePlayerEntersRoom_, 2)
                .Then(ThePlayerShouldBeMarkedAt_, 3, 10)
                .And(ThePlayerShouldBeShownRooms_, "")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OtherRunsLeaveTheMarkerAlone()
        {
            await new Spec("Entering a room of a run that neither draws nor marks rooms sends no marker")
                .Given(ARunWithoutARoomMapMarking_, RoomMarker.Unchanged)
                .WhenAsync(ThePlayerEntersRoom_, 2)
                .Then(ThePlayerShouldNotBeMarked)
                .ExecuteAsync();
        }

        private void ARunWithoutARoomMapMarking_(RoomMarker marker)
        {
            AThreeRoomTimeSpace();
            var host = new Mock<IInstanceRunHost>();
            host.SetupGet(h => h.RoomMarker).Returns(marker);
            var script = new Script(_definition.NotNull());
            _run = new ScriptedInstanceRun(
                host.Object,
                script, _rooms, new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog([]),
                new RandomProvider(), World.Clock, World.SessionRegistry, World.Create<AggroService>(),
                World.Create<GameObject.Services.MapItemGenerationService.ItemThrowService>(), NullLogger.Instance,
                World.LogLanguageLocalizer, World.GameLanguageLocalizer, TimeSpan.FromSeconds(30), World.ScriptVerbs);
        }

        private void ThePlayerShouldNotBeMarked() => Assert.IsFalse(_session.LastPackets.OfType<RsfpPacket>().Any());

        private void AThreeRoomTimeSpace() => AThreeRoomTimeSpaceAt_("3.11 3.10 3.9");

        private void AThreeRoomTimeSpaceAt_(string cells)
        {
            var at = cells.Split(' ').Select(c => c.Split('.').Select(byte.Parse).ToArray()).ToArray();
            var definition = InstanceDefinitionBuilder.Named(1, "timespace", "timespace").WithLives(1)
                .WithRoom(2004, out var first, at[0][0], at[0][1])
                .WithRoom(2004, out var second, at[1][0], at[1][1])
                .WithRoom(2004, out var third, at[2][0], at[2][1])
                .Build();
            foreach (var key in new[] { first, second, third })
            {
                var room = World.MapInstanceGeneratorService.CreateMapInstance(
                    new GameObject.Map.Map
                    {
                        MapId = 2004,
                        NameI18NKey = "instanceRoom",
                        Data = [4, 0, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]
                    }, Guid.NewGuid(), false, MapInstanceType.TimeSpaceInstance);
                _roomSessions[key] = new Mock<ISessionGroup>();
                room.Sessions = _roomSessions[key].Object;
                _rooms[key] = room;
            }

            _definition = definition;
            var script = new Script(definition);
            _run = new ScriptedInstanceRun(
                World.CreateTimeSpaceRunHost(new GameObject.Services.ScriptedInstanceService.ScriptedInstance { ScriptedInstanceId = 1, MapId = 1, Logic = script }),
                script, _rooms, new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog([]),
                new RandomProvider(), World.Clock, World.SessionRegistry, World.Create<AggroService>(),
                World.Create<GameObject.Services.MapItemGenerationService.ItemThrowService>(), NullLogger.Instance,
                World.LogLanguageLocalizer, World.GameLanguageLocalizer, TimeSpan.FromSeconds(30), World.ScriptVerbs);
        }

        private Task ThePlayerEntersRoom_(int room) => Enter(_session, room);

        private Task ThePartnerEntersRoom_(int room) => Enter(_partner, room);

        private async Task Enter(ClientSession session, int room)
        {
            _session.LastPackets.Clear();
            _partner.LastPackets.Clear();
            foreach (var group in _roomSessions.Values)
            {
                group.Invocations.Clear();
            }
            session.Character.MapInstance = _rooms[room];
            await _run.EnteredAsync(session, _rooms[room].MapInstanceId);
        }

        private Task ThePlayerEntersAnOrdinaryMap()
        {
            World.Freeze<Mock<IScriptedInstanceService>>()
                .Setup(s => s.GetRun(It.IsAny<Guid>())).Returns((ScriptedInstanceRun?)null);
            return World.Create<RoomMapExitHandler>()
                .Handle(new MapInstanceEnteredEvent(_session, _session.Character.MapInstance, World.GetBaseMap(1)));
        }

        // "x.y.status" per room, in the order the rooms should arrive.
        private static void RoomsShouldBe(string expected, IEnumerable<IPacket?> packets)
        {
            var wanted = expected.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(room => room.Split('.').Select(int.Parse).ToArray())
                .Select(v => new RsfnPacket { MapIndexX = v[0], MapIndexY = v[1], IsUnvisited = v[2] == 1 })
                .ToList();
            var sent = packets.OfType<RsfnPacket>().ToList();
            Assert.AreEqual(wanted.Count, sent.Count);
            foreach (var (room, actual) in wanted.Zip(sent))
            {
                PacketAssert.AreEqual(room, actual);
            }
        }

        private void ThePlayerShouldBeShownRooms_(string rooms) => RoomsShouldBe(rooms, _session.LastPackets);

        private void ThePartnerShouldBeShownRooms_(string rooms) => RoomsShouldBe(rooms, _partner.LastPackets);

        private void TheRunShouldBeShownRooms_(string rooms) =>
            RoomsShouldBe(rooms, _roomSessions[1].Invocations.SelectMany(call => call.Arguments.OfType<IPacket[]>()).SelectMany(p => p));

        private void ThePlayerShouldBeMarkedAt_(int x, int y) =>
            PacketAssert.AreEqual(new RsfpPacket { MapX = x, MapY = y }, _session.LastPackets.OfType<RsfpPacket>().Single());

        private void TheMapShouldOpen_Times(int times) =>
            Assert.AreEqual(times, _session.LastPackets.OfType<RsfmPacket>().Count(p => p.Type == RsfmPacketType.Open));

        private void TheMapShouldCarryTimeSpace_(short timeSpaceId) =>
            PacketAssert.AreEqual(new RsfmPacket { TimeSpaceId = timeSpaceId, Type = RsfmPacketType.Open },
                _session.LastPackets.OfType<RsfmPacket>().Single());

        private void TheMapShouldOpen_Wide_Tall(short width, short height) =>
            PacketAssert.AreEqual(new RsfmPacket { TimeSpaceId = 1, Type = RsfmPacketType.Open, Width = width, Height = height },
                _session.LastPackets.OfType<RsfmPacket>().Single());

        private void TheMapShouldOpenForThePartner() =>
            Assert.AreEqual(1, _partner.LastPackets.OfType<RsfmPacket>().Count(p => p.Type == RsfmPacketType.Open));
    }
}
