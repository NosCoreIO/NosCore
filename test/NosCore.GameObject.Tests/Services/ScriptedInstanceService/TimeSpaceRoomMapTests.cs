//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Arch.Core;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Components;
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
        private const short Grunt = 58;

        private TestWorld World;
        private ClientSession _session;
        private ClientSession _partner;
        private ScriptedInstanceRun _run;
        private ScriptedInstanceDefinition? _definition;
        private Script? _script;
        private readonly Dictionary<int, MapInstance> _rooms = [];
        private readonly Dictionary<int, Mock<ISessionGroup>> _roomSessions = [];

        private sealed class Script : InstanceScript
        {
            public int? ClearSummonsIn { get; set; }

            public Script(ScriptedInstanceDefinition definition) => Definition = definition;

            public override void OnFirstEnter(IInstanceRun run) => run.StartClock(TimeSpan.FromSeconds(60));

            public override void OnRoomEntered(IInstanceRun run, int room)
            {
                if (room == 2)
                {
                    run.Summon(room, new MonsterSpawn(Grunt, new Spot(1, 1)));
                }
            }

            public override void OnRoomCleared(IInstanceRun run, int room)
            {
                if (ClearSummonsIn is { } summonsIn)
                {
                    run.Summon(summonsIn, new MonsterSpawn(Grunt, new Spot(1, 1)));
                }
            }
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
        public async Task ARoomStaysOpenWhileItsMonstersLive()
        {
            await new Spec("Walking into a room only moves the marker, and walking out with its monster alive leaves it open")
                .Given(AThreeRoomTimeSpace)
                .AndAsync(ThePlayerEntersRoom_, 1)
                .WhenAsync(ThePlayerEntersRoom_, 2)
                .Then(TheRunShouldBeShownRooms_, "3.11.0")
                .And(ThePlayerShouldBeMarkedAt_, 3, 10)
                .And(TheMapShouldOpen_Times, 0)
                .WhenAsync(ThePlayerEntersRoom_, 1)
                .Then(TheRunShouldBeShownRooms_, "3.10.1")
                .And(ThePlayerShouldBeMarkedAt_, 3, 11)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClearingARoomFillsItInForTheWholeRun()
        {
            await new Spec("The death of a room's last monster fills the room in, and it stays so when the player leaves")
                .Given(AThreeRoomTimeSpace)
                .AndAsync(ThePlayerEntersRoom_, 1)
                .AndAsync(ThePlayerEntersRoom_, 2)
                .WhenAsync(TheMonsterOfRoom_IsKilled, 2)
                .Then(TheRunShouldBeShownRooms_, "3.10.0")
                .WhenAsync(ThePlayerEntersRoom_, 3)
                .Then(TheRunShouldBeShownRooms_, "3.10.0")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonsterThatOutlivesTheClearKeepsTheRoomOpenUntilItFalls()
        {
            await new Spec("A cleared room left with a called monster alive is open again, and its death fills the room in")
                .Given(AThreeRoomTimeSpace)
                .AndAsync(ThePlayerEntersRoom_, 1)
                .AndAsync(ThePlayerEntersRoom_, 2)
                .AndAsync(TheMonsterOfRoom_IsKilled, 2)
                .And(AMonsterIsCalledInRoom_, 2)
                .WhenAsync(ThePlayerEntersRoom_, 3)
                .Then(TheRunShouldBeShownRooms_, "3.10.1")
                .WhenAsync(TheMonsterOfRoom_IsKilled, 2)
                .Then(TheRunShouldBeShownRooms_, "3.10.0")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AClearThatBringsTheRoomsNextWaveLeavesItOpen()
        {
            await new Spec("A room whose clear summons its next wave is not filled in yet")
                .Given(AThreeRoomTimeSpace)
                .And(TheClearSummonsInRoom_, 2)
                .AndAsync(ThePlayerEntersRoom_, 1)
                .AndAsync(ThePlayerEntersRoom_, 2)
                .WhenAsync(TheMonsterOfRoom_IsKilled, 2)
                .Then(TheRunShouldBeShownRooms_, "")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AClearThatBringsMonstersToAnotherRoomFillsItsOwnIn()
        {
            await new Spec("A room whose clear summons monsters in another room is filled in at once")
                .Given(AThreeRoomTimeSpace)
                .And(TheClearSummonsInRoom_, 3)
                .AndAsync(ThePlayerEntersRoom_, 1)
                .AndAsync(ThePlayerEntersRoom_, 2)
                .WhenAsync(TheMonsterOfRoom_IsKilled, 2)
                .Then(TheRunShouldBeShownRooms_, "3.10.0")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASummonLeftBehindDoesNotOpenAClearedRoomAgain()
        {
            await new Spec("A cleared room left with the player's own trap still standing stays filled in")
                .Given(AThreeRoomTimeSpace)
                .AndAsync(ThePlayerEntersRoom_, 1)
                .AndAsync(ThePlayerEntersRoom_, 2)
                .AndAsync(TheMonsterOfRoom_IsKilled, 2)
                .And(ASummonWhoseSummonerLeftStandsInRoom_, 2)
                .WhenAsync(ThePlayerEntersRoom_, 3)
                .Then(TheRunShouldBeShownRooms_, "3.10.0")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APartnerArrivingLaterSeesWhatTheRunCleared()
        {
            await new Spec("A party member entering later sees the cleared rooms filled in and the others open, and gets the map opened")
                .Given(AThreeRoomTimeSpace)
                .AndAsync(ThePlayerEntersRoom_, 1)
                .AndAsync(ThePlayerEntersRoom_, 2)
                .WhenAsync(ThePartnerEntersRoom_, 1)
                .Then(ThePartnerShouldBeShownRooms_, "3.11.0 3.10.1 3.9.1")
                .And(TheMapShouldOpenForThePartner)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APartnerWhoLeavesAndJoinsAgainIsShownTheMapAgain()
        {
            await new Spec("A party member who left the time-space and joins it again gets every room and the map once more")
                .Given(AThreeRoomTimeSpace)
                .AndAsync(ThePlayerEntersRoom_, 1)
                .AndAsync(ThePartnerEntersRoom_, 1)
                .And(ThePartnerLeavesTheTimeSpace)
                .WhenAsync(ThePartnerEntersRoom_, 1)
                .Then(ThePartnerShouldBeShownRooms_, "3.11.0 3.10.1 3.9.1")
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
            _run = World.CreateInstanceRun(host.Object, script, _rooms);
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
                var room = World.CreateTimeSpaceRoom();
                _roomSessions[key] = new Mock<ISessionGroup>();
                room.Sessions = _roomSessions[key].Object;
                _rooms[key] = room;
            }

            _definition = definition;
            var script = new Script(definition);
            _script = script;
            _run = World.CreateInstanceRun(
                World.CreateTimeSpaceRunHost(new GameObject.Services.ScriptedInstanceService.ScriptedInstance { ScriptedInstanceId = 1, MapId = 1, Logic = script }),
                script,
                _rooms,
                new NpcMonsterCatalog([new NpcMonsterDto { NpcMonsterVNum = Grunt, MaxHp = 10, Level = 1 }]));
        }

        private void TheClearSummonsInRoom_(int room) => _script.NotNull().ClearSummonsIn = room;

        private void AMonsterIsCalledInRoom_(int room) =>
            _rooms[room].SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = Grunt, MaxHp = 10, Level = 1 }, 2, 2, true, isHostile: true);

        private void ASummonWhoseSummonerLeftStandsInRoom_(int room)
        {
            var summon = _rooms[room].SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = Grunt, MaxHp = 10, Level = 1 }, 2, 2, false);
            summon.World.AddComponent(summon.Entity, new SummonerComponent(Entity.Null, true, null));
        }

        private async Task TheMonsterOfRoom_IsKilled(int room)
        {
            ClearSent();
            var monster = _rooms[room].EnumerateMonsters().Single(m => m.IsAlive);
            monster.IsAlive = false;
            await _run.MonsterKilledAsync(_rooms[room].MapInstanceId, Grunt);
            World.Clock.AdvanceSeconds(2);
            await _run.TickAsync();
        }

        private Task ThePlayerEntersRoom_(int room) => Enter(_session, room);

        private Task ThePartnerEntersRoom_(int room) => Enter(_partner, room);

        private void ThePartnerLeavesTheTimeSpace() => _run.PlayerLeft(_partner.Character.CharacterId);

        private void ClearSent()
        {
            _session.LastPackets.Clear();
            _partner.LastPackets.Clear();
            foreach (var group in _roomSessions.Values)
            {
                group.Invocations.Clear();
            }
        }

        private async Task Enter(ClientSession session, int room)
        {
            ClearSent();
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
