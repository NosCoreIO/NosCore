//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using Moq;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;
using System.Collections.Generic;
using NosCore.Tests.Shared;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.Instances.Abstractions;
using System.Threading;
using System.Threading.Tasks;
using System;
using System.Linq;
using ServiceUnderTest = NosCore.GameObject.Services.ScriptedInstanceService.ScriptedInstanceService;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using NosCore.GameObject.Map;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets.ServerPackets.Portals;

namespace NosCore.GameObject.Tests.Services.ScriptedInstanceService
{
    [TestClass]
    public class ScriptedInstanceServiceTests
    {
        private TestWorld World;
        private readonly Mock<IMapChangeService> MapChange = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
        }

        private ServiceUnderTest Build(params ScriptedInstanceDto[] entrances)
        {
            return Create(entrances.ToList(), [], new Mock<IMapInstanceGeneratorService>(),
                new Mock<IInstanceScriptLoader>());
        }

        private ServiceUnderTest Create(List<ScriptedInstanceDto> entrances, List<MapDto> maps,
            Mock<IMapInstanceGeneratorService> generator, Mock<IInstanceScriptLoader> loader,
            List<NpcMonsterDto>? npcMonsters = null)
        {
            World.Inject(entrances);
            World.Inject(maps);
            World.Inject(npcMonsters ?? new List<NpcMonsterDto>());
            World.Inject(new System.Lazy<IMapInstanceGeneratorService>(generator.Object));
            World.Inject(new System.Lazy<IMapChangeService>(MapChange.Object));
            World.Inject(loader.Object);
            return World.Create<ServiceUnderTest>();
        }

        private static readonly IReadOnlySet<short> NoneCleared = new HashSet<short>();

        private const byte BelowEveryLevel = 0;

        private static ScriptedInstanceDto TimeSpace(short id, short mapId, short x, short y,
            bool heroic = false, byte levelMinimum = 1, short? timeSpaceId = null)
        {
            return new ScriptedInstanceDto
            {
                ScriptedInstanceId = id,
                TimeSpaceId = timeSpaceId,
                MapId = mapId,
                PositionX = x,
                PositionY = y,
                Type = ScriptedInstanceType.TimeSpace,
                IsHeroic = heroic,
                LevelMinimum = levelMinimum,
                LevelMaximum = 99
            };
        }

        [TestMethod]
        public void StandingNextToTheStoneFindsIt()
        {
            var service = Build(TimeSpace(1, 1, 10, 10), TimeSpace(2, 1, 14, 10));

            Assert.AreEqual(1, service.GetNear(1, 11, 9).NotNull().ScriptedInstanceId);
            Assert.AreEqual(2, service.GetNear(1, 14, 10).NotNull().ScriptedInstanceId);
            Assert.IsNull(service.GetNear(1, 12, 10));
        }

        [TestMethod]
        public void AMapWithNoEntrancesAnswersEmptyRatherThanThrowing()
        {
            var service = Build(TimeSpace(1, 1, 10, 10));

            Assert.AreEqual(0, service.GetByMap(2).Count);
            Assert.AreEqual(0, service.GenerateWp(2, BelowEveryLevel, NoneCleared).Count());
            Assert.IsNull(service.GetAt(2, 10, 10));
        }

        [TestMethod]
        public void AnEntranceIsFoundByTheSquareItStandsOn()
        {
            var service = Build(TimeSpace(1, 1, 10, 20), TimeSpace(2, 1, 30, 40));

            Assert.AreEqual(2, service.GetAt(1, 30, 40).NotNull().ScriptedInstanceId);
            Assert.IsNull(service.GetAt(1, 30, 41));
        }

        [TestMethod]
        public async Task ARaidIsFoundByTheAmuletItAsksFor()
        {
            var definition = InstanceDefinitionBuilder.Named(17, "raid", "raid")
                .RequiringWornAmulet(4504, Game18NConstString.GlacerusAmuletNeeded).Build();
            var loader = new Mock<IInstanceScriptLoader>();
            loader.Setup(l => l.LoadAsync("raid")).ReturnsAsync(Mock.Of<IInstanceScript>(i => i.Definition == definition));
            var service = Create([new ScriptedInstanceDto { ScriptedInstanceId = 7, MapId = 1, Type = ScriptedInstanceType.Raid, Script = "raid" }],
                [], new Mock<IMapInstanceGeneratorService>(), loader);

            Assert.AreEqual(7, (await service.GetRaidByAmuletAsync(4504)).NotNull().ScriptedInstanceId);
            Assert.IsNull(await service.GetRaidByAmuletAsync(4503));
        }

