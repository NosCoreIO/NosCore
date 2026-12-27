//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ScriptedInstanceService
{
    [TestClass]
    public class ScriptedInstanceRunStepTests
    {
        private const short Grunt = 58;
        private const short Villager = 60;
        private const short Unknown = 31999;
        private const short Item = 1012;

        private TestWorld World;
        private MapInstance _first;
        private MapInstance _second;

        private sealed class Script : InstanceScript
        {
            public Action<IInstanceRun>? Enter { get; init; }

            public Script() => Definition = new ScriptedInstanceDefinition { Id = 0 };

            public override void OnFirstEnter(IInstanceRun run) => Enter?.Invoke(run);
        }

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _first = Room();
            _second = Room();
        }

        private MapInstance Room() =>
            World.CreateTimeSpaceRoom();

        private async Task TheClearDelayPassesAsync(ScriptedInstanceRun run)
        {
            World.Clock.AdvanceSeconds(2);
            await run.TickAsync();
        }

        private ScriptedInstanceRun Run(IInstanceScript script, IInstanceRunHost? host = null, ILogger? logger = null) =>
            new(host ?? World.CreateTimeSpaceRunHost(new ScriptedInstance { ScriptedInstanceId = 1, MapId = 1, PositionX = 5, PositionY = 6, LevelMinimum = 1, Logic = script }),
                script,
                new Dictionary<int, MapInstance> { [1] = _first, [2] = _second },
                new NpcMonsterCatalog([new NpcMonsterDto { NpcMonsterVNum = Grunt, MaxHp = 10, IsHostile = true },
                    new NpcMonsterDto { NpcMonsterVNum = Villager, MaxHp = 10 }]),
                new RandomProvider(), World.Clock, World.Clock, World.SessionRegistry, World.Create<AggroService>(), World.Create<ItemThrowService>(),
                logger ?? NullLogger.Instance, World.LogLanguageLocalizer, World.GameLanguageLocalizer, TimeSpan.FromSeconds(30), World.ScriptVerbs);

        [TestMethod]
        public async Task APlacedNpcStandsOnItsCellOfThatRoomOnlyAsync()
        {
            var run = Run(new Script { Enter = r => r.PlaceNpc(2, Villager, new Spot(3, 2)) });

            await run.StartAsync();

            var npc = _second.EnumerateNpcs().Single();
            Assert.AreEqual(Villager, npc.VNum);
            Assert.AreEqual(((short)3, (short)2), (npc.PositionX, npc.PositionY));
            Assert.IsFalse(_first.EnumerateNpcs().Any());
            Assert.IsTrue(_second.LastPackets.OfType<InPacket>().Any(p => p.VisualId == npc.VisualId));
        }

        [TestMethod]
        public async Task AnNpcMissingFromTheDataIsNotPlacedAndTheRestOfTheStepGoesOnAsync()
        {
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.PlaceNpc(1, Unknown, new Spot(1, 1));
                    r.PlaceNpc(1, Villager, new Spot(2, 2));
                }
            });

            await run.StartAsync();

            Assert.AreEqual(Villager, _first.EnumerateNpcs().Single().VNum);
        }

        [TestMethod]
        public async Task OnlyTheLivingMonstersOfThatKindSpeakTheLineAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1)), new MonsterSpawn(Grunt, new Spot(2, 1)),
                    new MonsterSpawn(Villager, new Spot(3, 1)))
            });
            await run.StartAsync();
            var dead = _first.EnumerateMonsters().First(m => m.VNum == Grunt);
            dead.IsAlive = false;
            _first.LastPackets.Clear();

            run.Say(1, Grunt, Game18NConstString.EnemiesReinforcements);
            await run.TickAsync();

            var spoken = _first.LastPackets.OfType<SayiPacket>().ToList();
            Assert.AreEqual(1, spoken.Count);
            var speaker = _first.EnumerateMonsters().Single(m => m.VNum == Grunt && m.IsAlive);
            PacketAssert.AreEqual(speaker.GenerateSayi(SayColorType.Default, Game18NConstString.EnemiesReinforcements), spoken.Single());
        }

        [TestMethod]
        public async Task ThrownPilesLandNearTheSpotAndAreShownFlyingThereAsync()
        {
            var run = Run(new Script { Enter = r => r.Throw(2, new Spot(1, 1), 1, new ItemPile(Item, 2, 3)) });

            await run.StartAsync();

            var items = _second.GetMapItemBundles().ToList();
            Assert.AreEqual(2, items.Count);
            Assert.IsTrue(items.All(i => i.VNum == Item && i.Amount == 3));
            Assert.IsTrue(items.All(i => Math.Abs(i.PositionX - 1) <= 1 && Math.Abs(i.PositionY - 1) <= 1));
            var throws = _second.LastPackets.OfType<ThrowPacket>().ToList();
            Assert.AreEqual(2, throws.Count);
            Assert.IsTrue(throws.All(t => t.FromX == 1 && t.FromY == 1 && t.VNum == Item));
            CollectionAssert.AreEquivalent(items.Select(i => i.VisualId).ToList(), throws.Select(t => t.VisualId).ToList());
            Assert.IsFalse(_first.GetMapItemBundles().Any());
        }

        [TestMethod]
        public async Task ARoomIsClearedOnlyOnceItsLockerRunsOutAsync()
        {
            var run = Run(new Script { Enter = r => r.SetMonsterLocker(1, 1) });
            await run.StartAsync();
            Assert.IsFalse(run.WasCleared(1));

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await TheClearDelayPassesAsync(run);

            Assert.IsTrue(run.WasCleared(1));
            Assert.IsFalse(run.WasCleared(2));
        }

        [TestMethod]
        public async Task ARoomClockIsReadBackUntilItIsStoppedAsync()
        {
            var run = Run(new Script { Enter = r => r.StartRoomClock(2, TimeSpan.FromSeconds(60)) });
            Assert.IsNull(run.RoomClockOf(2));

            await run.StartAsync();

            Assert.AreEqual(new RoomClock(1, run.Elapsed + TimeSpan.FromSeconds(60)), run.RoomClockOf(2));
            Assert.IsNull(run.RoomClockOf(1));

            run.StopRoomClock(2);
            Assert.IsNull(run.RoomClockOf(2));
            run.StartRoomClock(2, TimeSpan.FromSeconds(10));
            Assert.AreEqual(2, run.RoomClockOf(2)?.Start);
        }

        [TestMethod]
        public async Task ACountdownShowsTheTimeSpaceTimerInThatRoomAsync()
        {
            var run = Run(new Script { Enter = r => r.ShowCountdown(2, TimeSpan.FromSeconds(5)) });

            await run.StartAsync();

            PacketAssert.AreEqual(new EventPacket { Type = EventPacketType.TSTimer, Parameter = 50, SecondParameter = 50 },
                _second.LastPackets.OfType<EventPacket>().Single());
            Assert.IsFalse(_first.LastPackets.OfType<EventPacket>().Any(p => p.Type == EventPacketType.TSTimer));
        }

        [TestMethod]
        public async Task ADroppedWaveIsHandedToTheHostWithItsRoomAsync()
        {
            var host = new Mock<IInstanceRunHost> { CallBase = true };
            host.SetupGet(h => h.Name).Returns("test");
            host.Setup(h => h.DropWaveAsync(It.IsAny<MapInstance>(), It.IsAny<byte>())).Returns(Task.CompletedTask);
            var run = Run(new Script { Enter = r => r.DropWave(2, 3) }, host.Object);

            await run.StartAsync();

            host.Verify(h => h.DropWaveAsync(_second, 3), Times.Once);
        }

        [TestMethod]
        public async Task AStepForARoomThatIsGoneIsSkippedWithoutAnErrorAndTheRestGoesOnAsync()
        {
            var logger = new Mock<ILogger>();
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.PlaceNpc(2, Villager, new Spot(3, 2));
                    r.PlaceNpc(1, Villager, new Spot(3, 2));
                }
            }, logger: logger.Object);
            await _second.DisposeAsync();

            await run.StartAsync();

            Assert.AreEqual(Villager, _first.EnumerateNpcs().Single().VNum);
            logger.Verify(l => l.Log(LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Never);
        }
    }
}
