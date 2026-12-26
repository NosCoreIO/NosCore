//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.Dao;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Systems;
using NosCore.GameObject.Ecs.Ticks;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.SpeedCalculationService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.MapInstanceGenerationService
{
    [TestClass]
    public class MapInstanceLifeTests
    {
        private TestWorld World;
        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
        }

        private MapInstance NewMap(MapInstanceType type = MapInstanceType.NormalInstance, params IMapTick[] awake) =>
            new(new GameObject.Map.Map
                {
                    MapId = 0,
                    NameI18NKey = "testMap",
                    Data = new byte[] { 2, 0, 2, 0, 0, 0, 0, 0 },
                },
                Guid.NewGuid(), false, type,
                NullLogger<MapInstance>.Instance, TestLocalizers.Log, World.Clock, World.MapChangeService,
                World.SessionGroupFactory, World.SessionRegistry,
                new MapTickSchedule([new NpcExpiryTick(), new MapItemDespawnTick(), new SignpostTick()],
                    [.. awake, new RespawnTick(NullLogger<RespawnTick>.Instance, World.LogLanguageLocalizer,
                        new NosCore.GameObject.Services.BattleService.RandomProvider())]));

        // 3x1 grid: a wall on the first two cells, open on the third.
        private MapInstance WalledMap() =>
            new(new GameObject.Map.Map { MapId = 0, NameI18NKey = "testMap", Data = new byte[] { 3, 0, 1, 0, 1, 1, 0 } },
                Guid.NewGuid(), false, MapInstanceType.NormalInstance,
                NullLogger<MapInstance>.Instance, TestLocalizers.Log, World.Clock, World.MapChangeService,
                World.SessionGroupFactory, World.SessionRegistry);

        [TestMethod]
        public void TheIdOfAMonsterThatLeftIsNotGivenToTheNext()
        {
            var map = NewMap();
            var kind = new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 1 };
            var gone = map.SpawnMonster(kind, 0, 0, false);
            var goneId = gone.VisualId;
            map.RemoveMonster(gone);

            Assert.AreNotEqual(goneId, map.SpawnMonster(kind, 0, 0, false).VisualId);
            Assert.AreNotEqual(goneId, map.SummonMonster(kind, 0, 0, false).VisualId);
        }

        [TestMethod]
        public void TheIdOfAnNpcThatLeftIsNotGivenToTheNext()
        {
            var map = NewMap();
            var kind = new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 1 };
            var gone = map.PlaceNpc(kind, 0, 0);
            var goneId = gone.VisualId;
            map.RemoveNpc(gone);

            Assert.AreNotEqual(goneId, map.PlaceNpc(kind, 0, 0).VisualId);
            Assert.AreNotEqual(goneId, map.SummonNpc(kind, 0, 0).VisualId);
        }

        [TestMethod]
        public void AWalkerRecordedOnAWallLivesAroundTheClosestOpenCell()
        {
            var map = WalledMap();
            map.LoadMonsters(new List<MapMonsterDto> { new() { MapMonsterId = 1, VNum = 1, MapX = 0, MapY = 0 } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto>
                    { new() { NpcMonsterVNum = 1, MaxHp = 10, CanWalk = true, Speed = 5 } }));
            map.LoadNpcs(new List<MapNpcDto> { new() { MapNpcId = 1, VNum = 1, MapX = 1, MapY = 0, IsMoving = true } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto>
                    { new() { NpcMonsterVNum = 1, MaxHp = 10, Speed = 5 } }));

            var monster = map.GetMonsterById(1).NotNull();
            var npc = map.GetNpcById(1).NotNull();
            Assert.AreEqual((2, 0, 2, 0), (monster.PositionX, monster.PositionY, monster.FirstX, monster.FirstY));
            Assert.AreEqual((2, 0, 2, 0), (npc.PositionX, npc.PositionY, npc.FirstX, npc.FirstY));
        }

        [TestMethod]
        public void OneThatNeverMovesStaysWhereItWasRecorded()
        {
            var map = WalledMap();
            map.LoadMonsters(new List<MapMonsterDto> { new() { MapMonsterId = 1, VNum = 1, MapX = 0, MapY = 0 } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto>
                    { new() { NpcMonsterVNum = 1, MaxHp = 10, CanWalk = false, Speed = 5 } }));

            Assert.AreEqual(0, map.GetMonsterById(1).NotNull().PositionX);
        }

        [TestMethod]
        public async Task OneFailingEntityDoesNotCostTheRestOfTheMapItsTick()
        {
            var buffs = new Mock<IBuffService>();
            buffs.Setup(b => b.TickAsync(It.IsAny<IAliveEntity>())).ThrowsAsync(new InvalidOperationException());
            var map = NewMap(awake: new BuffTick(buffs.Object, new Mock<ISpeedCalculationService>().Object));
            map.LoadMonsters(new List<MapMonsterDto> { new() { MapMonsterId = 1, VNum = 1 }, new() { MapMonsterId = 2, VNum = 1 } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { new() { NpcMonsterVNum = 1, MaxHp = 10 } }));
            var buffed = map.GetMonsterById(1).NotNull();
            var now = World.Clock.GetCurrentInstant();
            buffed.ActiveBuffs[1] = new BuffInstance(1, BuffType.Bad, null, now.Minus(Duration.FromSeconds(2)),
                now.Minus(Duration.FromSeconds(1)), []);
            var dead = map.GetMonsterById(2).NotNull();
            dead.Hp = 0;
            dead.IsAlive = false;
            dead.RespawnAt = now;
            map.IsSleeping = false;
            await map.StartLifeAsync();

            for (var waited = 0; !dead.IsAlive && waited < 100; waited++)
            {
                await Task.Delay(50);
            }

            var respawned = dead.IsAlive;
            await map.DisposeAsync();

            buffs.Verify(b => b.TickAsync(It.IsAny<IAliveEntity>()), Times.AtLeastOnce());
            Assert.IsTrue(respawned, "the respawn never ran once a buff tick threw");
        }

        [TestMethod]
        public async Task ADeadMonsterComesBackWholeAtItsSpawnOnceItsTimeHasCome()
        {
            var map = NewMap();
            map.LoadMonsters(new List<MapMonsterDto> { new() { MapMonsterId = 1, VNum = 1, MapX = 1, MapY = 0 } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { new() { NpcMonsterVNum = 1, MaxHp = 10, MaxMp = 5 } }));
            var monster = map.GetMonsterById(1).NotNull();
            monster.Hp = 0;
            monster.Mp = 0;
            monster.IsAlive = false;
            monster.PositionX = 0;
            monster.RespawnAt = World.Clock.GetCurrentInstant();
            map.IsSleeping = false;
            await map.StartLifeAsync();

            for (var waited = 0; !monster.IsAlive && waited < 100; waited++)
            {
                await Task.Delay(50);
            }

            Assert.IsTrue(monster.IsAlive);
            Assert.AreEqual(10, monster.Hp);
            Assert.AreEqual(5, monster.Mp);
            Assert.AreEqual(1, monster.PositionX);
            Assert.IsNull(monster.RespawnAt);
            await map.DisposeAsync();
        }

        [TestMethod]
        [DataRow(true, 4)]
        [DataRow(false, 1)]
        public async Task OnlyAnNpcThatRespawnsAnywhereTakesNewCellsOfTheMapAndWalksAroundThem(bool anywhere, int cells)
        {
            var map = NewMap();
            map.LoadNpcs(new List<MapNpcDto> { new() { MapNpcId = 1, VNum = 1, MapX = 1, MapY = 0, RespawnsAnywhere = anywhere } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { new() { NpcMonsterVNum = 1, MaxHp = 10, MaxMp = 5 } }));
            var npc = map.GetNpcById(1).NotNull();
            var tick = new RespawnTick(NullLogger<RespawnTick>.Instance, World.LogLanguageLocalizer,
                new NosCore.GameObject.Services.BattleService.RandomProvider());
            var seen = new HashSet<(short, short)>();
            for (var i = 0; i < 200; i++)
            {
                World.Clock.AdvanceSeconds(4);
                npc.IsAlive = false;
                npc.RespawnAt = World.Clock.GetCurrentInstant();
                await tick.TickAsync(map, World.Clock.GetCurrentInstant());
                Assert.AreEqual((npc.FirstX, npc.FirstY, true), (npc.PositionX, npc.PositionY, npc.IsAlive));
                Assert.AreEqual(World.Clock.GetCurrentInstant(), npc.LastWornAt);
                seen.Add((npc.PositionX, npc.PositionY));
            }

            Assert.AreEqual(cells, seen.Count);
            await map.DisposeAsync();
        }

        [TestMethod]
        public async Task ADeadNpcComesBackWholeAtItsSpawnOnceItsTimeHasCome()
        {
            var map = NewMap();
            map.LoadNpcs(new List<MapNpcDto> { new() { MapNpcId = 1, VNum = 1, MapX = 1, MapY = 0 } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { new() { NpcMonsterVNum = 1, MaxHp = 10, MaxMp = 5 } }));
            var npc = map.GetNpcById(1).NotNull();
            npc.Hp = 0;
            npc.Mp = 0;
            npc.IsAlive = false;
            npc.PositionX = 0;
            npc.RespawnAt = World.Clock.GetCurrentInstant();
            map.IsSleeping = false;
            await map.StartLifeAsync();

            // The NPC is back before its packets are sent, so wait for the packets.
            for (var waited = 0; !map.LastPackets.OfType<GuriPacket>().Any() && waited < 100; waited++)
            {
                await Task.Delay(50);
            }

            Assert.IsTrue(npc.IsAlive);
            Assert.AreEqual(10, npc.Hp);
            Assert.AreEqual(5, npc.Mp);
            Assert.AreEqual(1, npc.PositionX);
            Assert.IsNull(npc.RespawnAt);
            PacketAssert.AreEqual(new GuriPacket
            {
                Type = GuriPacketType.CancelTarget,
                Argument = (uint)VisualType.Npc,
                SecondArgument = (uint)npc.VisualId,
                EntityId = null,
            }, map.LastPackets.OfType<GuriPacket>().Single());
            await map.DisposeAsync();
        }

        [TestMethod]
        public async Task AnItemPastItsLifetimeLeavesTheMap()
        {
            var map = NewMap();
            var item = DropExpiredItem(map, 41);

            await RunOneTickAsync(map);

            Assert.IsFalse(map.EcsWorld.IsAlive(item));
            PacketAssert.AreEqual(new OutPacket { VisualType = VisualType.Object, VisualId = 41 },
                map.LastPackets.OfType<OutPacket>().Single());
            await map.DisposeAsync();
        }

        [TestMethod]
        public async Task ALateMapTickStillLeavesTimeForTheStationToDisappear()
        {
            var map = NewMap();
            var npc = map.PlaceNpc(new NpcMonsterDto { NpcMonsterVNum = 956, MaxHp = 900 }, 0, 0);
            npc.World.AddComponent(npc.Entity, new GameObject.Ecs.Components.ExpiryComponent(World.Clock.GetCurrentInstant()));
            var visualId = npc.VisualId;
            World.Clock.Advance(Duration.FromMilliseconds(700));

            await RunOneTickAsync(map);

            Assert.AreEqual(visualId, map.LastPackets.OfType<DiePacket>().Single().VisualId);
            Assert.IsFalse(map.LastPackets.OfType<OutPacket>().Any());
            World.Clock.Advance(Duration.FromMilliseconds(600));
            for (var waited = 0; !map.LastPackets.OfType<OutPacket>().Any() && waited < 100; waited++)
            {
                await Task.Delay(50);
            }

            Assert.IsNull(map.GetNpcById((int)visualId));
            PacketAssert.AreEqual(new OutPacket { VisualType = VisualType.Npc, VisualId = visualId },
                map.LastPackets.OfType<OutPacket>().Single());
            await map.DisposeAsync();
        }

        [TestMethod]
        public async Task ATimeSpaceRoomKeepsItsDropsPastTheLifetime()
        {
            var map = NewMap(MapInstanceType.TimeSpaceInstance);
            var item = DropExpiredItem(map, 41);

            await RunOneTickAsync(map);

            Assert.IsTrue(map.EcsWorld.IsAlive(item));
            Assert.IsFalse(map.LastPackets.OfType<OutPacket>().Any());
            await map.DisposeAsync();
        }

        [TestMethod]
        public async Task AnItemPastItsLifetimeLeavesAMapNobodyIsOn()
        {
            var map = NewMap();
            var item = DropExpiredItem(map, 41);
            map.IsSleeping = true;
            await map.StartLifeAsync();

            for (var waited = 0; map.EcsWorld.IsAlive(item) && waited < 100; waited++)
            {
                await Task.Delay(50);
            }

            Assert.IsTrue(map.IsSleeping);
            Assert.IsFalse(map.EcsWorld.IsAlive(item));
            await map.DisposeAsync();
        }

        [TestMethod]
        public async Task ASignpostWhoseTimeIsUpComesDown()
        {
            var map = NewMap();
            var signpost = map.PlaceNpc(new NpcMonsterDto { NpcMonsterVNum = 921, MaxHp = 18000 }, 0, 0);
            signpost.World.SetComponent(signpost.Entity, new SignpostComponent(7, "Owner", World.Clock.GetCurrentInstant()));
            var visualId = signpost.VisualId;

            await RunOneTickAsync(map);

            Assert.IsNull(map.GetNpcById((int)visualId));
            PacketAssert.AreEqual(new DiePacket { VisualType = VisualType.Npc, VisualId = visualId, TargetVisualType = VisualType.Npc, TargetId = visualId },
                map.LastPackets.OfType<DiePacket>().Single());
            PacketAssert.AreEqual(new OutPacket { VisualType = VisualType.Npc, VisualId = visualId },
                map.LastPackets.OfType<OutPacket>().Single());
            await map.DisposeAsync();
        }

        [TestMethod]
        public async Task AnEmptyMapStepsRarelyUntilSomebodyArrives()
        {
            TimerCallback? step = null;
            object? state = null;
            var changes = Channel.CreateUnbounded<TimeSpan>();
            var timer = new Mock<ITimer>();
            timer.Setup(t => t.Change(It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()))
                .Callback((TimeSpan due, TimeSpan _) => changes.Writer.TryWrite(due)).Returns(true);
            var time = new Mock<TimeProvider>();
            time.Setup(t => t.CreateTimer(It.IsAny<TimerCallback>(), It.IsAny<object?>(), MapLifeLoop.TickLength, MapLifeLoop.TickLength))
                .Callback((TimerCallback callback, object? given, TimeSpan _, TimeSpan _) => (step, state) = (callback, given))
                .Returns(timer.Object);
            using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var map = new MapInstance(new GameObject.Map.Map { MapId = 0, NameI18NKey = "testMap", Data = new byte[] { 2, 0, 2, 0, 0, 0, 0, 0 } },
                Guid.NewGuid(), false, MapInstanceType.NormalInstance,
                NullLogger<MapInstance>.Instance, TestLocalizers.Log, World.Clock, World.MapChangeService,
                World.SessionGroupFactory, World.SessionRegistry, time: time.Object);
            await map.StartLifeAsync();

            step.NotNull()(state);
            Assert.AreEqual(MapLifeLoop.SleepingTickLength, await changes.Reader.ReadAsync(patience.Token));

            map.IsSleeping = false;
            Assert.AreEqual(MapLifeLoop.TickLength, await changes.Reader.ReadAsync(patience.Token));
            await map.DisposeAsync();
        }

        private Arch.Core.Entity DropExpiredItem(MapInstance map, long visualId) =>
            map.EcsWorld.CreateMapItem(visualId, 1012, 1, map.MapInstanceId, 0, 0, null,
                World.Clock.GetCurrentInstant() - MapItemDespawnSystem.Lifetime, Guid.NewGuid(), null);

        // A dead monster due now comes back on the first tick, after the item step of that tick.
        private async Task RunOneTickAsync(MapInstance map)
        {
            map.LoadMonsters(new List<MapMonsterDto> { new() { MapMonsterId = 1, VNum = 1 } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { new() { NpcMonsterVNum = 1, MaxHp = 10 } }));
            var monster = map.GetMonsterById(1).NotNull();
            monster.Hp = 0;
            monster.IsAlive = false;
            monster.RespawnAt = World.Clock.GetCurrentInstant();
            map.IsSleeping = false;
            await map.StartLifeAsync();

            for (var waited = 0; !monster.IsAlive && waited < 100; waited++)
            {
                await Task.Delay(50);
            }

            Assert.IsTrue(monster.IsAlive, "the map never ticked");
        }

        [TestMethod]
        public async Task AMapStartedFromAnotherMapsWorkTicksWhileThatWorkRuns()
        {
            var map = NewMap();
            var entry = NewMap();
            map.LoadMonsters(new List<MapMonsterDto> { new() { MapMonsterId = 1, VNum = 1 } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { new() { NpcMonsterVNum = 1, MaxHp = 10 } }));
            var monster = map.GetMonsterById(1).NotNull();
            monster.Hp = 0;
            monster.IsAlive = false;
            monster.RespawnAt = World.Clock.GetCurrentInstant();
            map.IsSleeping = false;
            var tickedWhileHeld = false;
            using var stop = new CancellationTokenSource();
            try
            {
                await entry.Executor.RunAsync(async () =>
                {
                    await map.StartLifeAsync();
                    var respawned = Task.Run(async () =>
                    {
                        while (!monster.IsAlive)
                        {
                            await Task.Delay(50, stop.Token);
                        }
                    });
                    tickedWhileHeld = await Task.WhenAny(respawned, Task.Delay(TimeSpan.FromSeconds(5))) == respawned;
                });
            }
            finally
            {
                await stop.CancelAsync();
                await map.DisposeAsync();
                await entry.DisposeAsync();
            }

            Assert.IsTrue(tickedWhileHeld, "the map never ticked while the work that started it ran");
        }

        [TestMethod]
        public async Task AnAddedMapTakesItsMapsWorldPortals()
        {
            await World.PortalDao.TryInsertOrUpdateAsync(new PortalDto
            {
                PortalId = 9100, SourceMapId = 0, SourceX = 1, SourceY = 1, DestinationMapId = 1, DestinationX = 2,
                DestinationY = 2, Type = PortalType.MapPortal,
            }).OrThrowAsync();
            var map = NewMap();

            await World.MapInstanceGeneratorService.AddMapInstanceAsync(map);

            Assert.AreEqual(9100, map.Portals.Single().PortalId);
        }

        [TestMethod]
        public async Task AMapAddedWithoutMapPortalsHasNone()
        {
            await World.PortalDao.TryInsertOrUpdateAsync(new PortalDto
            {
                PortalId = 9100, SourceMapId = 0, SourceX = 1, SourceY = 1, DestinationMapId = 1, DestinationX = 2,
                DestinationY = 2, Type = PortalType.MapPortal,
            }).OrThrowAsync();
            var map = NewMap();

            await World.MapInstanceGeneratorService.AddMapInstanceAsync(map, withMapPortals: false);

            Assert.AreEqual(0, map.Portals.Count);
            Assert.AreSame(map, World.GetMap(map.MapInstanceId));
        }

        [TestMethod]
        public async Task RemovingAMapStopsItsLifeAndReleasesItsWorld()
        {
            var map = NewMap();
            await World.MapInstanceGeneratorService.AddMapInstanceAsync(map);
            await map.StartLifeAsync();
            var item = map.EcsWorld.CreateMapItem(1, 1012, 1, map.MapInstanceId, 0, 0, null, Instant.MinValue,
                Guid.NewGuid(), null);

            await World.MapInstanceGeneratorService.RemoveMapAsync(map.MapInstanceId);

            Assert.IsTrue(map.Executor.IsClosed);
            Assert.IsFalse(map.EcsWorld.IsAlive(item));
        }

        [TestMethod]
        [DataRow(false, false)]
        [DataRow(false, true)]
        [DataRow(true, false)]
        [DataRow(true, true)]
        public async Task APlayerOnTheWayOutIsLetFinishBeforeTheMapGoes(bool goesWithItsOwner, bool startsLeavingDuringTheKick)
        {
            var mapChange = new Mock<IMapChangeService>();
            var owner = goesWithItsOwner ? await World.CreateSessionAsync() : null;
            var visitor = await World.CreateSessionAsync();
            var map = new MapInstance(World.GetBaseMap(1).Map, Guid.NewGuid(), false, MapInstanceType.NormalInstance,
                NullLogger<MapInstance>.Instance, TestLocalizers.Log, World.Clock, mapChange.Object,
                World.SessionGroupFactory, World.SessionRegistry);
            await World.MapInstanceGeneratorService.AddMapInstanceAsync(map);
            World.SessionRegistry.UpdateCharacter(visitor.ConnectedChannel.Id, visitor.Character.CharacterId, map.MapInstanceId);
            visitor.Character.IsDisconnecting = !startsLeavingDuringTheKick;
            mapChange.Setup(m => m.ChangeMapAsync(visitor, It.IsAny<short?>(), It.IsAny<short?>(), It.IsAny<short?>()))
                .Callback(() => visitor.Character.IsDisconnecting = true).Returns(Task.CompletedTask);

            var removal = World.MapInstanceGeneratorService.RemoveMapAsync(map.MapInstanceId, owner);
            await Task.Delay(100);

            Assert.IsFalse(removal.IsCompleted, "the removal waits for the visitor");
            Assert.IsFalse(map.Executor.IsClosed);

            visitor.Character.IsDisconnecting = false;
            await visitor.OnDisconnectedAsync();
            await removal;

            Assert.IsTrue(map.Executor.IsClosed);
        }

        [TestMethod]
        public async Task OnlyOnePickerClaimsAnItem()
        {
            var map = NewMap();
            for (var round = 0; round < 2_000; round++)
            {
                map.EcsWorld.CreateMapItem(round, 1012, 1, map.MapInstanceId, 0, 0, null, Instant.MinValue,
                    Guid.NewGuid(), null);
                using var start = new Barrier(4);
                var visualId = round;
                var claims = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() =>
                {
                    start.SignalAndWait();
                    try
                    {
                        return map.TryRemoveMapItem(visualId);
                    }
                    catch (Exception)
                    {
                        return false;
                    }
                })));

                Assert.AreEqual(1, claims.Count(claimed => claimed), $"round {round}");
            }

            await map.DisposeAsync();
        }

        [TestMethod]
        public async Task WorkOnAMapRunsOneItemAtATime()
        {
            var map = NewMap();
            var inside = 0;
            var overlapped = false;

            await Task.WhenAll(Enumerable.Range(0, 200).Select(_ => Task.Run(() => map.Executor.RunAsync(async () =>
            {
                if (Interlocked.Increment(ref inside) > 1)
                {
                    overlapped = true;
                }

                await Task.Yield();
                Interlocked.Decrement(ref inside);
            }))));

            Assert.IsFalse(overlapped);
            await map.DisposeAsync();
        }

        [TestMethod]
        public async Task WorkAlreadyOnAMapCanAskForItAgain()
        {
            var map = NewMap();
            var ran = false;

            var nested = map.Executor.RunAsync(() => map.Executor.RunAsync(() =>
            {
                ran = true;
                return Task.CompletedTask;
            }));

            Assert.AreSame(nested, await Task.WhenAny(nested, Task.Delay(TimeSpan.FromSeconds(5))));
            Assert.IsTrue(ran);
            await map.DisposeAsync();
        }

        [TestMethod]
        public async Task TwoMapsTakenInOppositeOrdersDoNotDeadlock()
        {
            var first = NewMap();
            var second = NewMap();

            var both = Task.WhenAll(Enumerable.Range(0, 200).Select(i => Task.Run(() =>
                i % 2 == 0
                    ? MapExecutor.RunExclusiveAsync(first.Executor, second.Executor, () => Task.Delay(1))
                    : MapExecutor.RunExclusiveAsync(second.Executor, first.Executor, () => Task.Delay(1)))));

            Assert.AreSame(both, await Task.WhenAny(both, Task.Delay(TimeSpan.FromSeconds(30))));
            await first.DisposeAsync();
            await second.DisposeAsync();
        }

        [TestMethod]
        public async Task AMapCanBeDisposedFromItsOwnTick()
        {
            var map = NewMap();

            var disposing = map.Executor.RunAsync(() => map.DisposeAsync().AsTask());

            Assert.AreSame(disposing, await Task.WhenAny(disposing, Task.Delay(TimeSpan.FromSeconds(5))));
            Assert.IsTrue(map.Executor.IsClosed);
        }
    }
}