        [TestMethod]
        public async Task EachRaidIsFoundOnceByTheItemThatGivesItsWinsBack()
        {
            var definition = InstanceDefinitionBuilder.Named(17, "raid", "raid").LimitedToWinsPerDay(5, resetBy: 5511).Build();
            var loader = new Mock<IInstanceScriptLoader>();
            loader.Setup(l => l.LoadAsync("raid")).ReturnsAsync(Mock.Of<IInstanceScript>(i => i.Definition == definition));
            var service = Create([
                new ScriptedInstanceDto { ScriptedInstanceId = 7, MapId = 1, Type = ScriptedInstanceType.Raid, Script = "raid" },
                new ScriptedInstanceDto { ScriptedInstanceId = 8, MapId = 1, Type = ScriptedInstanceType.Raid, Script = "raid" },
            ], [], new Mock<IMapInstanceGeneratorService>(), loader);

            Assert.AreEqual((short)17, (await service.GetRaidsByWinsResetItemAsync(5511)).Single().Id);
            Assert.AreEqual(0, (await service.GetRaidsByWinsResetItemAsync(5512)).Count);
        }

        [TestMethod]
        public void TheMarkerCarriesTheRowKeyTheClientWillSendBack()
        {
            var packet = Build(TimeSpace(42, 1, 10, 20, levelMinimum: 55)).GenerateWp(1, BelowEveryLevel, NoneCleared).Single();

            Assert.AreEqual(42, packet.ScriptedInstanceId);
            Assert.AreEqual(10, packet.PositionX);
            Assert.AreEqual(20, packet.PositionY);
            Assert.AreEqual(55, packet.LevelMinimum);
            Assert.AreEqual(99, packet.LevelMaximum);
        }

        [TestMethod]
        public void AHeroTimeSpaceIsMarkedAsOne()
        {
            Assert.AreEqual(WpPortalType.HeroTs,
                Build(TimeSpace(1, 1, 10, 20, heroic: true)).GenerateWp(1, BelowEveryLevel, NoneCleared).Single().PortalType);
            Assert.AreEqual(WpPortalType.NormalTs,
                Build(TimeSpace(1, 1, 10, 20)).GenerateWp(1, BelowEveryLevel, NoneCleared).Single().PortalType);
        }

        [TestMethod]
        public void AStoneIsReachableFromItsLevelMinimumUntilItIsCleared()
        {
            var service = Build(TimeSpace(1, 1, 10, 20, levelMinimum: 15, timeSpaceId: 6));

            Assert.AreEqual(WpPortalType.NormalTs, service.GenerateWp(1, 14, NoneCleared).Single().PortalType);
            Assert.AreEqual(WpPortalType.NormalTsReachable, service.GenerateWp(1, 15, NoneCleared).Single().PortalType);
            Assert.AreEqual(WpPortalType.NormalTsDone, service.GenerateWp(1, 15, new HashSet<short> { 6 }).Single().PortalType);
        }

        [TestMethod]
        public void AStoneThePlayerHasClearedIsMarkedDone()
        {
            var service = Build(
                TimeSpace(1, 1, 10, 20, timeSpaceId: 4),
                TimeSpace(2, 1, 30, 40, heroic: true, timeSpaceId: 9),
                TimeSpace(3, 1, 50, 60, timeSpaceId: 5),
                TimeSpace(4, 1, 70, 80, heroic: true, timeSpaceId: 6));

            var markers = service.GenerateWp(1, BelowEveryLevel, new HashSet<short> { 4, 9 }).ToDictionary(s => s.ScriptedInstanceId, s => s.PortalType);

            Assert.AreEqual(WpPortalType.NormalTsDone, markers[1]);
            Assert.AreEqual(WpPortalType.HeroTsDone, markers[2]);
            Assert.AreEqual(WpPortalType.NormalTs, markers[3]);
            Assert.AreEqual(WpPortalType.HeroTs, markers[4]);
        }

        [TestMethod]
        public void AStoneWithoutItsTimeSpaceNumberIsNeverMarkedDone()
        {
            var service = Build(TimeSpace(4, 1, 10, 20));

            Assert.AreEqual(WpPortalType.NormalTs, service.GenerateWp(1, BelowEveryLevel, new HashSet<short> { 4 }).Single().PortalType);
        }

