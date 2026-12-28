//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Arch.Core;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NodaTime.Testing;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapChangeService.Arrival;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Networking;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.MapChangeService
{
    [TestClass]
    public class MapChangeConcurrencyTests
    {
        private TestWorld World;
        private static readonly QueryDescription Players = new QueryDescription().WithAll<PlayerComponent>();

        private ClientSession _session;
        private MapInstance _start;
        private MapInstance _first;
        private MapInstance _second;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _start = World.GetBaseMap(0);
            _first = World.GetBaseMap(1);
            _second = World.GetMap(World.MinilandId);
        }

        private Task ChangeMapAsync(MapInstance to) =>
            World.MapChangeService.ChangeMapInstanceAsync(_session, to.MapInstanceId, 1, 1);

        private int PlayerEntities() =>
            new[] { _start, _first, _second }.Sum(map => map.EcsWorld.Exclusive(w => w.CountEntities(in Players)));

        private static bool IsMapScoped(Type type) => type.GetInterfaces()
            .Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IMapScopedComponent<>));

        private static System.Collections.Generic.Dictionary<Type, object> Components(PlayerComponentBundle character) =>
            character.World.Exclusive(w => w.GetAllComponents(character.Entity))
                .OfType<object>()
                .ToDictionary(component => component.GetType());

        [TestMethod]
        public void AMapChangeKeepsEveryComponentOfThePlayer()
        {
            _session.Character.Gold = 1234;
            var before = Components(_session.Character);

            Assert.IsTrue(GameObject.Services.MapChangeService.MapChangeService.MovePlayer(_session, _session.Character.MapInstance, _first, null, null));

            var after = Components(_session.Character);
            CollectionAssert.AreEquivalent(before.Keys.ToList(), after.Keys.ToList());
            var placedByTheMove = new[] { typeof(PositionComponent), typeof(VisualComponent), typeof(PlayerContextComponent) };
            foreach (var type in before.Keys.Where(type => !IsMapScoped(type) && !placedByTheMove.Contains(type)))
            {
                Assert.AreEqual(before[type], after[type], type.Name);
            }
        }

        [TestMethod]
        public async Task ANoticeSentWithAMapChangeFromAnotherMapComesAfterTheArrival()
        {
            var notice = I18NPackets.Infoi(Game18NConstString.KickOwnerClosedTheMiniland);

            await _second.Executor.RunAsync(() => World.MapChangeService.ChangeMapAsync(_session, 1, 1, 1, notice));

            for (var i = 0; i < 300 && !_session.LastPackets.Contains(notice); i++)
            {
                await Task.Delay(10);
            }

            var packets = _session.LastPackets.ToList();
            var arrival = packets.FindLastIndex(p => p is AtPacket);
            Assert.IsTrue(arrival >= 0);
            Assert.IsTrue(packets.IndexOf(notice) > arrival);
            Assert.AreSame(_first, _session.Character.MapInstance);
        }

        [TestMethod]
        public async Task APlayerSentAwayTwiceLeavesOnce()
        {
            var notice = I18NPackets.Infoi(Game18NConstString.KickOwnerClosedTheMiniland);
            using (await _session.PacketLock.AcquireAsync())
            {
                await _second.Executor.RunAsync(async () =>
                {
                    await World.MapChangeService.ChangeMapAsync(_session, 1, 1, 1, notice);
                    await World.MapChangeService.ChangeMapAsync(_session, 1, 1, 1, notice);
                });
            }

            await Eventually.TrueAsync(() => _session.LastPackets.Contains(notice));
            await Task.Delay(200);

            Assert.AreEqual(1, _session.LastPackets.Count(p => p == notice));
        }

        [TestMethod]
        public async Task SomebodyWhoLeftTheRoomBeforeTheirTurnIsNotTakenAlong()
        {
            await ChangeMapAsync(_first);
            _session.LastPackets.Clear();

            await World.MapChangeService.ChangeMapInstanceFromAsync(_session, _start.MapInstanceId, _first.MapInstanceId, 2, 2);

            Assert.AreEqual(_first.MapInstanceId, _session.Character.MapInstanceId);
            Assert.AreEqual(0, _session.LastPackets.Count);
        }

        [TestMethod]
        public async Task MapScopedStateStartsOverOnTheNewMap()
        {
            _session.Character.HasTeleportMark = true;
            _session.Character.TeleportMarkX = 7;

            await ChangeMapAsync(_first);

            Assert.AreEqual(TeleportMarkComponent.Fresh, (TeleportMarkComponent)_session.Character);
        }

        [TestMethod]
        public async Task ABundleTakenBeforeAMapChangeFollowsThePlayer()
        {
            var before = _session.Character;

            await ChangeMapAsync(_first);

            Assert.AreSame(_first.EcsWorld, before.World);
            Assert.AreEqual(_session.Character.Entity, before.Entity);
            Assert.IsFalse(before.HasLeft);
        }

        [TestMethod]
        public async Task AnOldHandleOfADisconnectedPlayerReadsNothing()
        {
            var oldWorld = _session.Character.World;
            var oldEntity = _session.Character.Entity;
            await ChangeMapAsync(_first);
            _first.EcsWorld.DestroyEntity(_session.Character.Entity);

            Assert.IsNull(oldWorld.TryGetComponent<HealthComponent>(oldEntity));
        }

        [TestMethod]
        public async Task TwoMapChangesAtOnceMoveThePlayerOnce()
        {
            for (var round = 0; round < 50; round++)
            {
                await Task.WhenAll(
                    Task.Run(() => ChangeMapAsync(_first)),
                    Task.Run(() => ChangeMapAsync(_second)));

                Assert.IsTrue(_session.HasPlayerEntity, $"round {round}: the player lost their character");
                Assert.AreEqual(1, PlayerEntities(), $"round {round}");
            }
        }

        [TestMethod]
        public async Task TheCharacterStaysReadableWhileThePlayerChangesMap()
        {
            using var stop = new CancellationTokenSource();
            var failures = 0;
            var reader = Task.Run(() =>
            {
                while (!stop.IsCancellationRequested)
                {
                    try
                    {
                        _ = _session.Character.Hp;
                    }
                    catch (InvalidOperationException)
                    {
                        Interlocked.Increment(ref failures);
                    }
                }
            });

            for (var round = 0; round < 50; round++)
            {
                await ChangeMapAsync(round % 2 == 0 ? _first : _second);
            }

            await stop.CancelAsync();
            await reader;
            Assert.AreEqual(0, failures);
        }

        [TestMethod]
        public async Task WritesMadeDuringAMapChangeAreKept()
        {
            using var stop = new CancellationTokenSource();
            var lost = 0;
            var writer = Task.Run(() =>
            {
                long gold = 0;
                while (!stop.IsCancellationRequested)
                {
                    try
                    {
                        _session.Character.Gold = ++gold;
                        if (_session.Character.Gold < gold)
                        {
                            Interlocked.Increment(ref lost);
                        }
                    }
                    catch (InvalidOperationException)
                    {
                        gold--;
                    }
                }
            });

            for (var round = 0; round < 50; round++)
            {
                await ChangeMapAsync(round % 2 == 0 ? _first : _second);
            }

            await stop.CancelAsync();
            await writer;
            Assert.AreEqual(0, lost);
        }

        [TestMethod]
        public async Task AnEventPublishedBeforeAMapChangeSeesThePlayerAfterIt()
        {
            _session.Character.Hp = 42;
            var damaged = new EntityDamagedEvent(_session.Character, _session.Character, 1, false, 1, 2);

            await ChangeMapAsync(_first);

            Assert.AreEqual(42, damaged.Target.Hp);
            Assert.AreEqual(_first.MapInstanceId, damaged.Target.MapInstance.MapInstanceId);
        }

        [TestMethod]
        public async Task WhoLeavesWhileAPlayerArrivesIsNotShownToThem()
        {
            var leaver = await World.CreateSessionAsync();
            await World.MapChangeService.ChangeMapInstanceAsync(leaver, _first.MapInstanceId, 1, 1);

            await ArriveWhileAsync(() => World.MapChangeService.ChangeMapInstanceAsync(leaver, _second.MapInstanceId, 1, 1));

            Assert.IsFalse(IsShown(leaver));
        }

        [TestMethod]
        public async Task WhoArrivesWhileAPlayerArrivesIsShownToThem()
        {
            var other = await World.CreateSessionAsync();

            await ArriveWhileAsync(() => World.MapChangeService.ChangeMapInstanceAsync(other, _first.MapInstanceId, 1, 1));

            Assert.IsTrue(IsShown(other));
        }

        [TestMethod]
        public async Task WhoIsLoggingOutIsNotShownToAnArrivingPlayer()
        {
            var leaver = await World.CreateSessionAsync();
            await World.MapChangeService.ChangeMapInstanceAsync(leaver, _first.MapInstanceId, 1, 1);
            leaver.Character.IsDisconnecting = true;

            await ChangeMapAsync(_first);

            Assert.IsFalse(IsShown(leaver));
        }

        private bool IsShown(ClientSession other) =>
            _session.LastPackets.OfType<InPacket>().Any(p => p.VisualId == other.Character.CharacterId);

        private Task ArriveWhileAsync(Func<Task> meanwhile)
        {
            World.Inject(World.Create<IEnumerable<IMapArrivalStep>>().Append(new JustBeforeRegistering(meanwhile)));
            _session.LastPackets.Clear();
            return World.Create<GameObject.Services.MapChangeService.MapChangeService>()
                .ChangeMapInstanceAsync(_session, _first.MapInstanceId, 1, 1);
        }

        private sealed class JustBeforeRegistering(Func<Task> meanwhile) : IMapArrivalStep
        {
            public int Order => -1;

            public Task SendAsync(MapArrival arrival) => meanwhile();
        }

        [TestMethod]
        public void AMapWithSomebodyOnItDoesNotFallAsleep()
        {
            var clock = new FakeClock(Instant.FromUtc(2026, 1, 1, 0, 0));
            var map = new MapInstance(new Map.Map { MapId = 0, NameI18NKey = "testMap", Data = new byte[] { 2, 0, 2, 0, 0, 0, 0, 0 } },
                Guid.NewGuid(), false, MapInstanceType.NormalInstance,
                NullLogger<MapInstance>.Instance, TestLocalizers.Log, clock, World.MapChangeService,
                World.SessionGroupFactory, World.SessionRegistry);
            var sessions = new Mock<ISessionGroup>();
            map.Sessions = sessions.Object;

            // The last player leaves while somebody else arrives.
            map.IsSleeping = false;
            sessions.Setup(s => s.Remove(It.IsAny<IChannel>())).Returns(true);
            map.RemoveSession(Mock.Of<IChannel>());
            sessions.Setup(s => s.Count).Returns(1);
            clock.Advance(Duration.FromMinutes(1));

            Assert.IsFalse(map.IsSleeping);
            map.Dispose();
        }
    }
}