        [TestMethod]
        public void ARaidEntranceIsNotAMinimapMarker()
        {
            var service = Build(
                TimeSpace(1, 2500, 10, 20),
                new ScriptedInstanceDto
                {
                    ScriptedInstanceId = 2,
                    MapId = 2500,
                    PositionX = 24,
                    PositionY = 3,
                    Type = ScriptedInstanceType.Raid
                });

            Assert.AreEqual(2, service.GetByMap(2500).Count);
            Assert.AreEqual(1, service.GenerateWp(2500, BelowEveryLevel, NoneCleared).Single().ScriptedInstanceId);
        }

        [TestMethod]
        public void OnlyARaidWithAScriptGetsAGate()
        {
            var service = Build(
                Scripted(1, 1, 10, 20, "raid", ScriptedInstanceType.Raid),
                Scripted(2, 1, 30, 40, null, ScriptedInstanceType.Raid),
                Scripted(3, 1, 50, 60, " ", ScriptedInstanceType.Raid),
                Scripted(4, 1, 70, 80, TwoRooms),
                Scripted(5, 2, 10, 20, "raid", ScriptedInstanceType.Raid));

            PacketAssert.AreEqual(new GpPacket
            {
                SourceX = 10,
                SourceY = 20,
                MapId = 1,
                PortalType = PortalType.Raid,
                PortalId = 1,
            }, service.GenerateRaidGates(1).Single());
        }

        [TestMethod]
        public async Task AnExitOutsideAnyRunDoesNothingAsync()
        {
            var service = Build();
            var session = await World.CreateSessionAsync();

            Assert.IsFalse(await service.UseExitAsync(session));
        }

        [TestMethod]
        public async Task StandingNextToTheWayOutLeavesTheTimeSpaceAsync()
        {
            var (service, session, room) = await InARoomAsync();
            room.Portals.Add(new Portal { Type = PortalType.TsNormal, DestinationMapId = ScriptedInstanceRun.WayOutMapId, SourceX = 12, SourceY = 12 });

            Assert.IsTrue(await service.UseExitAsync(session));
            MapChange.Verify(m => m.ChangeMapAsync(session, (short?)1, (short?)7, (short?)8), Times.Once);
        }

        [TestMethod]
        public async Task AnExitTwoSquaresAwayIsInReachAsync()
        {
            var (service, session, room) = await InARoomAsync();
            room.Portals.Add(new Portal { Type = PortalType.TsEnd, SourceX = 12, SourceY = 8 });

            Assert.IsTrue(await service.UseExitAsync(session));
        }

        [TestMethod]
        public async Task AnExitThreeSquaresAwayIsOutOfReachAsync()
        {
            var (service, session, room) = await InARoomAsync();
            room.Portals.Add(new Portal { Type = PortalType.TsEnd, SourceX = 13, SourceY = 10 });
            room.Portals.Add(new Portal { Type = PortalType.TsNormal, DestinationMapId = ScriptedInstanceRun.WayOutMapId, SourceX = 7, SourceY = 7 });

            Assert.IsFalse(await service.UseExitAsync(session));
            MapChange.Verify(m => m.ChangeMapAsync(It.IsAny<ClientSession>(), It.IsAny<short?>(), It.IsAny<short?>(), It.IsAny<short?>()), Times.Never);
        }

        [TestMethod]
        public async Task APortalToAnotherRoomIsNotAWayOutAsync()
        {
            var (service, session, room) = await InARoomAsync();
            room.Portals.Add(new Portal
            {
                Type = PortalType.TsNormal, DestinationMapId = ScriptedInstanceRun.WayOutMapId, DestinationMapInstanceId = Guid.NewGuid(),
                SourceX = 10, SourceY = 10,
            });

            Assert.IsFalse(await service.UseExitAsync(session));
        }

        // A player at (10, 10) in the first room of a two-room time-space whose stone is at (5, 6), entered from (7, 8) on map 1.
        private async Task<(ServiceUnderTest Service, ClientSession Session, GameObject.Services.MapInstanceGenerationService.MapInstance Room)> InARoomAsync()
        {
            var (service, generator, _) = BuildWithMaps(Scripted(1, 1, 5, 6, TwoRooms), 2004, 2005);
            var built = new List<GameObject.Services.MapInstanceGenerationService.MapInstance>();
            generator.Setup(s => s.AddMapInstanceAsync(It.IsAny<GameObject.Services.MapInstanceGenerationService.MapInstance>(), It.IsAny<bool>()))
                .Callback<GameObject.Services.MapInstanceGenerationService.MapInstance, bool>((map, _) => built.Add(map)).Returns(Task.CompletedTask);
            var session = await World.CreateSessionAsync();
            var run = (await service.InstantiateAsync(service.GetAt(1, 5, 6).NotNull())).NotNull();
            var room = built.Single(m => m.MapInstanceId == run.Rooms[1]);
            session.Character.EnteredFrom = new HomeCell(1, 7, 8);
            session.Character.MapInstance = room;
            session.Character.PositionX = 10;
            session.Character.PositionY = 10;
            return (service, session, room);
        }

        private ScriptedInstanceDto Scripted(short id, short mapId, short x, short y, string? script,
            ScriptedInstanceType type = ScriptedInstanceType.TimeSpace)
        {
            return new ScriptedInstanceDto
            {
                ScriptedInstanceId = id, MapId = mapId, PositionX = x, PositionY = y,
                Type = type, Script = script
            };
        }

        private (ServiceUnderTest Service, Mock<IMapInstanceGeneratorService> Generator, List<Guid> Removed)
            BuildWithMaps(ScriptedInstanceDto entrance, params short[] existingMapVNums) =>
            BuildWithMaps(entrance, [], existingMapVNums);

        private (ServiceUnderTest Service, Mock<IMapInstanceGeneratorService> Generator, List<Guid> Removed)
            BuildWithMaps(ScriptedInstanceDto entrance, List<NpcMonsterDto> npcMonsters, params short[] existingMapVNums)
        {
            var removed = new List<Guid>();
            var generator = new Mock<IMapInstanceGeneratorService>();
            generator
                .Setup(s => s.CreateMapInstance(It.IsAny<GameObject.Map.Map>(), It.IsAny<Guid>(), It.IsAny<bool>(),
                    It.IsAny<NosCore.Data.Enumerations.Map.MapInstanceType>()))
                .Returns((GameObject.Map.Map map, Guid id, bool shop, NosCore.Data.Enumerations.Map.MapInstanceType type)
                    => World.MapInstanceGeneratorService.CreateMapInstance(map, id, shop, type));
            generator.Setup(s => s.AddMapInstanceAsync(It.IsAny<GameObject.Services.MapInstanceGenerationService.MapInstance>(), It.IsAny<bool>()))
                .Returns(Task.CompletedTask);
            generator.Setup(s => s.RemoveMapAsync(It.IsAny<Guid>(), It.IsAny<ClientSession?>()))
                .Callback<Guid, ClientSession?>((id, _) => removed.Add(id)).Returns(Task.CompletedTask);

            var maps = existingMapVNums.Select(v => new MapDto
            {
                MapId = v,
                NameI18NKey = "instanceRoom",
                Data = [4, 0, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]
            }).ToList();
            var loader = new Mock<IInstanceScriptLoader>();
            loader.Setup(s => s.LoadAsync(TwoRooms)).ReturnsAsync(new TwoRoomScript());
            loader.Setup(s => s.LoadAsync(Broken)).ThrowsAsync(new InvalidOperationException("did not compile"));
            loader.Setup(s => s.LoadAsync(MapRooms)).ReturnsAsync(new MapRoomScript());
            return (Create([entrance], maps, generator, loader, npcMonsters), generator, removed);
        }

        private const string TwoRooms = "two-rooms";

        private const string Broken = "broken";

        private const string MapRooms = "map-rooms";

        private const short Keeper = 320;

        private const short Stranger = 321;

        private sealed class MapRoomScript : InstanceScript
        {
            public MapRoomScript()
            {
                Definition = InstanceDefinitionBuilder.Named(1, "map-rooms", "map-rooms")
                    .WithMapRoom(2004, out _, Keeper)
                    .WithRoom(2004, out _)
                    .WithMapRoom(2004, 2005, out _, Keeper)
                    .Build();
            }
        }

        [TestMethod]
        public async Task AMapRoomComesWithItsMapsMonstersAsync()
        {
            await World.MapMonsterDao.TryInsertOrUpdateAsync(new MapMonsterDto { MapMonsterId = 1, MapId = 2004, VNum = 58, MapX = 1, MapY = 1 }).OrThrowAsync();
            await World.MapMonsterDao.TryInsertOrUpdateAsync(new MapMonsterDto { MapMonsterId = 2, MapId = 2005, VNum = 58, MapX = 1, MapY = 1 }).OrThrowAsync();
            var (service, generator, _) = BuildWithMaps(Scripted(1, 1, 5, 6, MapRooms),
                [new NpcMonsterDto { NpcMonsterVNum = 58, MaxHp = 10 }], 2004);
            var built = new List<GameObject.Services.MapInstanceGenerationService.MapInstance>();
            generator.Setup(s => s.AddMapInstanceAsync(It.IsAny<GameObject.Services.MapInstanceGenerationService.MapInstance>(), It.IsAny<bool>()))
                .Callback<GameObject.Services.MapInstanceGenerationService.MapInstance, bool>((map, _) => built.Add(map)).Returns(Task.CompletedTask);

            var run = (await service.InstantiateAsync(service.GetAt(1, 5, 6).NotNull())).NotNull();

            Assert.AreEqual(1, built.Single(m => m.MapInstanceId == run.Rooms[1]).EnumerateMonsters().Count());
            Assert.AreEqual(0, built.Single(m => m.MapInstanceId == run.Rooms[2]).EnumerateMonsters().Count());
        }

        private sealed class TwoRoomScript : InstanceScript
        {
            public TwoRoomScript()
            {
                Definition = InstanceDefinitionBuilder.Named(1, "two-rooms", "two-rooms")
                    .StartingAt(3, 4)
                    .WithRoom(2004, out _)
                    .WithRoom(2005, out _, 1)
                    .Build();
            }
        }

        [TestMethod]
        public async Task EachRoomOfTheDefinitionBecomesItsOwnMapInstanceAsync()
        {
            var (service, _, _) = BuildWithMaps(Scripted(1, 1, 5, 6, TwoRooms), 2004, 2005);

            var run = await service.InstantiateAsync(service.GetAt(1, 5, 6).NotNull());

            Assert.IsNotNull(run);
            var rooms = run.Rooms;
            Assert.AreEqual(2, rooms.Count);
            Assert.IsTrue(rooms.ContainsKey(1));
            Assert.IsTrue(rooms.ContainsKey(2));
            Assert.AreNotEqual(rooms[1], rooms[2]);
        }

        [TestMethod]
        public async Task RoomsDoNotTakeTheirMapsWorldPortalsAsync()
        {
            var (service, generator, _) = BuildWithMaps(Scripted(1, 1, 5, 6, TwoRooms), 2004, 2005);

            await service.InstantiateAsync(service.GetAt(1, 5, 6).NotNull());

            generator.Verify(s => s.AddMapInstanceAsync(It.IsAny<GameObject.Services.MapInstanceGenerationService.MapInstance>(), false),
                Times.Exactly(2));
            generator.Verify(s => s.AddMapInstanceAsync(It.IsAny<GameObject.Services.MapInstanceGenerationService.MapInstance>(), true),
                Times.Never);
        }

        [TestMethod]
        public async Task TwoPartiesEnteringTheSameDoorDoNotMeetAsync()
        {
            var (service, _, _) = BuildWithMaps(Scripted(1, 1, 5, 6, TwoRooms), 2004, 2005);
            var entrance = service.GetAt(1, 5, 6).NotNull();

            var first = (await service.InstantiateAsync(entrance)).NotNull();
            var second = (await service.InstantiateAsync(entrance)).NotNull();

            Assert.AreNotEqual(first.Rooms[1], second.Rooms[1]);
        }

        [TestMethod]
        public async Task ADoorWithNoScriptBuildsNothingAsync()
        {
            var (service, generator, _) = BuildWithMaps(Scripted(1, 1, 5, 6, null));

            Assert.IsNull(await service.InstantiateAsync(service.GetAt(1, 5, 6).NotNull()));
            generator.Verify(s => s.AddMapInstanceAsync(It.IsAny<GameObject.Services.MapInstanceGenerationService.MapInstance>(), It.IsAny<bool>()),
                Times.Never);
        }

        [TestMethod]
        public async Task AScriptThatDoesNotCompileBuildsNothingAsync()
        {
            var (service, generator, _) = BuildWithMaps(Scripted(1, 1, 5, 6, Broken), 2004, 2005);

            Assert.IsNull(await service.InstantiateAsync((service.GetAt(1, 5, 6) ?? throw new AssertFailedException("no entrance"))));
            generator.Verify(s => s.AddMapInstanceAsync(It.IsAny<GameObject.Services.MapInstanceGenerationService.MapInstance>(), It.IsAny<bool>()),
                Times.Never);
        }

        [TestMethod]
        public async Task AMissingScriptLeavesTheTimeSpaceOutAsync()
        {
            var (service, generator, _) = BuildWithMaps(Scripted(1, 1, 5, 6, "missing"), 2004, 2005);
            var entrance = (service.GetAt(1, 5, 6) ?? throw new AssertFailedException("no entrance"));

            Assert.IsFalse(await service.LoadAsync(entrance));
            Assert.IsNull(await service.InstantiateAsync(entrance));
            generator.Verify(s => s.AddMapInstanceAsync(It.IsAny<GameObject.Services.MapInstanceGenerationService.MapInstance>(), It.IsAny<bool>()),
                Times.Never);
        }

        [TestMethod]
        public async Task TheScriptIsWhatTheTimeSpaceWindowDescribesAsync()
        {
            var (service, _, _) = BuildWithMaps(Scripted(1, 1, 5, 6, TwoRooms), 2004, 2005);
            var entrance = (service.GetAt(1, 5, 6) ?? throw new AssertFailedException("no entrance"));

            Assert.IsNull(entrance.Definition);
            Assert.IsTrue(await service.LoadAsync(entrance));
            Assert.AreEqual("two-rooms", entrance.GenerateRbr().TitleAndDescription?.Title);
        }

        [TestMethod]
        public void TheTimeSpaceWindowTellsAClearedStoneFromAnOpenOne()
        {
            var entrance = new GameObject.Services.ScriptedInstanceService.ScriptedInstance();

            var open = entrance.GenerateRbr();
            var cleared = entrance.GenerateRbr(completed: true);

            Assert.AreEqual(((byte)1, (byte)0), (open.Unknown, open.Unknown2));
            Assert.AreEqual(((byte)4, (byte)15), (cleared.Unknown, cleared.Unknown2));
        }

        [TestMethod]
        public async Task AMissingRoomUndoesTheRoomsAlreadyBuiltAsync()
        {
            var (service, _, removed) = BuildWithMaps(Scripted(1, 1, 5, 6, TwoRooms), 2004);

            var run = await service.InstantiateAsync(service.GetAt(1, 5, 6).NotNull());

            Assert.IsNull(run);
            Assert.AreEqual(1, removed.Count, "the room that was built before the failure has to be torn down");
        }

        [TestMethod]
        public async Task TearingDownRemovesEveryRoomAsync()
        {
            var (service, _, removed) = BuildWithMaps(Scripted(1, 1, 5, 6, TwoRooms), 2004, 2005);
            var run = (await service.InstantiateAsync(service.GetAt(1, 5, 6).NotNull())).NotNull();

            Assert.IsTrue(await service.DisposeIfEmptyAsync(run));
            Assert.AreEqual(2, removed.Count);
        }

        [TestMethod]
        public async Task ARunIsNotTornDownWhileSomebodyWalksIntoOneOfItsRoomsAsync()
        {
            var (service, _, removed) = BuildWithMaps(Scripted(1, 1, 5, 6, TwoRooms), 2004, 2005);
            var run = (await service.InstantiateAsync(service.GetAt(1, 5, 6).NotNull())).NotNull();

            using (run.TryHoldOpen())
            {
                Assert.IsFalse(await service.DisposeIfEmptyAsync(run));
                Assert.AreEqual(0, removed.Count);
            }

            Assert.IsTrue(await service.DisposeIfEmptyAsync(run));
        }

        [TestMethod]
        public async Task ARunNobodyEnteredIsClosedAfterFiveEmptyMinutesAsync()
        {
            var (service, _, removed) = BuildWithMaps(Scripted(1, 1, 5, 6, TwoRooms), 2004, 2005);
            var run = (await service.InstantiateAsync(service.GetAt(1, 5, 6).NotNull())).NotNull();
            await service.TickAsync();

            World.Clock.AdvanceMinutes(5);
            await service.TickAsync();

            Assert.AreEqual(2, removed.Count);
            Assert.IsNull(service.GetRun(run.Rooms[1]));
        }

        [TestMethod]
        public async Task AnEmptyRunIsKeptForFiveMinutesAsync()
        {
            var (service, _, removed) = BuildWithMaps(Scripted(1, 1, 5, 6, TwoRooms), 2004, 2005);
            var run = (await service.InstantiateAsync(service.GetAt(1, 5, 6).NotNull())).NotNull();
            await service.TickAsync();

            World.Clock.AdvanceSeconds(299);
            await service.TickAsync();

            Assert.AreEqual(0, removed.Count);
            Assert.AreSame(run, service.GetRun(run.Rooms[1]));
        }

        private sealed class TickingHost(Task? waitsFor = null) : IInstanceRunHost
        {
            private readonly TaskCompletionSource _firstTick = new(TaskCreationOptions.RunContinuationsAsynchronously);

            public int Ticks { get; private set; }

            public Task FirstTick => _firstTick.Task;

            public string Name => "ticking";

            public Task EndedAsync(ScriptedInstanceRun run, EndStateType state) => Task.CompletedTask;

            public Task ReturnAsync(ClientSession session) => Task.CompletedTask;

            public Task HudTickAsync(ScriptedInstanceRun run)
            {
                Ticks++;
                _firstTick.TrySetResult();
                return waitsFor ?? Task.CompletedTask;
            }
        }

        [TestMethod]
        public async Task ARunThatWaitsDoesNotStopTheOthersAsync()
        {
            var (service, _, _) = BuildWithMaps(Scripted(1, 1, 5, 6, TwoRooms), 2004, 2005);
            var answer = new TaskCompletionSource();
            var waiting = new TickingHost(answer.Task);
            var others = Enumerable.Range(0, 4).Select(_ => new TickingHost()).ToList();
            foreach (var host in others.Prepend(waiting))
            {
                await (await service.InstantiateAsync(new TwoRoomScript(), MapInstanceType.TimeSpaceInstance, host)).NotNull().StartAsync();
            }

            var held = service.TickAsync();
            await Task.WhenAll(others.Prepend(waiting).Select(host => host.FirstTick)).WaitAsync(TimeSpan.FromSeconds(30));
            await service.TickAsync();
            await service.TickAsync();

            Assert.IsFalse(held.IsCompleted);
            Assert.AreEqual(1, waiting.Ticks);

            answer.SetResult();
            await held;
            Assert.AreEqual(2, waiting.Ticks);
        }

        [TestMethod]
        public async Task ClosingARunTellsItsHostAsync()
        {
            var (service, _, _) = BuildWithMaps(Scripted(1, 1, 5, 6, TwoRooms), 2004, 2005);
            var host = new Mock<IInstanceRunHost>();
            var run = (await service.InstantiateAsync(new TwoRoomScript(), NosCore.Data.Enumerations.Map.MapInstanceType.TimeSpaceInstance,
                host.Object)).NotNull();

            await service.DisposeIfEmptyAsync(run);

            host.Verify(h => h.ClosedAsync(run), Times.Once);
        }
        [TestMethod]
        public async Task AMapRoomKeepsOneOfItsNamedNpcsPerSpotAsync()
        {
            await World.MapNpcDao.TryInsertOrUpdateAsync(new MapNpcDto { MapNpcId = 10, MapId = 2004, VNum = Keeper, MapX = 1, MapY = 1 }).OrThrowAsync();
            await World.MapNpcDao.TryInsertOrUpdateAsync(new MapNpcDto { MapNpcId = 11, MapId = 2004, VNum = Keeper, MapX = 1, MapY = 1 }).OrThrowAsync();
            await World.MapNpcDao.TryInsertOrUpdateAsync(new MapNpcDto { MapNpcId = 12, MapId = 2004, VNum = Keeper, MapX = 2, MapY = 1 }).OrThrowAsync();
            await World.MapNpcDao.TryInsertOrUpdateAsync(new MapNpcDto { MapNpcId = 13, MapId = 2004, VNum = Stranger, MapX = 3, MapY = 1 }).OrThrowAsync();
            await World.MapNpcDao.TryInsertOrUpdateAsync(new MapNpcDto { MapNpcId = 14, MapId = 2005, VNum = Keeper, MapX = 3, MapY = 3 }).OrThrowAsync();
            var (service, generator, _) = BuildWithMaps(Scripted(1, 1, 5, 6, MapRooms),
                [new NpcMonsterDto { NpcMonsterVNum = Keeper, MaxHp = 10 }, new NpcMonsterDto { NpcMonsterVNum = Stranger, MaxHp = 10 }], 2004);
            var built = new List<GameObject.Services.MapInstanceGenerationService.MapInstance>();
            generator.Setup(s => s.AddMapInstanceAsync(It.IsAny<GameObject.Services.MapInstanceGenerationService.MapInstance>(), It.IsAny<bool>()))
                .Callback<GameObject.Services.MapInstanceGenerationService.MapInstance, bool>((map, _) => built.Add(map)).Returns(Task.CompletedTask);

            var run = (await service.InstantiateAsync(service.GetAt(1, 5, 6).NotNull())).NotNull();

            var npcs = built.Single(m => m.MapInstanceId == run.Rooms[1]).EnumerateNpcs().ToList();
            Assert.IsTrue(npcs.All(n => n.VNum == Keeper));
            CollectionAssert.AreEquivalent(new[] { ((short)1, (short)1), ((short)2, (short)1) },
                npcs.Select(n => (n.PositionX, n.PositionY)).ToList());
            Assert.AreEqual(0, built.Single(m => m.MapInstanceId == run.Rooms[2]).EnumerateNpcs().Count());
            var shownAsAnotherMap = built.Single(m => m.MapInstanceId == run.Rooms[3]).EnumerateNpcs().Single();
            Assert.AreEqual(((short)3, (short)3), (shownAsAnotherMap.PositionX, shownAsAnotherMap.PositionY));
        }

        [TestMethod]
        public async Task ATeamPortalOutsideAnyRunCarriesNobodyAsync()
        {
            var service = Build();
            var session = await World.CreateSessionAsync();

            Assert.IsFalse(await service.UseTeamPortalAsync(session));
        }

        [TestMethod]
        public async Task ATeamPortalInReachCarriesThePlayerAcrossTheRoomAsync()
        {
            var (service, session, room) = await InARoomAsync();
            room.Portals.Add(new Portal
            {
                Type = PortalType.Raid, SourceX = 11, SourceY = 11, DestinationX = 2, DestinationY = 3,
                SourceMapInstanceId = room.MapInstanceId, DestinationMapInstanceId = room.MapInstanceId
            });
            World.SessionRegistry.UpdateCharacter(session.Channel?.Id ?? string.Empty, session.Character.CharacterId, room.MapInstanceId);

            Assert.IsTrue(await service.UseTeamPortalAsync(session));
            Assert.AreEqual(((short)2, (short)3), (session.Character.PositionX, session.Character.PositionY));
        }

        [TestMethod]
        public async Task AWayOutIntoTheFirstRoomAsksToStartTheRunAsync()
        {
            var (service, session, room) = await InARoomAsync();
            var run = service.GetRun(room.MapInstanceId).NotNull();
            var wayOut = new Portal { SourceMapInstanceId = room.MapInstanceId, DestinationMapInstanceId = run.Rooms[2] };

            Assert.IsTrue(await service.AskToStartAsync(session, wayOut));
            Assert.IsTrue(await service.ConfirmStartAsync(session, wayOut, () => Task.CompletedTask));
        }

        [TestMethod]
        public async Task AWayOutFromAnotherMapOrOutOfTheRunStartsNothingAsync()
        {
            var (service, session, room) = await InARoomAsync();
            var run = service.GetRun(room.MapInstanceId).NotNull();
            var fromElsewhere = new Portal { SourceMapInstanceId = Guid.NewGuid(), DestinationMapInstanceId = run.Rooms[2] };
            var outOfTheRun = new Portal { SourceMapInstanceId = room.MapInstanceId, DestinationMapInstanceId = Guid.NewGuid() };

            Assert.IsFalse(await service.AskToStartAsync(session, fromElsewhere));
            Assert.IsFalse(await service.AskToStartAsync(session, outOfTheRun));
            Assert.IsFalse(await service.ConfirmStartAsync(session, fromElsewhere, () => Task.CompletedTask));
            Assert.IsFalse(await service.ConfirmStartAsync(session, outOfTheRun, () => Task.CompletedTask));
        }

        [TestMethod]
        [Timeout(30_000)]
        public async Task AScriptStillCompilingLeavesThePlayersMapToOthersAsync()
        {
            var compiled = new TaskCompletionSource<IInstanceScript?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var (service, map) = await LoadingAsync(compiled.Task);
            var workRan = false;

            await Task.WhenAll(
                map.Executor.RunHandlerAsync(async () =>
                {
                    Assert.IsNotNull(await service.LoadScriptAsync(TwoRooms));
                    Assert.IsTrue(workRan);
                    Assert.IsTrue(map.Executor.IsCurrent);
                }),
                map.Executor.RunAsync(() =>
                {
                    workRan = true;
                    compiled.SetResult(new TwoRoomScript());
                    return Task.CompletedTask;
                }));
        }

        [TestMethod]
        public async Task AScriptAlreadyCompiledKeepsThePlayersMapAsync()
        {
            var (service, map) = await LoadingAsync(Task.FromResult<IInstanceScript?>(new TwoRoomScript()));
            Task<bool>? others = null;
            var workRan = false;

            await map.Executor.RunHandlerAsync(async () =>
            {
                using (ExecutionContext.SuppressFlow())
                {
                    others = Task.Run(() => map.Executor.RunAsync(() => Task.FromResult(workRan = true)));
                }

                Assert.IsNotNull(await service.LoadScriptAsync(TwoRooms));
                Assert.IsFalse(workRan);
            });

            Assert.IsTrue(await others.NotNull());
        }

        private async Task<(ServiceUnderTest Service, MapInstance Map)> LoadingAsync(Task<IInstanceScript?> script)
        {
            var loader = new Mock<IInstanceScriptLoader>();
            loader.Setup(l => l.LoadAsync(TwoRooms)).Returns(script);
            var session = await World.CreateSessionAsync();
            return (Create([], [], new Mock<IMapInstanceGeneratorService>(), loader), session.Character.MapInstance);
        }
    }
}
