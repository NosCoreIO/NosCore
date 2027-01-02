//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Interfaces;
using NodaTime;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Handlers.TimeSpace;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ClientPackets.Instance;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.Portals;
using NosCore.Packets.ServerPackets.TimeSpaces;
using NosCore.Shared.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Tests.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ScriptedInstanceService
{
    [TestClass]
    public class ScriptedInstanceRunTests
    {
        private TestWorld World;
        private const long Scorer = 1000001;
        private const short Grunt = 58;
        private const short Sheep = 9;
        private const short Boss = 59;
        private const short Sturdy = 61;
        private const short Villager = 60;
        private const short LevelSixMonster = 54;
        private const short LevelNineMonster = 96;
        private const short LevelTenMonster = 129;
        private const short LevelTwentySevenMonster = 72;
        private const short LevelThirtyThreeMonster = 65;

        private sealed class Script : InstanceScript
        {
            public Action<IInstanceRun>? Enter { get; init; }
            public Action<IInstanceRun, int>? Cleared { get; init; }
            public Action<IInstanceRun>? Timeout { get; init; }
            public Action<IInstanceRun, int>? Exit { get; init; }
            public Action<IInstanceRun>? Button { get; init; }
            public List<string> Calls { get; } = [];

            public Script(byte id = 0, params InstanceObjective[] objectives) =>
                Definition = new ScriptedInstanceDefinition { Id = id, Objectives = objectives };

            public Script(ScriptedInstanceDefinition definition) => Definition = definition;

            public override void OnFirstEnter(IInstanceRun run)
            {
                Calls.Add("enter");
                Enter?.Invoke(run);
            }

            public override void OnMonsterKilled(IInstanceRun run, int room, short vNum) =>
                Calls.Add($"killed({room},{vNum})");

            public override void OnRoomCleared(IInstanceRun run, int room)
            {
                Calls.Add($"cleared({room})");
                Cleared?.Invoke(run, room);
            }

            public override void OnRoomEntered(IInstanceRun run, int room) => Calls.Add($"entered({room})");

            public override void OnExitReached(IInstanceRun run, int room)
            {
                Calls.Add($"exit({room})");
                Exit?.Invoke(run, room);
            }

            public override void OnDialogClosed(IInstanceRun run, int room, int dialog) =>
                Calls.Add($"closed({room},{dialog})");

            public override void OnItemCollected(IInstanceRun run, int room, short vNum) =>
                Calls.Add($"collected({room},{vNum})");

            public override void OnButtonUsed(IInstanceRun run, int room, int button) => Button?.Invoke(run);

            public override void OnTimeout(IInstanceRun run)
            {
                Calls.Add("timeout");
                Timeout?.Invoke(run);
            }
        }

        private sealed class TalkingGruntScript : TimeSpaceScript
        {
            public TalkingGruntScript() : base(1, LanguageKey.TIMESPACE_1_TITLE) =>
                Room(2004, 0, 0).Spawn(Monster(Grunt).At(1, 1).Talk(6028));
        }

        private sealed class LevelledScript : TimeSpaceScript
        {
            public LevelledScript() : base(1, LanguageKey.TIMESPACE_1_TITLE)
            {
                MonsterLevel(LevelTwentySevenMonster, 18);
                Room(2004, 0, 0).Spawn(
                    Monster(LevelTwentySevenMonster).At(1, 1).FallsAt(70),
                    Monster(LevelTwentySevenMonster).At(2, 2).Level(20),
                    Monster(LevelTenMonster).At(3, 3));
            }
        }

        private sealed class LobbyScript : TimeSpaceScript
        {
            public LobbyScript() : base(1, LanguageKey.TIMESPACE_1_TITLE)
            {
                Clock(TimeSpan.FromSeconds(300));
                OnStart(r => r.Say(LanguageKey.TIMESPACE_LOBBY));
                Room(2004, 3, 11).OnEnter(r => r
                    .Say(Game18NConstString.MissionStartWhenEnterFirstRoom)
                    .Dialog(8004));
            }
        }

        private MapInstance _first;
        private MapInstance _second;
        private IInstanceRunHost? _host;
        private readonly Mock<IGameEventDispatcher> _gameEvents = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.Inject(_gameEvents.Object);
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

        private ScriptedInstanceRun Run(IInstanceScript script, TimeSpan? timeout = null, ILogger? logger = null) =>
            new(_host ?? World.CreateTimeSpaceRunHost(new ScriptedInstance { ScriptedInstanceId = 1, MapId = 1, PositionX = 5, PositionY = 6, LevelMinimum = 1, Logic = script }),
                script,
                new Dictionary<int, MapInstance> { [1] = _first, [2] = _second },
                new NpcMonsterCatalog([new NpcMonsterDto { NpcMonsterVNum = Grunt, MaxHp = 10, IsHostile = true },
                    new NpcMonsterDto { NpcMonsterVNum = Sturdy, MaxHp = 11, IsHostile = true },
                    new NpcMonsterDto { NpcMonsterVNum = Villager, MaxHp = 10, Speed = 5 },
                    new NpcMonsterDto { NpcMonsterVNum = Sheep, Level = 7, MaxHp = 285, MaxMp = 45, CanCatch = true, BaseStarRating = 1, CanWalk = true },
                    new NpcMonsterDto { NpcMonsterVNum = LevelSixMonster, MaxHp = 10, IsHostile = true, Level = 6 },
                    new NpcMonsterDto { NpcMonsterVNum = LevelNineMonster, MaxHp = 10, IsHostile = true, Level = 9 },
                    new NpcMonsterDto { NpcMonsterVNum = LevelTenMonster, MaxHp = 10, IsHostile = true, Level = 10 },
                    new NpcMonsterDto { NpcMonsterVNum = LevelTwentySevenMonster, MaxHp = 10, IsHostile = true, Level = 27 },
                    new NpcMonsterDto { NpcMonsterVNum = LevelThirtyThreeMonster, MaxHp = 10, IsHostile = true, Level = 33 }]),
                new RandomProvider(), World.Clock, World.Clock, World.SessionRegistry, World.Create<AggroService>(), World.Create<GameObject.Services.MapItemGenerationService.ItemThrowService>(),
                logger ?? NullLogger.Instance, World.LogLanguageLocalizer, World.GameLanguageLocalizer,
                timeout ?? TimeSpan.FromSeconds(30), World.ScriptVerbs);

        [TestMethod]
        public async Task TheFirstEntryRunsTheScriptOnlyOnceAsync()
        {
            var script = new Script();
            var run = Run(script);

            await run.StartAsync();
            await run.StartAsync();

            CollectionAssert.AreEqual(new[] { "enter" }, script.Calls);
        }

        [TestMethod]
        public async Task TheFirstPlayerToFinishEnteringStartsTheScriptAsync()
        {
            var script = new Script();
            var run = Run(script);
            var session = await World.CreateSessionAsync();

            await run.EnteredAsync(session, _first.MapInstanceId);
            await run.EnteredAsync(session, _second.MapInstanceId);

            Assert.AreEqual(1, script.Calls.Count(s => s == "enter"));
        }

        [TestMethod]
        public async Task AMessageWithANumberCarriesItAsItsArgumentAsync()
        {
            var run = Run(new Script { Enter = r => r.Message(Game18NConstString.TimeSpaceCompleted, 30) });

            await run.StartAsync();

            var told = _first.LastPackets.OfType<MsgiPacket>().Single(packet => packet.Message == Game18NConstString.TimeSpaceCompleted);
            Assert.AreEqual(4, told.ArgumentType);
            Assert.AreEqual(30L, Convert.ToInt64(told.Game18NArguments.First()));
        }

        [TestMethod]
        public async Task AServerTextMessageReachesEachPlayerInTheirLanguageAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            session.Account.Language = RegionType.FR;
            Mock.Get(World.GameLanguageLocalizer)
                .Setup(x => x[LanguageKey.TIMESPACE_STRIKE_CENTRE_FLOOR, RegionType.FR, It.Is<object[]>(a => a.Length == 1 && (int)a[0] == 2)])
                .Returns(new LocalizedString("TIMESPACE_STRIKE_CENTRE_FLOOR", "Centre de grève, étage 2"));
            var run = Run(new Script { Enter = r => r.Message(LanguageKey.TIMESPACE_STRIKE_CENTRE_FLOOR, 2) });

            await run.StartAsync();

#pragma warning disable CS0618
            PacketAssert.AreEqual(new MsgPacket { Type = MessageType.Default, Message = "Centre de grève, étage 2" },
                session.LastPackets.OfType<MsgPacket>().Single());
#pragma warning restore CS0618
        }

        [TestMethod]
        public async Task ARoomMessageIsShownOnlyInThatRoomAsync()
        {
            var run = Run(new Script { Enter = r => r.Message(2, Game18NConstString.EnemiesReinforcements) });

            await run.StartAsync();

            Assert.IsTrue(_second.LastPackets.OfType<MsgiPacket>().Any(packet => packet.Message == Game18NConstString.EnemiesReinforcements));
            Assert.IsFalse(_first.LastPackets.OfType<MsgiPacket>().Any(packet => packet.Message == Game18NConstString.EnemiesReinforcements));
        }

        [TestMethod]
        public async Task ARoomServerTextMessageReachesOnlyThePlayersInThatRoomAsync()
        {
            var inside = await PlayerInFirstRoomAsync();
            var elsewhere = await PlayerInRoomAsync(_second);
            Mock.Get(World.GameLanguageLocalizer)
                .Setup(x => x[LanguageKey.TIMESPACE_STRIKE_CENTRE_FLOOR, It.IsAny<RegionType>(), It.IsAny<object[]>()])
                .Returns(new LocalizedString("TIMESPACE_STRIKE_CENTRE_FLOOR", "Centre floor"));
            var run = Run(new Script { Enter = r => r.Message(1, LanguageKey.TIMESPACE_STRIKE_CENTRE_FLOOR, 2) });

            await run.StartAsync();

#pragma warning disable CS0618
            PacketAssert.AreEqual(new MsgPacket { Type = MessageType.Default, Message = "Centre floor" },
                inside.LastPackets.OfType<MsgPacket>().Single());
            Assert.IsFalse(elsewhere.LastPackets.OfType<MsgPacket>().Any());
#pragma warning restore CS0618
        }

        [TestMethod]
        public async Task ARoomObjectiveShowsInThePanelOfThePlayersInTheRoomAsync()
        {
            var inside = await PlayerInFirstRoomAsync();
            var elsewhere = await PlayerInRoomAsync(_second);
            ObjectiveText("Élimine tous les ennemis !");
            var run = Run(new Script { Enter = r => r.Objective(1, LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES) });

            await run.StartAsync();

            PacketAssert.AreEqual(new SinfoPacket { Message = "Élimine tous les ennemis !" },
                inside.LastPackets.OfType<SinfoPacket>().Single());
            Assert.IsFalse(elsewhere.LastPackets.OfType<SinfoPacket>().Any());
        }

        [TestMethod]
        public async Task ARoomObjectiveMarksTheRoomsMissionStartedAfterItsTextAsync()
        {
            var inside = await PlayerInFirstRoomAsync();
            var elsewhere = await PlayerInRoomAsync(_second);
            ObjectiveText("Élimine tous les ennemis !");
            var run = Run(new Script(3) { Enter = r => r.Objective(1, LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES) });

            await run.StartAsync();

            var packets = inside.LastPackets.ToList();
            var started = packets.FindIndex(p => p is RsfmPacket);
            Assert.IsTrue(started > packets.FindIndex(p => p is SinfoPacket));
            PacketAssert.AreEqual(new RsfmPacket { TimeSpaceId = 3, Type = RsfmPacketType.RoomMissionStarted, Width = 0, Height = 0 },
                (RsfmPacket?)packets[started]);
            Assert.IsFalse(elsewhere.LastPackets.OfType<RsfmPacket>().Any());
        }

        [TestMethod]
        public async Task AMissionWithoutTextEmptiesThePanelThenMarksTheMissionStartedAsync()
        {
            var inside = await PlayerInFirstRoomAsync();
            var elsewhere = await PlayerInRoomAsync(_second);
            var run = Run(new Script(3) { Enter = r => r.Objective(1) });

            await run.StartAsync();

            var packets = inside.LastPackets.ToList();
            var text = packets.FindIndex(p => p is SinfoPacket);
            var started = packets.FindIndex(p => p is RsfmPacket);
            PacketAssert.AreEqual(new SinfoPacket { Message = string.Empty }, (SinfoPacket?)packets[text]);
            Assert.IsTrue(started > text);
            PacketAssert.AreEqual(new RsfmPacket { TimeSpaceId = 3, Type = RsfmPacketType.RoomMissionStarted, Width = 0, Height = 0 },
                (RsfmPacket?)packets[started]);
            Assert.IsFalse(elsewhere.LastPackets.OfType<RsfmPacket>().Any());
        }

        [TestMethod]
        public async Task AMissionWithoutTextLeavesNothingToShowOnReturnAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var run = Run(new Script { Enter = r => r.Objective(1) });
            await run.EnteredAsync(session, _first.MapInstanceId);

            Move(session, _second);
            await run.EnteredAsync(session, _second.MapInstanceId);
            Move(session, _first);
            await run.EnteredAsync(session, _first.MapInstanceId);

            Assert.AreEqual(1, session.LastPackets.OfType<SinfoPacket>().Count());
        }

        [TestMethod]
        public async Task ClearingTheRoomEmptiesTheObjectivePanelAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            ObjectiveText("Élimine tous les ennemis !");
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.SetMonsterLocker(1, 1);
                    r.Objective(1, LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES);
                }
            });
            await run.StartAsync();

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await TheClearDelayPassesAsync(run);

            PacketAssert.AreEqual(new SinfoPacket { Message = string.Empty },
                session.LastPackets.OfType<SinfoPacket>().Last());
        }

        [TestMethod]
        public async Task KillingAWaveInATimedRoomKeepsItsObjectiveAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            ObjectiveText("Élimine tous les ennemis !");
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.StartRoomClock(1, TimeSpan.FromMinutes(3));
                    r.SetMonsterLocker(1, 1);
                    r.Objective(1, LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES);
                }
            });
            await run.StartAsync();

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);

            PacketAssert.AreEqual(new SinfoPacket { Message = "Élimine tous les ennemis !" },
                session.LastPackets.OfType<SinfoPacket>().Last());
        }

        [TestMethod]
        public async Task TheObjectiveFollowsThePlayerBetweenRoomsAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            ObjectiveText("Élimine tous les ennemis !");
            var run = Run(new Script { Enter = r => r.Objective(1, LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES) });
            await run.EnteredAsync(session, _first.MapInstanceId);

            Move(session, _second);
            await run.EnteredAsync(session, _second.MapInstanceId);
            PacketAssert.AreEqual(new SinfoPacket { Message = string.Empty },
                session.LastPackets.OfType<SinfoPacket>().Last());

            Move(session, _first);
            await run.EnteredAsync(session, _first.MapInstanceId);
            PacketAssert.AreEqual(new SinfoPacket { Message = "Élimine tous les ennemis !" },
                session.LastPackets.OfType<SinfoPacket>().Last());
            Assert.AreEqual(3, session.LastPackets.OfType<SinfoPacket>().Count());
            Assert.AreEqual(2, session.LastPackets.OfType<RsfmPacket>().Count(s => s.Type == RsfmPacketType.RoomMissionStarted));
        }

        private void ObjectiveText(string text) =>
            Mock.Get(World.GameLanguageLocalizer)
                .Setup(x => x[LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES, It.IsAny<RegionType>()])
                .Returns(new LocalizedString("TIMESPACE_GOAL_KILL_ALL_ENEMIES", text));

        [TestMethod]
        public async Task SummonedMonstersAppearInTheirRoomAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.Summon(2, new MonsterSpawn(Grunt, new Spot(1, 1)), new MonsterSpawn(Grunt, new Spot(2, 1)))
            });

            await run.StartAsync();

            Assert.AreEqual(0, _first.EnumerateMonsters().Count());
            Assert.AreEqual(2, _second.EnumerateMonsters().Count());
            Assert.AreEqual(2, _second.EnumerateMonsters().Select(s => s.VisualId).Distinct().Count());
            Assert.IsTrue(_second.EnumerateMonsters().All(s => s.IsHostile));
        }

        [TestMethod]
        public async Task MonstersComeInAtTheLevelTheScriptGivesThem()
        {
            await Run(new LevelledScript()).StartAsync();

            CollectionAssert.AreEqual(new[] { (18, 70), (20, 0), (10, 0) },
                _first.EnumerateMonsters().OrderBy(m => m.PositionX).Select(m => ((int)m.Level, (int)m.FallsAtPercent)).ToArray());
        }

        [TestMethod]
        public async Task ASummonWaitsForWorkAlreadyOnTheRoomAsync()
        {
            var run = Run(new Script { Enter = r => r.Summon(2, new MonsterSpawn(Grunt, new Spot(1, 1))) });
            var release = new TaskCompletionSource();
            var entered = new TaskCompletionSource();
            var holder = _second.Executor.RunAsync(async () =>
            {
                entered.SetResult();
                await release.Task;
            });
            await entered.Task;

            var start = run.StartAsync();
            await Task.Delay(50);
            var countWhileHeld = _second.EnumerateMonsters().Count();
            release.SetResult();
            await Task.WhenAll(holder, start);

            Assert.AreEqual(0, countWhileHeld);
            Assert.AreEqual(1, _second.EnumerateMonsters().Count());
        }

        [TestMethod]
        public async Task AFailingStepDoesNotCostTheOthersAsync()
        {
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1)));
                    r.Summon(2, new MonsterSpawn(Grunt, new Spot(1, 1)));
                }
            });
            await _first.Executor.CloseAsync();

            await run.StartAsync();

            Assert.AreEqual(0, _first.EnumerateMonsters().Count());
            Assert.AreEqual(1, _second.EnumerateMonsters().Count());
        }

        [TestMethod]
        public async Task AFailingStepIsCountedAsAScriptedInstanceFailureAsync()
        {
            using var failures = new FailureCounter("scripted_instance");
            var host = new Mock<IInstanceRunHost> { CallBase = true };
            host.SetupGet(h => h.Name).Returns("test");
            host.Setup(h => h.DropWaveAsync(It.IsAny<MapInstance>(), It.IsAny<byte>())).ThrowsAsync(new InvalidOperationException());
            _host = host.Object;
            var run = Run(new Script { Enter = r => r.DropWave(1, 1) });

            await run.StartAsync();

            Assert.IsGreaterThanOrEqualTo(1, failures.Count);
        }

        [TestMethod]
        public async Task AScriptThatThrowsIsCountedAsAScriptFailureAsync()
        {
            using var failures = new FailureCounter("script");
            var run = Run(new Script { Enter = _ => throw new InvalidOperationException() });

            await run.StartAsync();

            Assert.IsGreaterThanOrEqualTo(1, failures.Count);
        }

        [TestMethod]
        public async Task TheRoomClearsWhenItsLockerRunsOutAsync()
        {
            var script = new Script { Enter = r => r.SetMonsterLocker(1, 2) };
            var run = Run(script);
            await run.StartAsync();

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await TheClearDelayPassesAsync(run);
            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);

            CollectionAssert.AreEqual(new[]
            {
                "enter", "killed(1,58)", "killed(1,58)", "cleared(1)", "killed(1,58)"
            }, script.Calls);
        }

        [TestMethod]
        public async Task ALockerForOneMonsterIgnoresTheOthersAsync()
        {
            var script = new Script { Enter = r => r.SetMonsterLocker(1, 1, Boss) };
            var run = Run(script);
            await run.StartAsync();

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            Assert.AreEqual(1, run.LockerLeft(1));

            await run.MonsterKilledAsync(_first.MapInstanceId, Boss);
            await TheClearDelayPassesAsync(run);

            CollectionAssert.Contains(script.Calls, "cleared(1)");
            Assert.AreEqual(0, run.LockerLeft(1));
        }

        [TestMethod]
        public async Task ATargetLockerCountsOnlyTheRoomsTargetsAsync()
        {
            var script = new Script { Enter = r => r.SetTargetLocker(1, 1) };
            var run = Run(script);
            await run.StartAsync();

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            Assert.AreEqual(1, run.LockerLeft(1));

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt, isTarget: true);
            await TheClearDelayPassesAsync(run);

            CollectionAssert.Contains(script.Calls, "cleared(1)");
            Assert.AreEqual(0, run.LockerLeft(1));
        }

        [TestMethod]
        public async Task ATargetIsFlaggedInItsInPacketAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1), IsTarget: true), new MonsterSpawn(Grunt, new Spot(2, 1)))
            });

            await run.StartAsync();

            var flags = _first.EnumerateMonsters().OrderBy(s => s.PositionX)
                .Select(s => s.GenerateIn().InNonPlayerSubPacket.NotNull().IsRaidTarget).ToArray();
            CollectionAssert.AreEqual(new[] { true, false }, flags);
        }

        [TestMethod]
        public async Task AMonsterAppearsFacingWhereItsSpawnSaysWithItsEffectAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1), Direction: 2, Effect: SpawnEffectType.NoEffect),
                    new MonsterSpawn(Grunt, new Spot(2, 1)))
            });

            await run.StartAsync();

            var appearing = _first.LastPackets.OfType<InPacket>().OrderBy(p => p.PositionX)
                .Select(p => ((int?)p.Direction, p.InNonPlayerSubPacket.NotNull().SpawnEffect)).ToArray();
            CollectionAssert.AreEqual(new (int?, SpawnEffectType)[] { (2, SpawnEffectType.NoEffect), (0, SpawnEffectType.Summon) }, appearing);
        }

        [TestMethod]
        public async Task ASheepAppearsAsThePacketTraceOfTheSheepFarmShowsItAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.Summon(1, new MonsterSpawn(Sheep, new Spot(22, 32), IsHostile: false, Direction: 2, Effect: SpawnEffectType.NoEffect))
            });

            await run.StartAsync();

            var sheep = _first.EnumerateMonsters().Single();
            PacketAssert.AreEqual(new InPacket
            {
                VisualType = VisualType.Monster,
                VNum = "9",
                VisualId = sheep.VisualId,
                PositionX = 22,
                PositionY = 32,
                Direction = 2,
                InNonPlayerSubPacket = new InNonPlayerSubPacket
                {
                    InAliveSubPacket = new InAliveSubPacket { Hp = 100, Mp = 100 },
                    SpawnEffect = SpawnEffectType.NoEffect,
                    Unknow7 = 1,
                },
            }, _first.LastPackets.OfType<InPacket>().Single());
            PacketAssert.AreEqual(new StPacket
            {
                Type = VisualType.Monster,
                VisualId = sheep.VisualId,
                Level = 7,
                HpPercentage = 100,
                MpPercentage = 100,
                CurrentHp = 285,
                CurrentMp = 45,
                MaxHp = 285,
                MaxMp = 45,
            }, sheep.GenerateStatInfo());
        }

        [TestMethod]
        public async Task EachRoomCountsItsOwnKillsBeforeTheScriptHearsOfThemAsync()
        {
            var counted = new List<int>();
            var run = Run(new KillCountingScript(counted));
            await run.StartAsync();

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await run.MonsterKilledAsync(_second.MapInstanceId, Grunt);
            await run.MonsterKilledAsync(_first.MapInstanceId, Boss);

            CollectionAssert.AreEqual(new[] { 1, 1, 2 }, counted);
            Assert.AreEqual(2, run.KillsIn(1));
            Assert.AreEqual(1, run.KillsIn(2));
        }

        private sealed class KillCountingScript(List<int> counted) : InstanceScript
        {
            public override void OnMonsterKilled(IInstanceRun run, int room, short vNum) => counted.Add(run.KillsIn(room));
        }

        [TestMethod]
        public async Task AKillInAnotherRoomDoesNotOpenThisOneAsync()
        {
            var script = new Script { Enter = r => r.SetMonsterLocker(1, 1) };
            var run = Run(script);
            await run.StartAsync();

            await run.MonsterKilledAsync(_second.MapInstanceId, Grunt);

            CollectionAssert.DoesNotContain(script.Calls, "cleared(1)");
        }

        [TestMethod]
        public async Task ALockedPortalOpensWhenTheScriptSaysSoAsync()
        {
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.SetMonsterLocker(1, 1);
                    r.SpawnPortal(1, new Spot(3, 3), 2, new Spot(1, 1));
                },
                Cleared = (r, room) => r.UnlockPortal(room, 2)
            });

            await run.StartAsync();
            var portal = _first.Portals.Single();
            Assert.AreEqual(PortalType.Closed, portal.Type);
            Assert.AreEqual(_second.MapInstanceId, portal.DestinationMapInstanceId);

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await TheClearDelayPassesAsync(run);

            Assert.AreEqual(PortalType.Open, portal.Type);
        }

        [TestMethod]
        public async Task ARoomClearsOnlyOnceTheMonstersItsMonstersCalledHaveFallenAsync()
        {
            var clears = 0;
            var run = Run(new Script
            {
                Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(2, 2)), new MonsterSpawn(Grunt, new Spot(3, 3))),
                Cleared = (_, _) => clears++
            });
            await run.StartAsync();
            await run.MonstersCalledAsync(_first.MapInstanceId, 1);

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            var clearsWithOneLeft = clears;
            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await TheClearDelayPassesAsync(run);

            Assert.AreEqual((0, 1), (clearsWithOneLeft, clears));
        }

        [TestMethod]
        public async Task AnUnlockedPortalIsTakenOffBeforeItIsShownOpenAsync()
        {
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.SetMonsterLocker(1, 1);
                    r.SpawnPortal(1, new Spot(3, 3), 2, new Spot(1, 1));
                },
                Cleared = (r, room) => r.UnlockPortal(room, 2)
            });

            await run.StartAsync();
            _first.LastPackets.Clear();
            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await TheClearDelayPassesAsync(run);

            var lines = _first.LastPackets.OfType<GpPacket>().ToList();
            Assert.HasCount(2, lines);
            Assert.AreEqual((PortalType.Closed, true), (lines[0].PortalType, lines[0].IsDisabled));
            Assert.AreEqual((PortalType.Open, false), (lines[1].PortalType, lines[1].IsDisabled));
            Assert.AreEqual(lines[0].PortalId, lines[1].PortalId);
        }

        private static IInstanceScript TwoDoorsOfTheFirstRoomOpenOnAKillIn(int room, Spot there) => new Script
        {
            Enter = r =>
            {
                r.SetMonsterLocker(room, 1);
                r.SpawnPortal(1, new Spot(3, 3), 2, there);
                r.SpawnExit(1, new Spot(9, 9));
            },
            Cleared = (r, _) =>
            {
                r.UnlockPortal(1, 2);
                r.UnlockExit(1);
            }
        };

        private static List<MsgiPacket> DoorLines(MapInstance room) => room.LastPackets.OfType<MsgiPacket>()
            .Where(packet => packet.Message == Game18NConstString.ADoorHasOpened).ToList();

        [TestMethod]
        public async Task EachDoorOfATimeSpaceIsAnnouncedInItsOwnRoomAsItOpensAsync()
        {
            await PlayerInFirstRoomAsync();
            var run = Run(TwoDoorsOfTheFirstRoomOpenOnAKillIn(1, new Spot(1, 1)));
            await run.StartAsync();

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await TheClearDelayPassesAsync(run);

            Assert.HasCount(2, DoorLines(_first));
            Assert.HasCount(0, DoorLines(_second));
        }

        [TestMethod]
        public async Task DoorsOpenedInAnEmptyRoomAreAnnouncedOnceToTheNextPlayerInAsync()
        {
            var run = Run(TwoDoorsOfTheFirstRoomOpenOnAKillIn(2, new Spot(1, 1)));
            await run.StartAsync();
            await run.MonsterKilledAsync(_second.MapInstanceId, Grunt);
            await TheClearDelayPassesAsync(run);
            Assert.HasCount(0, DoorLines(_first));

            var session = await PlayerInFirstRoomAsync();
            await run.EnteredAsync(session, _first.MapInstanceId);
            Assert.HasCount(1, DoorLines(_first));

            await run.EnteredAsync(session, _first.MapInstanceId);
            Assert.HasCount(1, DoorLines(_first));
        }

        [TestMethod]
        public async Task AClearedStageIsShownAsANotificationAsync()
        {
            await PlayerInFirstRoomAsync();
            var run = Run(new Script { Enter = r => r.Message(1, Game18NConstString.QuickMissionComplete) });

            await run.StartAsync();

            Assert.AreEqual(MessageType.Notification,
                _first.LastPackets.OfType<MsgiPacket>().Single(m => m.Message == Game18NConstString.QuickMissionComplete).Type);
        }

        [TestMethod]
        public async Task UnlockingAnOpenPortalSendsNothingAsync()
        {
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.SetMonsterLocker(1, 1);
                    r.SpawnPortal(1, new Spot(3, 3), 2, new Spot(1, 1), locked: false);
                },
                Cleared = (r, room) => r.UnlockPortal(room, 2)
            });

            await run.StartAsync();
            _first.LastPackets.Clear();
            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);

            Assert.IsFalse(_first.LastPackets.OfType<GpPacket>().Any());
        }

        [TestMethod]
        public async Task ALockedAgainPortalIsTakenOffBeforeItIsShownClosedAsync()
        {
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.SetMonsterLocker(1, 1);
                    r.SpawnPortal(1, new Spot(3, 3), 2, new Spot(1, 1), locked: false);
                },
                Cleared = (r, room) => r.LockPortal(room, 2)
            });

            await run.StartAsync();
            Assert.IsTrue(run.IsPortalOpen(1, 2));
            _first.LastPackets.Clear();
            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await TheClearDelayPassesAsync(run);

            var lines = _first.LastPackets.OfType<GpPacket>().ToList();
            Assert.HasCount(2, lines);
            Assert.AreEqual((PortalType.TsNormal, true), (lines[0].PortalType, lines[0].IsDisabled));
            Assert.AreEqual((PortalType.Closed, false), (lines[1].PortalType, lines[1].IsDisabled));
            Assert.IsFalse(run.IsPortalOpen(1, 2));
        }

        [TestMethod]
        public async Task ATeamPortalIsARaidPortalBackIntoItsOwnRoomAsync()
        {
            var run = Run(new Script { Enter = r => r.SpawnTeamPortal(1, new Spot(3, 3), new Spot(0, 1)) });

            await run.StartAsync();

            var portal = _first.Portals.Single();
            Assert.AreEqual(PortalType.Raid, portal.Type);
            Assert.AreEqual((_first.MapInstanceId, (short)0, (short)1),
                (portal.DestinationMapInstanceId, portal.DestinationX, portal.DestinationY));
            Assert.AreEqual(PortalType.Raid, _first.LastPackets.OfType<GpPacket>().Single().PortalType);
        }

        [TestMethod]
        public async Task SteppingOnATeamPortalCarriesEveryoneInTheRoomAsync()
        {
            var stepper = await PlayerInFirstRoomAsync();
            var teammate = await PlayerInFirstRoomAsync();
            var elsewhere = await PlayerInRoomAsync(_second);
            (stepper.Character.PositionX, stepper.Character.PositionY) = ((short)3, (short)2);
            (teammate.Character.PositionX, teammate.Character.PositionY) = ((short)0, (short)3);
            (elsewhere.Character.PositionX, elsewhere.Character.PositionY) = ((short)3, (short)3);
            var run = Run(new Script { Enter = r => r.SpawnTeamPortal(1, new Spot(3, 3), new Spot(0, 1)) });
            await run.StartAsync();

            Assert.IsTrue(await run.CarryRoomAsync(stepper.Character));

            foreach (var carried in new[] { stepper, teammate })
            {
                Assert.AreEqual(((short)0, (short)1), (carried.Character.PositionX, carried.Character.PositionY));
            }

            Assert.AreEqual(((short)3, (short)3), (elsewhere.Character.PositionX, elsewhere.Character.PositionY));
        }

        [TestMethod]
        public async Task OnlyAPlayerOnATeamPortalCarriesTheRoomAsync()
        {
            var player = await PlayerInFirstRoomAsync();
            (player.Character.PositionX, player.Character.PositionY) = ((short)0, (short)0);
            var run = Run(new Script { Enter = r => r.SpawnPortal(1, new Spot(0, 0), 2, new Spot(1, 1), locked: false) });
            await run.StartAsync();

            Assert.IsFalse(await run.CarryRoomAsync(player.Character));
            Assert.AreEqual(((short)0, (short)0), (player.Character.PositionX, player.Character.PositionY));
        }

        [TestMethod]
        public async Task APortalReadsOpenOnceItsUnlockHasRunAsync()
        {
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.SetMonsterLocker(1, 1);
                    r.SpawnPortal(1, new Spot(3, 3), 2, new Spot(1, 1));
                },
                Cleared = (r, room) => r.UnlockPortal(room, 2)
            });

            await run.StartAsync();
            Assert.IsFalse(run.IsPortalOpen(1, 2));

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await TheClearDelayPassesAsync(run);

            Assert.IsTrue(run.IsPortalOpen(1, 2));
        }

        [TestMethod]
        public async Task TheClockRunningOutAsksTheScriptAsync()
        {
            var script = new Script
            {
                Enter = r => r.StartClock(TimeSpan.FromMinutes(1)),
                Timeout = r => r.Fail()
            };
            var run = Run(script);
            await run.StartAsync();

            World.Clock.AdvanceSeconds(59);
            await run.TickAsync();
            Assert.IsNull(run.EndState);

            World.Clock.AdvanceSeconds(1);
            await run.TickAsync();
            Assert.AreEqual(EndStateType.Fail, run.EndState);
        }

        [TestMethod]
        public async Task AScriptSilentOnTimeoutStillEndsTheRunAsync()
        {
            var run = Run(new Script { Enter = r => r.StartClock(TimeSpan.FromSeconds(10)) });
            await run.StartAsync();

            World.Clock.Advance(Duration.FromSeconds(10));
            await run.TickAsync();

            Assert.AreEqual(EndStateType.Timeout, run.EndState);
        }

        [TestMethod]
        public async Task AScriptThatNeverReturnsFailsTheRunAndIsShutOutAsync()
        {
            using var release = new System.Threading.ManualResetEventSlim();
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1)));
                    release.Wait();
                    r.Summon(1, new MonsterSpawn(Grunt, new Spot(2, 1)));
                    r.Succeed();
                }
            }, TimeSpan.FromMilliseconds(200));

            await run.StartAsync();
            release.Set();
            await Task.Delay(100);

            Assert.AreEqual(EndStateType.Fail, run.EndState);
            Assert.AreEqual(0, _first.EnumerateMonsters().Count());
        }

        [TestMethod]
        public async Task AScriptThatNeverReturnsReadsNothingOnceShutOutAsync()
        {
            using var release = new System.Threading.ManualResetEventSlim();
            using var read = new System.Threading.ManualResetEventSlim();
            var before = -1;
            var after = -1;
            var run = Run(new Script
            {
                Enter = r =>
                {
                    before = r.ClockScale;
                    release.Wait();
                    after = r.ClockScale;
                    read.Set();
                }
            }, TimeSpan.FromMilliseconds(200));

            await run.StartAsync();
            release.Set();
            read.Wait(TimeSpan.FromSeconds(5));

            Assert.AreEqual(1, before);
            Assert.AreEqual(0, after);
        }

        [TestMethod]
        public async Task AScriptThatThrowsFailsTheRunAsync()
        {
            var run = Run(new Script { Enter = _ => throw new InvalidOperationException() });

            await run.StartAsync();

            Assert.AreEqual(EndStateType.Fail, run.EndState);
        }

        [TestMethod]
        public async Task AnEffectThatNeverFinishesFailsTheRunAsync()
        {
            var run = Run(new Script { Enter = r => r.Summon(2, new MonsterSpawn(Grunt, new Spot(1, 1))) },
                TimeSpan.FromMilliseconds(200));
            var release = new TaskCompletionSource();
            var holder = _second.Executor.RunAsync(() => release.Task);

            await run.StartAsync();
            release.SetResult();
            await holder;
            await _second.Executor.RunAsync(() => Task.CompletedTask);

            Assert.AreEqual(EndStateType.Fail, run.EndState);
            Assert.AreEqual(0, _second.EnumerateMonsters().Count());
        }

        [TestMethod]
        public async Task AnEffectThatNeverFinishesBeforeASuccessFailsTheRunAsync()
        {
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.Summon(2, new MonsterSpawn(Grunt, new Spot(1, 1)));
                    r.Succeed();
                }
            }, TimeSpan.FromMilliseconds(200));
            var release = new TaskCompletionSource();
            var holder = _second.Executor.RunAsync(() => release.Task);

            var player = await PlayerInFirstRoomAsync();
            await run.StartAsync();
            release.SetResult();
            await holder;

            Assert.AreEqual(EndStateType.Fail, run.EndState);
            PacketAssert.AreEqual(new ScoreFailedPacket { EndState = EndStateType.Fail },
                player.LastPackets.OfType<ScoreFailedPacket>().Single());
            Assert.IsFalse(player.LastPackets.OfType<ScorePacket>().Any());
        }

        [TestMethod]
        public async Task AScriptThatSucceedsAndThenThrowsFailsTheRunAsync()
        {
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.Succeed();
                    throw new InvalidOperationException();
                }
            });

            var player = await PlayerInFirstRoomAsync();
            await run.StartAsync();

            Assert.AreEqual(EndStateType.Fail, run.EndState);
            Assert.IsFalse(player.LastPackets.OfType<ScorePacket>().Any());
            PacketAssert.AreEqual(new ScoreFailedPacket { EndState = EndStateType.Fail },
                player.LastPackets.OfType<ScoreFailedPacket>().Single());
        }

        [TestMethod]
        public async Task AnAbandonedRunShowsAFailedScoreAsync()
        {
            var run = Run(new Script { Enter = _ => throw new InvalidOperationException() });

            var player = await PlayerInFirstRoomAsync();
            await run.StartAsync();

            Assert.IsTrue(player.LastPackets.OfType<ScoreFailedPacket>().Any(s => s.EndState == EndStateType.Fail));
        }

        [TestMethod]
        public async Task TheFirstEndingStandsAsync()
        {
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.Succeed();
                    r.Fail();
                }
            });

            await run.StartAsync();

            Assert.AreEqual(EndStateType.Success, run.EndState);
        }
    
        private sealed class Host : IInstanceRunHost
        {
            public List<EndStateType> Endings { get; } = [];

            public string Name => "test";

            public IEnumerable<WaveMonster> WaveMonsters(byte wave) =>
                wave == 1 ? [new WaveMonster(Grunt, 3, false)] : [];

            public Task EndedAsync(ScriptedInstanceRun run, EndStateType state)
            {
                Endings.Add(state);
                return Task.CompletedTask;
            }

            public Task ReturnAsync(NosCore.GameObject.Networking.ClientSession.ClientSession session) =>
                Task.CompletedTask;
        }

        private Task<NosCore.GameObject.Networking.ClientSession.ClientSession> PlayerInFirstRoomAsync() =>
            PlayerInRoomAsync(_first);

        private async Task<NosCore.GameObject.Networking.ClientSession.ClientSession> PlayerInRoomAsync(MapInstance room)
        {
            var session = await World.CreateSessionAsync();
            Move(session, room);
            return session;
        }

        private void Move(NosCore.GameObject.Networking.ClientSession.ClientSession session, MapInstance room)
        {
            session.Character.MapInstance = room;
            World.SessionRegistry.UpdateCharacter(session.Channel?.Id ?? string.Empty, session.Character.CharacterId, room.MapInstanceId);
        }

        [TestMethod]
        public async Task ClosingADialogOfTheRunTellsTheScriptAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var script = new Script { Enter = r => r.Dialog(1, 6024) };
            var run = Run(script);
            await run.StartAsync();

            await run.DialogClosedAsync(session.Character.CharacterId);
            await run.TickAsync();

            CollectionAssert.Contains(script.Calls, "closed(1,6024)");
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task ATalkCanStopTheRoomUntilItIsClosedAsync(bool standStill)
        {
            var session = await PlayerInFirstRoomAsync();
            var run = Run(new Script { Enter = r => r.Dialog(1, 6024, standStill) });
            await run.StartAsync();

            Assert.AreEqual(standStill, _first.OnlyPlayersAct);

            await run.DialogClosedAsync(session.Character.CharacterId);

            Assert.IsFalse(_first.OnlyPlayersAct);
        }

        [TestMethod]
        public async Task TheClockStandsStillWhileATalkIsOpenAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.StartClock(TimeSpan.FromSeconds(60));
                    r.Dialog(1, 6024);
                }
            });
            await run.StartAsync();

            World.Clock.AdvanceSeconds(20);
            await run.TickAsync();
            await run.DialogClosedAsync(session.Character.CharacterId);
            World.Clock.AdvanceSeconds(59);
            await run.TickAsync();

            Assert.IsNull(run.EndState);
            var clock = _first.LastPackets.OfType<EventPacket>().Last(s => s.Type == EventPacketType.TSTimer);
            Assert.AreEqual(600, clock.Parameter);
        }

        [TestMethod]
        public async Task AClosedTalkAndAPulledLeverAreAnsweredOnTheNextTickAsync()
        {
            var pulls = 0;
            var session = await PlayerInFirstRoomAsync();
            var script = new Script
            {
                Enter = r =>
                {
                    r.PlaceButton(1, 1, new Spot(2, 2), 1055, 1056);
                    r.Dialog(1, 6024);
                },
                Button = _ => pulls++
            };
            var run = Run(script);
            await run.StartAsync();

            await run.UseButtonAsync(_first.MapInstanceId, 1, 1);
            await run.DialogClosedAsync(session.Character.CharacterId);

            CollectionAssert.DoesNotContain(script.Calls, "closed(1,6024)");
            Assert.AreEqual(0, pulls);

            await run.TickAsync();

            CollectionAssert.Contains(script.Calls, "closed(1,6024)");
            Assert.AreEqual(1, pulls);
        }

        [TestMethod]
        public async Task ALeverPulledAsTheClockRunsOutIsStillAnsweredAsync()
        {
            await PlayerInFirstRoomAsync();
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.StartClock(TimeSpan.FromSeconds(60));
                    r.PlaceButton(1, 1, new Spot(2, 2), 1055, 1056);
                },
                Button = r => r.AddClockTime(TimeSpan.FromSeconds(30))
            });
            await run.StartAsync();
            World.Clock.AdvanceSeconds(59);
            await run.UseButtonAsync(_first.MapInstanceId, 1, 1);

            World.Clock.AdvanceSeconds(1);
            await run.TickAsync();

            Assert.IsNull(run.EndState);
        }

        [TestMethod]
        public async Task TwoPullsBeforeATickAreAnsweredEachWithItsOwnStateAsync()
        {
            await PlayerInFirstRoomAsync();
            var states = new List<bool>();
            var run = Run(new Script
            {
                Enter = r => r.PlaceButton(1, 1, new Spot(2, 2), 1055, 1056, true),
                Button = r => states.Add(r.IsButtonOn(1, 1))
            });
            await run.StartAsync();

            await run.UseButtonAsync(_first.MapInstanceId, 1, 1);
            await run.UseButtonAsync(_first.MapInstanceId, 1, 1);
            await run.TickAsync();

            CollectionAssert.AreEqual(new[] { true, false }, states);
        }

        [TestMethod]
        public async Task ATalkClosedAsItsRoomClearsIsAnsweredBeforeTheClearAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var script = new Script
            {
                Enter = r =>
                {
                    r.SetMonsterLocker(1, 1);
                    r.Dialog(1, 6055);
                }
            };
            var run = Run(script);
            await run.StartAsync();
            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            World.Clock.AdvanceSeconds(2);

            await run.DialogClosedAsync(session.Character.CharacterId);
            await run.TickAsync();

            var order = script.Calls.Where(c => c.StartsWith("closed") || c.StartsWith("cleared")).ToList();
            CollectionAssert.AreEqual(new[] { "closed(1,6055)", "cleared(1)" }, order);
        }

        [TestMethod]
        public async Task TimeAddedWhileATalkHoldsTheClockKeepsItHeldAsync()
        {
            await PlayerInFirstRoomAsync();
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.StartClock(TimeSpan.FromSeconds(60));
                    r.PlaceButton(1, 1, new Spot(2, 2), 1055, 1056);
                    r.Dialog(1, 6024);
                },
                Button = r => r.AddClockTime(TimeSpan.FromSeconds(30))
            });
            await run.StartAsync();
            _first.LastPackets.Clear();

            await run.UseButtonAsync(_first.MapInstanceId, 1, 1);
            await run.TickAsync();

            var clockPackets = _first.LastPackets
                .Where(p => p is EventPacket { Type: EventPacketType.TSTimer } or GuriPacket { Type: GuriPacketType.FreezeTimer })
                .ToList();
            Assert.IsTrue(clockPackets.OfType<EventPacket>().Any());
            Assert.IsInstanceOfType<GuriPacket>(clockPackets.Last());
        }

        [TestMethod]
        public async Task TheClientsClockIsHeldStillOnEveryTickWhileATalkIsOpenAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.StartClock(TimeSpan.FromSeconds(60));
                    r.Dialog(1, 6024);
                }
            });
            await run.StartAsync();

            World.Clock.AdvanceSeconds(1);
            await run.TickAsync();
            var heldWhileTalking = ClockHolds();
            await run.DialogClosedAsync(session.Character.CharacterId);
            World.Clock.AdvanceSeconds(1);
            await run.TickAsync();

            Assert.AreEqual(2, heldWhileTalking);
            Assert.AreEqual(heldWhileTalking, ClockHolds());
        }

        [TestMethod]
        public async Task APlayerArrivingWhileATalkHoldsTheClockHasTheirClockHeldTooAsync()
        {
            await PlayerInFirstRoomAsync();
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.StartClock(TimeSpan.FromSeconds(60));
                    r.Dialog(1, 6024);
                }
            });
            await run.StartAsync();
            var later = await PlayerInFirstRoomAsync();
            later.LastPackets.Clear();

            await run.EnteredAsync(later, _first.MapInstanceId);

            var clockAndHold = later.LastPackets
                .Where(p => p is EventPacket { Type: EventPacketType.TSTimer } or GuriPacket { Type: GuriPacketType.FreezeTimer })
                .ToList();
            Assert.IsInstanceOfType<EventPacket>(clockAndHold.First());
            Assert.IsInstanceOfType<GuriPacket>(clockAndHold.Last());
        }

        [TestMethod]
        public async Task TheFirstPlayerIntoARoomWithATalkHasTheirClockHeldAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.StartClock(TimeSpan.FromSeconds(60));
                    r.Dialog(1, 6024);
                }
            });
            RoomBroadcastsReach(session);

            await run.EnteredAsync(session, _first.MapInstanceId);

            var clockAndHold = session.LastPackets
                .Where(p => p is EventPacket { Type: EventPacketType.TSTimer } or GuriPacket { Type: GuriPacketType.FreezeTimer })
                .ToList();
            Assert.IsInstanceOfType<EventPacket>(clockAndHold.First());
            Assert.IsInstanceOfType<GuriPacket>(clockAndHold.Last());
        }

        [TestMethod]
        public async Task TheLobbyClockWaitingForTheStartIsNotHeldEveryTickAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var run = Run(new Script(TwoRooms) { Enter = r => r.StartClock(TimeSpan.FromSeconds(60)) });
            await run.EnteredAsync(session, _first.MapInstanceId);

            World.Clock.AdvanceSeconds(1);
            await run.TickAsync();

            Assert.AreEqual(0, ClockHolds());
        }

        private int ClockHolds() =>
            _first.LastPackets.OfType<GuriPacket>().Count(g => g.Type == GuriPacketType.FreezeTimer);

        [TestMethod]
        public async Task ARoomDoesNotClearWhileItsTalkIsOpenAsync()
        {
            await PlayerInFirstRoomAsync();
            var script = new Script
            {
                Enter = r =>
                {
                    r.SetMonsterLocker(1, 1);
                    r.Dialog(1, 6055);
                }
            };
            var run = Run(script);
            await run.StartAsync();

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);

            CollectionAssert.DoesNotContain(script.Calls, "cleared(1)");
        }

        [TestMethod]
        public async Task ARoomHeldByItsTalkClearsWhenTheTalkIsEndedAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var script = new Script
            {
                Enter = r =>
                {
                    r.SetMonsterLocker(1, 1);
                    r.Dialog(1, 6055);
                }
            };
            var run = Run(script);
            await run.StartAsync();

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await TheClearDelayPassesAsync(run);
            await run.DialogClosedAsync(session.Character.CharacterId);
            await run.TickAsync();

            CollectionAssert.AreEqual(new[] { "enter", "killed(1,58)", "closed(1,6055)", "cleared(1)" },
                script.Calls.Where(c => !c.StartsWith("entered")).ToList());
        }

        [TestMethod]
        public async Task ATalkLeftOpenHoldsTheClockForThirtySecondsAtMostAsync()
        {
            await PlayerInFirstRoomAsync();
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.StartClock(TimeSpan.FromSeconds(60));
                    r.Dialog(1, 6024);
                }
            });
            await run.StartAsync();

            World.Clock.AdvanceSeconds(30);
            await run.TickAsync();
            World.Clock.AdvanceSeconds(59);
            await run.TickAsync();
            Assert.IsNull(run.EndState);

            World.Clock.AdvanceSeconds(1);
            await run.TickAsync();
            Assert.AreEqual(EndStateType.Timeout, run.EndState);
        }

        [TestMethod]
        public async Task ClosingADialogTheRunNeverOpenedTellsTheScriptNothingAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var script = new Script();
            var run = Run(script);
            await run.StartAsync();

            await run.DialogClosedAsync(session.Character.CharacterId);

            Assert.IsFalse(script.Calls.Any(c => c.StartsWith("closed", StringComparison.Ordinal)));
        }

        [TestMethod]
        public async Task ATalkNobodyClosedIsShownToALaterEntrantAsync()
        {
            var first = await PlayerInFirstRoomAsync();
            var run = Run(new Script { Enter = r => r.Dialog(1, 6024) });
            await run.EnteredAsync(first, _first.MapInstanceId);
            var later = await PlayerInRoomAsync(_second);
            later.LastPackets.Clear();

            Move(later, _first);
            await run.EnteredAsync(later, _first.MapInstanceId);

            PacketAssert.AreEqual(new NpcReqPacket { Type = VisualType.Player, TargetId = later.Character.CharacterId, Data = 6024 },
                later.LastPackets.OfType<NpcReqPacket>().Single());
        }

        [TestMethod]
        public async Task ATalkOpenedInAnEmptyRoomIsShownToItsFirstEntrantAsync()
        {
            var first = await PlayerInFirstRoomAsync();
            var run = Run(new Script { Enter = r => r.Dialog(2, 6024) });
            await run.EnteredAsync(first, _first.MapInstanceId);
            first.LastPackets.Clear();

            Move(first, _second);
            await run.EnteredAsync(first, _second.MapInstanceId);

            Assert.AreEqual(1, first.LastPackets.OfType<NpcReqPacket>().Count(p => p.Data == 6024));
        }

        [TestMethod]
        public async Task ATalkOpenedOnEntryIsShownOnceAsync()
        {
            var first = await PlayerInFirstRoomAsync();
            var run = Run(new Script { Enter = r => r.Dialog(1, 6024) });

            await run.EnteredAsync(first, _first.MapInstanceId);

            Assert.AreEqual(1, first.LastPackets.OfType<NpcReqPacket>().Count(p => p.Data == 6024));
        }

        [TestMethod]
        public async Task AClosedTalkIsNotShownAgainAsync()
        {
            var first = await PlayerInFirstRoomAsync();
            var run = Run(new Script { Enter = r => r.Dialog(1, 6024) });
            await run.EnteredAsync(first, _first.MapInstanceId);
            await run.DialogClosedAsync(first.Character.CharacterId);
            var later = await PlayerInRoomAsync(_second);
            later.LastPackets.Clear();

            Move(later, _first);
            await run.EnteredAsync(later, _first.MapInstanceId);

            Assert.IsFalse(later.LastPackets.OfType<NpcReqPacket>().Any());
        }

        private static ScriptedInstanceDefinition TwoRooms => new()
        {
            Rooms = [new InstanceRoom(1, 2004, 2, 9), new InstanceRoom(2, 2004, 3, 9)]
        };

        [TestMethod]
        public async Task TheWayOutOfTheFirstRoomAsksWhetherToStartAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var run = Run(new Script(TwoRooms));
            await run.StartAsync();

            Assert.IsTrue(await run.AskToStartAsync(session));

            var question = session.LastPackets.OfType<DlgiPacket>().Single();
            PacketAssert.AreEqual(new DlgiPacket
            {
                YesPacket = new RStartPacket { Type = RStartPacketType.TimeSpaceInstanceEntry },
                NoPacket = new RStartPacket(),
                Question = Game18NConstString.WantEnterFirstRoom
            }, question);
            Assert.IsTrue(question.NoPacket is RStartPacket { IsWrittenWithoutHash: true }, "the client answers No with a bare rstart");
        }

        [TestMethod]
        public async Task AJoinedPlayerCannotLeaveTheFirstRoomBeforeTheStartAsync()
        {
            var opener = await PlayerInFirstRoomAsync();
            var joined = await PlayerInFirstRoomAsync();
            var run = Run(new Script(TwoRooms));
            await run.EnteredAsync(opener, _first.MapInstanceId);
            await run.EnteredAsync(joined, _first.MapInstanceId);
            joined.LastPackets.Clear();

            Assert.IsTrue(await run.AskToStartAsync(joined), "the way out is held");
            Assert.IsFalse(await run.ConfirmStartAsync(joined, () => Task.CompletedTask), "only the opener starts the run");

            PacketAssert.AreEqual(joined.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CannotMoveBeforeStart),
                joined.LastPackets.OfType<SayiPacket>().Single());
            Assert.IsFalse(joined.LastPackets.OfType<DlgiPacket>().Any());
        }

        [TestMethod]
        public async Task AJoinedPlayerMovesFreelyOnceTheOpenerStartsAsync()
        {
            var opener = await PlayerInFirstRoomAsync();
            var joined = await PlayerInFirstRoomAsync();
            var run = Run(new Script(TwoRooms) { Enter = r => r.StartClock(TimeSpan.FromSeconds(60)) });
            await run.EnteredAsync(opener, _first.MapInstanceId);
            await run.EnteredAsync(joined, _first.MapInstanceId);

            Assert.IsTrue(await run.ConfirmStartAsync(opener, () => Task.CompletedTask));

            Assert.IsFalse(await run.AskToStartAsync(joined), "nothing holds the way out any more");
            Assert.IsTrue(_first.LastPackets.OfType<EventPacket>().Any(p => p.Type == EventPacketType.TSTimer),
                "the running clock reaches the players still in the first room");
        }

        [TestMethod]
        [DataRow(1, 11)]
        [DataRow(2, 16)]
        [DataRow(3, 22)]
        public async Task EachPlayerInsideAtTheStartAfterTheFirstAddsHalfTheHpToTheMonstersAsync(int players, int expected)
        {
            var sessions = await PlayersInFirstRoomAsync(players);
            var run = Run(new Script(TwoRooms) { Enter = r => r.Summon(1, new MonsterSpawn(Sturdy, new Spot(2, 2))) });
            foreach (var session in sessions)
            {
                await run.EnteredAsync(session, _first.MapInstanceId);
            }

            Assert.AreEqual(11, _first.EnumerateMonsters().Single().MaxHp, "nothing is settled while others may still join");
            await run.ConfirmStartAsync(sessions[0], () => Task.CompletedTask);
            run.Summon(2, new MonsterSpawn(Sturdy, new Spot(2, 2)));
            await run.TickAsync();

            var early = _first.EnumerateMonsters().Single();
            var late = _second.EnumerateMonsters().Single();
            Assert.AreEqual((expected, expected), (early.Hp, early.MaxHp));
            Assert.AreEqual((expected, expected), (late.Hp, late.MaxHp));
        }

        [TestMethod]
        public async Task APlayerLeavingAStartedRunDoesNotMakeItsMonstersWeakerAsync()
        {
            var sessions = await PlayersInFirstRoomAsync(2);
            var run = Run(new Script(TwoRooms));
            await run.EnteredAsync(sessions[0], _first.MapInstanceId);
            await run.EnteredAsync(sessions[1], _first.MapInstanceId);
            await run.ConfirmStartAsync(sessions[0], () => Task.CompletedTask);

            Move(sessions[1], Room());
            run.PlayerLeft(sessions[1].Character.CharacterId);
            run.Summon(2, new MonsterSpawn(Sturdy, new Spot(2, 2)));
            await run.TickAsync();

            Assert.AreEqual(16, _second.EnumerateMonsters().Single().MaxHp);
        }

        [TestMethod]
        public async Task AMonsterCalledByAnotherKeepsItsHpHoweverManyPlayersThereAreAsync()
        {
            var sessions = await PlayersInFirstRoomAsync(2);
            var run = Run(new Script(TwoRooms) { Enter = r => r.Summon(1, new MonsterSpawn(Sturdy, new Spot(2, 2))) });
            await run.EnteredAsync(sessions[0], _first.MapInstanceId);
            await run.EnteredAsync(sessions[1], _first.MapInstanceId);
            var caller = _first.EnumerateMonsters().Single();
            var helper = _first.SummonMonster(new NpcMonsterDto { NpcMonsterVNum = Grunt, MaxHp = 10 }, 3, 3, true);
            helper.World.AddComponent(helper.Entity, new SummonerComponent(caller.Entity, false, null));

            await run.ConfirmStartAsync(sessions[0], () => Task.CompletedTask);

            Assert.AreEqual((16, 10), (caller.MaxHp, helper.MaxHp));
        }

        private async Task<List<NosCore.GameObject.Networking.ClientSession.ClientSession>> PlayersInFirstRoomAsync(int count)
        {
            var sessions = new List<NosCore.GameObject.Networking.ClientSession.ClientSession>();
            for (var i = 0; i < count; i++)
            {
                sessions.Add(await PlayerInFirstRoomAsync());
            }

            return sessions;
        }

        [TestMethod]
        public async Task OnceTheOpenerHasLeftAJoinedPlayerIsAskedToStartAsync()
        {
            var opener = await PlayerInFirstRoomAsync();
            var joined = await PlayerInFirstRoomAsync();
            var run = Run(new Script(TwoRooms));
            await run.EnteredAsync(opener, _first.MapInstanceId);
            await run.EnteredAsync(joined, _first.MapInstanceId);
            Move(opener, World.GetBaseMap(0));

            Assert.IsTrue(await run.AskToStartAsync(joined));

            Assert.AreEqual(Game18NConstString.WantEnterFirstRoom, joined.LastPackets.OfType<DlgiPacket>().Single().Question);
        }

        [TestMethod]
        public async Task APacketHandlerOnTheRoomGetsTheStartQuestionsAnswerAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var run = Run(new Script(TwoRooms));
            await run.StartAsync();
            var asked = false;

            await _first.Executor.RunHandlerAsync(async () => asked = await run.AskToStartAsync(session))
                .WaitAsync(TimeSpan.FromSeconds(5));

            Assert.IsTrue(asked);
        }

        [TestMethod]
        public async Task APlayersLastBlowDoesNotKeepTheRunFromMovingThemAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var run = Run(new Script(TwoRooms));
            await run.StartAsync();
            var blowIsHandled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var moving = run.RunHostAsync(async () =>
            {
                await blowIsHandled.Task;
                using (await session.PacketLock.AcquireAsync())
                {
                }
            });

            using (await session.PacketLock.AcquireAsync())
            {
                await _first.Executor.RunHandlerAsync(() =>
                {
                    blowIsHandled.SetResult();
                    return run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
                }).WaitAsync(TimeSpan.FromSeconds(5));
            }

            await moving.WaitAsync(TimeSpan.FromSeconds(5));
            await run.TickAsync();
            Assert.AreEqual(1, run.MonstersKilled);
        }

        [TestMethod]
        public async Task APacketNobodyWaitsForGetsTheAnswerToItsStartAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var run = Run(new Script(TwoRooms));
            await run.StartAsync();
            var confirmed = false;

            using (await session.PacketLock.AcquireAsync())
            {
                await _first.Executor.RunHandlerAsync(async () => confirmed = await run.ConfirmStartAsync(session, () => Task.CompletedTask))
                    .WaitAsync(TimeSpan.FromSeconds(5));
            }

            Assert.IsTrue(confirmed);
        }

        // Handles a packet that reaches the run while it is busy and that other work makes go on without its turn.
        private async Task HandleWhileTheRunIsBusyAsync(ScriptedInstanceRun run, ClientSession session, Func<Task> handle)
        {
            var runIsFree = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var busy = run.RunHostAsync(() => runIsFree.Task);
            Task others;
            using (await session.PacketLock.AcquireAsync())
            {
                using (ExecutionContext.SuppressFlow())
                {
                    others = Task.Run(async () =>
                    {
                        using (await session.PacketLock.AcquireAsync())
                        {
                        }
                    });
                }

                await _first.Executor.RunHandlerAsync(handle).WaitAsync(TimeSpan.FromSeconds(5));
            }

            runIsFree.SetResult();
            await Task.WhenAll(busy, others).WaitAsync(TimeSpan.FromSeconds(5));
            await run.TickAsync();
        }

        [TestMethod]
        public async Task ADoorPressedWhileAStartedRunIsBusyIsNotHeldAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var run = Run(new Script(TwoRooms));
            await run.StartAsync();
            await run.ConfirmStartAsync(session, () => Task.CompletedTask);
            var asked = true;

            await HandleWhileTheRunIsBusyAsync(run, session, async () => asked = await run.AskToStartAsync(session));

            Assert.IsFalse(asked);
        }

        [TestMethod]
        public async Task AYesToABusyRunLetsItsPlayerThroughOnceItStartsAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var run = Run(new Script(TwoRooms));
            await run.StartAsync();
            var confirmed = true;
            var letThrough = 0;

            await HandleWhileTheRunIsBusyAsync(run, session, async () => confirmed = await run.ConfirmStartAsync(session, () =>
            {
                letThrough++;
                return Task.CompletedTask;
            }));

            Assert.IsFalse(confirmed);
            Assert.AreEqual(1, letThrough);
        }

        [TestMethod]
        public async Task OnlyTheFirstRoomAsksWhetherToStartAsync()
        {
            var session = await PlayerInRoomAsync(_second);
            var run = Run(new Script(TwoRooms));
            await run.StartAsync();

            Assert.IsFalse(await run.AskToStartAsync(session));
            Assert.IsFalse(await run.ConfirmStartAsync(session, () => Task.CompletedTask));
        }

        [TestMethod]
        public async Task TheFirstEntryDrawsTheRoomMapAndScoreBeforeOpeningItsWindowsAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var run = Run(new Script(TwoRooms));

            await run.EnteredAsync(session, _first.MapInstanceId);

            var order = session.LastPackets
                .Where(p => p is RsfnPacket or RsfpPacket or RnscPacket or RsfmPacket or MinfoPacket)
                .Select(p => p?.GetType().Name).Distinct().ToList();
            CollectionAssert.AreEqual(new[] { nameof(RsfnPacket), nameof(RsfpPacket), nameof(RnscPacket), nameof(RsfmPacket), nameof(MinfoPacket) }, order);
        }

        [TestMethod]
        public async Task TheFirstEntrySaysTheLobbyLineBeforeTheClockAndTheRoomTalkAfterTheWindowsAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            Mock.Get(World.GameLanguageLocalizer)
                .Setup(x => x[LanguageKey.TIMESPACE_LOBBY, It.IsAny<RegionType>(), It.IsAny<object[]>()])
                .Returns(new LocalizedString("TIMESPACE_LOBBY", "This is the lobby."));
            var run = Run(new LobbyScript());
            RoomBroadcastsReach(session);

            await run.EnteredAsync(session, _first.MapInstanceId);

            var sent = session.LastPackets.ToList();
#pragma warning disable CS0618
            CollectionAssert.AreEqual(new[]
            {
                typeof(RsfnPacket), typeof(RsfpPacket), typeof(RnscPacket), typeof(MsgPacket), typeof(EventPacket),
                typeof(RsfmPacket), typeof(MinfoPacket), typeof(MsgiPacket), typeof(NpcReqPacket)
            }, sent.Select(p => p?.GetType()).ToList());
            PacketAssert.AreEqual(new MsgPacket { Type = MessageType.Default, Message = "This is the lobby." }, sent[3]);
#pragma warning restore CS0618
            PacketAssert.AreEqual(new EventPacket
            {
                Type = EventPacketType.TSTimer, State = EventTimerState.Waiting, Parameter = 3000, SecondParameter = 3000
            }, sent[4]);
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.MissionStartWhenEnterFirstRoom }, sent[7]);
            PacketAssert.AreEqual(new NpcReqPacket { Type = VisualType.Player, TargetId = session.Character.CharacterId, Data = 8004 }, sent[8]);
        }

        [TestMethod]
        public async Task OnceStartedTheFirstRoomNoLongerAsksAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var run = Run(new Script(TwoRooms));
            await run.EnteredAsync(session, _first.MapInstanceId);

            Assert.IsTrue(await run.ConfirmStartAsync(session, () => Task.CompletedTask));

            Assert.IsFalse(await run.AskToStartAsync(session));
            PacketAssert.AreEqual(new RsfnPacket { MapIndexX = 2, MapIndexY = 9, IsUnvisited = false },
                session.LastPackets.OfType<RsfnPacket>().Last());
        }

        [TestMethod]
        public async Task ALaterYesStillLetsItsPlayerThroughWithoutRestartingTheClockAsync()
        {
            var first = await PlayerInFirstRoomAsync();
            var second = await PlayerInFirstRoomAsync();
            var run = Run(new Script(TwoRooms) { Enter = r => r.StartClock(TimeSpan.FromSeconds(60)) });
            await run.StartAsync();

            Assert.IsTrue(await run.ConfirmStartAsync(first, () => Task.CompletedTask));
            World.Clock.AdvanceSeconds(10);
            Assert.IsTrue(await run.ConfirmStartAsync(second, () => Task.CompletedTask), "the second answer lets its player through");

            World.Clock.AdvanceSeconds(50);
            await run.TickAsync();
            Assert.AreEqual(EndStateType.Timeout, run.EndState, "the clock started once, with the first yes");
        }

        [TestMethod]
        public async Task TheLobbyClockWaitsAtItsFullTimeUntilTheStartIsConfirmedAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var run = Run(new Script(TwoRooms) { Enter = r => r.StartClock(TimeSpan.FromSeconds(60)) });
            await run.EnteredAsync(session, _first.MapInstanceId);
            World.Clock.AdvanceSeconds(20);
            await run.TickAsync();

            var clocks = session.LastPackets.Concat(_first.LastPackets).OfType<EventPacket>()
                .Where(p => p.Type == EventPacketType.TSTimer).ToList();
            Assert.IsTrue(clocks.Count > 0);
            foreach (var clock in clocks)
            {
                PacketAssert.AreEqual(new EventPacket
                {
                    Type = EventPacketType.TSTimer, State = EventTimerState.Waiting, Parameter = 600, SecondParameter = 600
                }, clock);
            }

            _first.LastPackets.Clear();
            await run.ConfirmStartAsync(session, () => Task.CompletedTask);

            PacketAssert.AreEqual(new EventPacket
            {
                Type = EventPacketType.TSTimer, State = EventTimerState.Running, Parameter = 600, SecondParameter = 600
            }, _first.LastPackets.OfType<EventPacket>().Single(p => p.Type == EventPacketType.TSTimer));
        }

        [TestMethod]
        public async Task TheFirstPlayerInIsSentTheStartingClockOnceAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var run = Run(new Script(TwoRooms) { Enter = r => r.StartClock(TimeSpan.FromSeconds(60)) });

            RoomBroadcastsReach(session);

            await run.EnteredAsync(session, _first.MapInstanceId);

            Assert.AreEqual(1, session.LastPackets.OfType<EventPacket>().Count(p => p.Type == EventPacketType.TSTimer));
        }

        private void RoomBroadcastsReach(ClientSession session)
        {
            var room = new Mock<ISessionGroup>();
            room.Setup(s => s.Broadcast(It.IsAny<IPacket[]>()))
                .Callback<IPacket[]>(Receive).Returns(Task.CompletedTask);
            room.Setup(s => s.Broadcast(It.IsAny<IPacket[]>(), It.IsAny<ISessionMatcher>()))
                .Callback<IPacket[], ISessionMatcher>((packets, _) => Receive(packets)).Returns(Task.CompletedTask);
            _first.Sessions = room.Object;

            void Receive(IPacket[] packets)
            {
                foreach (var packet in packets)
                {
                    session.LastPackets.Enqueue(packet);
                }
            }
        }

        [TestMethod]
        public async Task APlayerJoiningTheLobbySeesTheWaitingClockAsync()
        {
            var first = await PlayerInFirstRoomAsync();
            var run = Run(new Script(TwoRooms) { Enter = r => r.StartClock(TimeSpan.FromSeconds(60)) });
            await run.EnteredAsync(first, _first.MapInstanceId);
            World.Clock.AdvanceSeconds(20);
            var later = await PlayerInFirstRoomAsync();
            later.LastPackets.Clear();

            await run.EnteredAsync(later, _first.MapInstanceId);

            PacketAssert.AreEqual(new EventPacket
            {
                Type = EventPacketType.TSTimer, State = EventTimerState.Waiting, Parameter = 600, SecondParameter = 600
            }, later.LastPackets.OfType<EventPacket>().Single(p => p.Type == EventPacketType.TSTimer));
        }

        [TestMethod]
        public async Task TheClockWaitsForTheStartToBeConfirmedAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var script = new Script(TwoRooms) { Enter = r => r.StartClock(TimeSpan.FromSeconds(60)) };
            var run = Run(script);
            await run.StartAsync();

            World.Clock.AdvanceSeconds(100);
            await run.TickAsync();
            Assert.IsNull(run.EndState);

            await run.ConfirmStartAsync(session, () => Task.CompletedTask);
            World.Clock.AdvanceSeconds(59);
            await run.TickAsync();
            Assert.IsNull(run.EndState);

            World.Clock.AdvanceSeconds(1);
            await run.TickAsync();
            Assert.AreEqual(EndStateType.Timeout, run.EndState);
        }

        [TestMethod]
        public async Task AMonsterSummonedWithATalkShowsItAsync()
        {
            await PlayerInFirstRoomAsync();
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.Dialog(1, 6028);
                    r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1), Dialog: 6028));
                }
            });

            await run.StartAsync();

            var monster = _first.EnumerateMonsters().Single();
            Assert.AreEqual((short)6028, monster.Dialog);
            Assert.AreEqual((short)6028, _first.LastPackets.OfType<InPacket>().Single().InNonPlayerSubPacket.NotNull().Dialog);
        }

        [TestMethod]
        public async Task AMonsterGivenATalkByAScriptShowsItAsync()
        {
            await PlayerInFirstRoomAsync();
            var run = Run(new TalkingGruntScript());

            await run.StartAsync();

            Assert.AreEqual((short)6028, _first.EnumerateMonsters().Single().Dialog);
            Assert.AreEqual((short)6028, _first.LastPackets.OfType<InPacket>().Single().InNonPlayerSubPacket.NotNull().Dialog);
        }

        [TestMethod]
        public async Task ClosingTheTalkTakesItOffTheMonsterThatCarriesItAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.Dialog(1, 6028);
                    r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1), Dialog: 6028));
                }
            });
            await run.StartAsync();

            await run.DialogClosedAsync(session.Character.CharacterId);

            var monster = _first.EnumerateMonsters().Single();
            Assert.IsNull(monster.Dialog);
            Assert.AreEqual((short)0, _first.LastPackets.OfType<InPacket>().Last().InNonPlayerSubPacket.NotNull().Dialog);
        }

        [TestMethod]
        public async Task ATalkAlreadyClosedIsNotOpenedAgainNorCarriedByALaterMonsterAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.Dialog(1, 6028);
                    r.PlaceButton(1, 1, new Spot(2, 2), 1055, 1056);
                },
                Button = r =>
                {
                    r.Dialog(1, 6028);
                    r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1), Dialog: 6028));
                }
            });
            await run.StartAsync();
            await run.DialogClosedAsync(session.Character.CharacterId);
            await run.TickAsync();
            session.LastPackets.Clear();

            await run.UseButtonAsync(_first.MapInstanceId, 1, 1);
            await run.TickAsync();

            Assert.IsNull(_first.EnumerateMonsters().Single().Dialog);
            Assert.IsFalse(session.LastPackets.OfType<NpcReqPacket>().Any());
        }

        [TestMethod]
        public async Task ADialogShownToTwoPlayersIsClosedOnceAsync()
        {
            var first = await PlayerInFirstRoomAsync();
            var second = await PlayerInFirstRoomAsync();
            var script = new Script { Enter = r => r.Dialog(1, 6024) };
            var run = Run(script);
            await run.StartAsync();

            await run.DialogClosedAsync(first.Character.CharacterId);
            await run.TickAsync();
            await run.DialogClosedAsync(second.Character.CharacterId);
            await run.TickAsync();
            await run.DialogClosedAsync(first.Character.CharacterId);
            await run.TickAsync();

            Assert.AreEqual(1, script.Calls.Count(c => c == "closed(1,6024)"));
        }

        [TestMethod]
        public async Task TheClockRunsAgainOnceTheLastPlayerClosesATalkSharedByThePartyAsync()
        {
            var first = await PlayerInFirstRoomAsync();
            var second = await PlayerInFirstRoomAsync();
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.StartClock(TimeSpan.FromSeconds(60));
                    r.Dialog(1, 6024);
                }
            });
            await run.StartAsync();

            await run.DialogClosedAsync(first.Character.CharacterId);
            World.Clock.AdvanceSeconds(10);
            await run.DialogClosedAsync(second.Character.CharacterId);
            World.Clock.AdvanceSeconds(61);
            await run.TickAsync();

            Assert.IsNotNull(run.EndState);
        }

        [TestMethod]
        public async Task ASucceededTimeSpaceTellsEachPlayerItWasWonAsync()
        {
            var run = Run(new Script(42) { Enter = r => r.Succeed() });
            var session = await PlayerInFirstRoomAsync();

            await run.StartAsync();

            var characterId = session.Character.CharacterId;
            var published = _gameEvents.Invocations.Select(i => i.Arguments[0]).OfType<ScriptedInstanceSucceededEvent>().Single();
            Assert.AreEqual(characterId, published.Character.CharacterId);
            Assert.AreEqual(ScriptedInstanceType.TimeSpace, published.Type);
            Assert.AreEqual(42, published.InstanceId);
        }

        [TestMethod]
        public async Task AFailedTimeSpaceIsNotWonAsync()
        {
            var run = Run(new Script(42) { Enter = r => r.Fail() });
            await PlayerInFirstRoomAsync();

            await run.StartAsync();

            Assert.IsFalse(_gameEvents.Invocations.Any(i => i.Arguments[0] is ScriptedInstanceSucceededEvent));
        }

        [TestMethod]
        public async Task TwoPlayersApartAreTwoSidesAsync()
        {
            var run = Run(new Script());
            await PlayerInFirstRoomAsync();
            await PlayerInFirstRoomAsync();

            Assert.AreEqual(2, run.PlayersIn(1));
            Assert.IsFalse(run.OneSideStanding(1));
        }

        [TestMethod]
        public async Task AFallenPlayerIsOutOfTheFightAsync()
        {
            var run = Run(new Script());
            await PlayerInFirstRoomAsync();
            var fallen = await PlayerInFirstRoomAsync();

            await run.PlayerDownAsync(fallen.Character);

            Assert.IsTrue(run.IsDown(fallen.Character.CharacterId));
            Assert.IsTrue(run.OneSideStanding(1));
        }

        [TestMethod]
        public async Task AGroupLeftStandingIsOneSideAsync()
        {
            var run = Run(new Script());
            var first = await PlayerInFirstRoomAsync();
            var second = await PlayerInFirstRoomAsync();
            var group = new NosCore.GameObject.Services.GroupService.Group(
                NosCore.Data.Enumerations.Group.GroupType.Group, World.SessionGroupFactory);
            first.Character.JoinGroup(group);
            second.Character.JoinGroup(group);
            Assert.IsTrue(run.OneSideStanding(1));

            await PlayerInFirstRoomAsync();
            Assert.IsFalse(run.OneSideStanding(1));
        }

        [TestMethod]
        public async Task AnEndingClosesPvpAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.SetPvp(1, true)
            });
            await run.StartAsync();
            Assert.IsTrue(_first.IsPvp);

            await run.StartAsync();
            run.Fail();
            await run.TickAsync();

            Assert.IsFalse(_first.IsPvp);
        }

        [TestMethod]
        public async Task AHostThatStartsTheScriptItselfIsNotStartedByEntryAsync()
        {
            var script = new Script();
            _host = new SelfStartingHost();
            var run = Run(script);
            var session = await World.CreateSessionAsync();

            await run.EnteredAsync(session, _first.MapInstanceId);
            Assert.AreEqual(0, script.Calls.Count);

            await run.StartAsync();
            CollectionAssert.AreEqual(new[] { "enter" }, script.Calls);
        }

        private sealed class SelfStartingHost : IInstanceRunHost
        {
            public string Name => "test";

            public bool StartsOnFirstEntry => false;

            public Task EndedAsync(ScriptedInstanceRun run, EndStateType state) => Task.CompletedTask;

            public Task ReturnAsync(NosCore.GameObject.Networking.ClientSession.ClientSession session) =>
                Task.CompletedTask;
        }

        private sealed class SlowReturnHost : IInstanceRunHost
        {
            public List<long> Returned { get; } = [];

            public string Name => "slow return";

            public TimeSpan ReturnDelay => TimeSpan.FromSeconds(30);

            public Task EndedAsync(ScriptedInstanceRun run, EndStateType state) => Task.CompletedTask;

            public Task ReturnAsync(ClientSession session)
            {
                Returned.Add(session.Character.CharacterId);
                return Task.CompletedTask;
            }
        }

        private sealed class FirstOneGoneHost : IInstanceRunHost
        {
            public List<long> Returned { get; } = [];

            public string Name => "first one gone";

            public TimeSpan ReturnDelay => TimeSpan.Zero;

            private bool _gone;

            public Task EndedAsync(ScriptedInstanceRun run, EndStateType state) => Task.CompletedTask;

            public Task ReturnAsync(ClientSession session)
            {
                if (!_gone)
                {
                    _gone = true;
                    session.ClearPlayerEntity();
                }

                Returned.Add(session.Character.CharacterId);
                return Task.CompletedTask;
            }
        }

        [TestMethod]
        public async Task APlayerLeavingAsTheyAreSentHomeLeavesNobodyBehindAsync()
        {
            var host = new FirstOneGoneHost();
            _host = host;
            var run = Run(new Script { Enter = r => r.Succeed() });
            var player = await PlayerInFirstRoomAsync();
            await PlayerInFirstRoomAsync();
            await PlayerInFirstRoomAsync();
            await run.EnteredAsync(player, _first.MapInstanceId);
            await run.StartAsync();

            await run.TickAsync();

            Assert.AreEqual(2, host.Returned.Count);
        }

        [TestMethod]
        public async Task TheHostSetsHowLongThePlayersStayAfterTheEndingAsync()
        {
            var host = new SlowReturnHost();
            _host = host;
            var run = Run(new Script { Enter = r => r.Succeed() });
            var player = await PlayerInFirstRoomAsync();
            await run.EnteredAsync(player, _first.MapInstanceId);
            await run.StartAsync();

            World.Clock.Advance(Duration.FromSeconds(29));
            await run.TickAsync();
            Assert.AreEqual(0, host.Returned.Count);

            World.Clock.Advance(Duration.FromSeconds(1));
            await run.TickAsync();
            CollectionAssert.AreEqual(new[] { player.Character.CharacterId }, host.Returned);
        }

        private sealed class MovingHost : IInstanceRunHost
        {
            public List<(long Id, Guid Room, short X, short Y)> Moved { get; } = [];

            public string Name => "moving";

            public Task EndedAsync(ScriptedInstanceRun run, EndStateType state) => Task.CompletedTask;

            public Task ReturnAsync(ClientSession session) => Task.CompletedTask;

            public Task MoveAsync(ClientSession session, MapInstance from, MapInstance room, short x, short y)
            {
                Moved.Add((session.Character.CharacterId, room.MapInstanceId, x, y));
                return Task.CompletedTask;
            }
        }

        [TestMethod]
        public async Task BringingEveryoneMovesEachPlayerOfTheRoomIntoTheOtherEvenTheFallenAsync()
        {
            var host = new MovingHost();
            _host = host;
            var run = Run(new Script());
            var first = await PlayerInFirstRoomAsync();
            var second = await PlayerInFirstRoomAsync();
            var fallen = await PlayerInFirstRoomAsync();
            await PlayerInRoomAsync(_second);

            fallen.Character.IsAlive = false;

            run.BringEveryone(1, 2, new Spot(5, 6));
            await run.TickAsync();

            CollectionAssert.AreEquivalent(new[]
            {
                (first.Character.CharacterId, _second.MapInstanceId, (short)5, (short)6),
                (second.Character.CharacterId, _second.MapInstanceId, (short)5, (short)6),
                (fallen.Character.CharacterId, _second.MapInstanceId, (short)5, (short)6)
            }, host.Moved);
        }

        [TestMethod]
        public async Task ATeleportMovesOnlyThePlayersWithinReachOfTheSpotAsync()
        {
            _first = World.GetBaseMap(TestWorld.TestMapId);
            var run = Run(new Script());
            var near = await World.CreateSessionAsync();
            near.Character.PositionX = 1;
            near.Character.PositionY = 1;
            var far = await World.CreateSessionAsync();
            far.Character.PositionX = 3;
            far.Character.PositionY = 3;
            await run.EnteredAsync(near, _first.MapInstanceId);
            await run.EnteredAsync(far, _first.MapInstanceId);

            run.Teleport(1, new Spot(0, 0), 4, new Spot(2, 0));
            await run.TickAsync();

            Assert.AreEqual(((short)2, (short)0), (near.Character.PositionX, near.Character.PositionY));
            Assert.AreEqual(((short)3, (short)3), (far.Character.PositionX, far.Character.PositionY));
        }

        [TestMethod]
        public async Task ARandomTeleportMovesOnlyAsManyStandingPlayersAsAskedAsync()
        {
            _first = World.GetBaseMap(TestWorld.TestMapId);
            var run = Run(new Script());
            var players = new List<ClientSession>();
            for (var i = 0; i < 3; i++)
            {
                var session = await World.CreateSessionAsync();
                session.Character.PositionX = 1;
                session.Character.PositionY = 1;
                await run.EnteredAsync(session, _first.MapInstanceId);
                players.Add(session);
            }

            players[2].Character.IsAlive = false;

            run.TeleportRandomPlayers(1, 1, new Spot(3, 3));
            await run.TickAsync();

            Assert.AreEqual(1, players.Count(p => p.Character.PositionX == 3 && p.Character.PositionY == 3));
            Assert.AreEqual(((short)1, (short)1), (players[2].Character.PositionX, players[2].Character.PositionY));

            run.TeleportRandomPlayers(1, 5, new Spot(3, 3));
            await run.TickAsync();

            Assert.AreEqual(2, players.Count(p => p.Character.PositionX == 3 && p.Character.PositionY == 3));
            Assert.AreEqual(((short)1, (short)1), (players[2].Character.PositionX, players[2].Character.PositionY));
        }

        [TestMethod]
        public async Task AnEscortJoinsThePlayerWhoComesNearAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.SummonNpcs(1, new NpcSpawn(Grunt, new Spot(2, 2), IsEscort: true))
            });
            var player = await PlayerInFirstRoomAsync();
            player.Character.PositionX = 1;
            player.Character.PositionY = 1;
            await run.EnteredAsync(player, _first.MapInstanceId);

            await run.TickAsync();

            var escort = _first.EnumerateNpcs().Single();
            Assert.AreEqual(player.Character.CharacterId, escort.LeaderId);
            var joined = player.LastPackets.OfType<CtlPacket>().Single();
            Assert.AreEqual(escort.VisualId, joined.PetId);
            Assert.AreEqual(player.Character.CharacterId, escort.GenerateIn().InNonPlayerSubPacket?.Owner);
        }

        [TestMethod]
        public async Task ATickAfterTheEscortsRoomClosedIsNoFailureAsync()
        {
            var logger = new Mock<ILogger>();
            var run = Run(new Script
            {
                Enter = r => r.SummonNpcs(1, new NpcSpawn(Grunt, new Spot(2, 2), IsEscort: true))
            }, logger: logger.Object);
            await run.StartAsync();
            Assert.IsTrue(_first.EnumerateNpcs().Single().IsEscort);
            await _first.DisposeAsync();

            await run.TickAsync();

            Assert.IsEmpty(logger.Invocations.Where(i => i.Arguments.Contains(LogLevel.Error)).SelectMany(i => i.Arguments.OfType<Exception>()));
        }

        [TestMethod]
        [DataRow((short)7, true)]
        [DataRow((short)8, false)]
        public async Task AnEscortJoinsFromFiveCellsAwayAsync(short x, bool joins)
        {
            var run = Run(new Script
            {
                Enter = r => r.SummonNpcs(1, new NpcSpawn(Grunt, new Spot(2, 2), IsEscort: true))
            });
            var player = await PlayerInFirstRoomAsync();
            player.Character.PositionX = x;
            player.Character.PositionY = 2;
            await run.EnteredAsync(player, _first.MapInstanceId);

            await run.TickAsync();

            Assert.AreEqual(joins, _first.EnumerateNpcs().Single().LeaderId == player.Character.CharacterId);
        }

        [TestMethod]
        public async Task AnEscortJoinsWhileItIsFightingAsync()
        {
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.SummonNpcs(1, new NpcSpawn(Grunt, new Spot(2, 2), IsEscort: true));
                    r.Summon(1, new MonsterSpawn(Grunt, new Spot(3, 3)));
                }
            });
            var player = await PlayerInFirstRoomAsync();
            player.Character.PositionX = 1;
            player.Character.PositionY = 1;
            await run.EnteredAsync(player, _first.MapInstanceId);
            var escort = _first.EnumerateNpcs().Single();
            World.Create<AggroService>().Engage(escort, _first.EnumerateMonsters().Single());

            await run.TickAsync();

            Assert.AreEqual(player.Character.CharacterId, escort.LeaderId);
        }

        [TestMethod]
        public async Task AnNpcOfATimeSpaceHasTwiceTheHpOfItsKindAsync()
        {
            var run = Run(new Script { Enter = r => r.SummonNpcs(1, new NpcSpawn(Villager, new Spot(2, 2))) });
            var player = await PlayerInFirstRoomAsync();

            await run.EnteredAsync(player, _first.MapInstanceId);
            await run.TickAsync();

            var villager = _first.EnumerateNpcs().Single();
            Assert.AreEqual((20, 20), (villager.Hp, villager.MaxHp));
        }

        [TestMethod]
        [DataRow(MapInstanceType.TimeSpaceInstance, true)]
        [DataRow(MapInstanceType.RaidInstance, false)]
        public async Task AnNpcOfATimeSpaceWalksEvenWhenItsKindStandsStillAsync(MapInstanceType type, bool walks)
        {
            _first.MapInstanceType = type;
            var run = Run(new Script { Enter = r => r.SummonNpcs(1, new NpcSpawn(Villager, new Spot(2, 2))) });
            var player = await PlayerInFirstRoomAsync();

            await run.EnteredAsync(player, _first.MapInstanceId);
            await run.TickAsync();

            var villager = _first.EnumerateNpcs().Single();
            Assert.AreEqual((walks, walks), (villager.IsMoving, villager.NpcMonster.CanWalk));
        }

        [TestMethod]
        public async Task AProtectedNpcTheScriptSendsAlongJoinsThePlayerNearItAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.SummonNpcs(1, new NpcSpawn(Villager, new Spot(2, 2), IsProtected: true))
            });
            var player = await PlayerInFirstRoomAsync();
            player.Character.PositionX = 1;
            player.Character.PositionY = 1;
            await run.EnteredAsync(player, _first.MapInstanceId);
            await run.TickAsync();
            var guard = _first.EnumerateNpcs().Single();
            Assert.AreEqual(0, guard.LeaderId);

            await run.RunStepAsync(_first.MapInstanceId, r => r.EscortNpcs(1, Villager));
            await run.TickAsync();

            Assert.IsTrue(guard.IsEscort);
            Assert.IsTrue(guard.IsProtected);
            Assert.AreEqual(player.Character.CharacterId, guard.LeaderId);
        }

        [TestMethod]
        public async Task AnEscortWhoseLeaderLeftJoinsTheNextPlayerWhoComesNearAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.SummonNpcs(1, new NpcSpawn(Grunt, new Spot(2, 2), IsEscort: true))
            });
            var leader = await PlayerInFirstRoomAsync();
            var other = await PlayerInFirstRoomAsync();
            await run.EnteredAsync(leader, _first.MapInstanceId);
            _first.EnumerateNpcs().Single().LeaderId = leader.Character.CharacterId;
            leader.Character.PositionX = 30;
            World.SessionRegistry.Unregister(leader.ConnectedChannel.Id);
            other.Character.PositionX = 1;
            other.Character.PositionY = 1;

            run.PlayerLeft(leader.Character.CharacterId);
            await run.TickAsync();

            Assert.AreEqual(other.Character.CharacterId, _first.EnumerateNpcs().Single().LeaderId);
            Assert.AreEqual(1, other.LastPackets.OfType<CtlPacket>().Count());
        }

        [TestMethod]
        public async Task AnEscortKeepsItsLeaderWhenSomeoneElseLeavesAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.SummonNpcs(1, new NpcSpawn(Grunt, new Spot(2, 2), IsEscort: true))
            });
            var leader = await PlayerInFirstRoomAsync();
            var other = await PlayerInFirstRoomAsync();
            await run.EnteredAsync(leader, _first.MapInstanceId);
            _first.EnumerateNpcs().Single().LeaderId = leader.Character.CharacterId;

            run.PlayerLeft(other.Character.CharacterId);
            await run.TickAsync();

            Assert.AreEqual(leader.Character.CharacterId, _first.EnumerateNpcs().Single().LeaderId);
        }

        [TestMethod]
        public async Task AFallenPlayerWhoLeftCanFallAgainOnceBackAsync()
        {
            var run = Run(new Script());
            var player = await PlayerInFirstRoomAsync();
            await run.PlayerDownAsync(player.Character);

            run.PlayerLeft(player.Character.CharacterId);
            await run.TickAsync();

            Assert.IsFalse(run.IsDown(player.Character.CharacterId));
        }

        [TestMethod]
        public async Task TheClockRunsAgainOnceThePlayerHoldingATalkOpenLeavesAsync()
        {
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.StartClock(TimeSpan.FromSeconds(60));
                    r.Dialog(1, 7);
                }
            });
            var talking = await PlayerInFirstRoomAsync();
            await run.StartAsync();

            run.PlayerLeft(talking.Character.CharacterId);
            await run.TickAsync();
            World.Clock.AdvanceSeconds(60);
            await run.TickAsync();

            Assert.AreEqual(EndStateType.Timeout, run.EndState);
        }

        [TestMethod]
        public async Task AnOrdinaryNpcNeverJoinsAPlayerAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.SummonNpcs(1, new NpcSpawn(Grunt, new Spot(2, 2)))
            });
            var player = await PlayerInFirstRoomAsync();
            player.Character.PositionX = 1;
            player.Character.PositionY = 1;
            await run.EnteredAsync(player, _first.MapInstanceId);

            await run.TickAsync();

            Assert.AreEqual(0, _first.EnumerateNpcs().Single().LeaderId);
            Assert.IsFalse(player.LastPackets.OfType<CtlPacket>().Any());
        }

        [TestMethod]
        public async Task AHunterIsSetOnTheLastPlayerToArriveAsync()
        {
            var run = Run(new Script());
            var first = await PlayerInFirstRoomAsync();
            var last = await PlayerInFirstRoomAsync();
            last.Character.PositionX = 3;
            last.Character.PositionY = 2;
            await run.EnteredAsync(first, _first.MapInstanceId);
            await run.EnteredAsync(last, _first.MapInstanceId);

            run.Hunt(1, Grunt);
            await run.TickAsync();

            var hunter = _first.EnumerateMonsters().Single();
            Assert.AreEqual((short)3, hunter.PositionX);
            Assert.AreEqual((short)2, hunter.PositionY);
            Assert.AreEqual(last.Character.VisualId, World.Create<AggroService>().Current(hunter).TargetVisualId);
        }

        [TestMethod]
        public async Task AHunterStillComesWhenTheLastPlayerToArriveHasFallenAsync()
        {
            var run = Run(new Script());
            var last = await PlayerInFirstRoomAsync();
            await run.EnteredAsync(last, _first.MapInstanceId);
            last.Character.Hp = 0;

            run.Hunt(1, Grunt);
            await run.TickAsync();

            Assert.AreEqual(1, _first.EnumerateMonsters().Count());
        }

        [TestMethod]
        public async Task ADismissedMonsterLeavesTheRoomAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1)))
            });
            await run.StartAsync();

            run.Dismiss(1, Grunt);
            await run.TickAsync();

            Assert.IsFalse(_first.EnumerateMonsters().Single().IsAlive);
        }

        [TestMethod]
        public async Task DismissingARoomTakesAllItsMonstersAwayAsync()
        {
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1)), new MonsterSpawn(Grunt, new Spot(2, 1)));
                    r.Summon(2, new MonsterSpawn(Grunt, new Spot(1, 1)));
                }
            });
            await run.StartAsync();

            run.Dismiss(1);
            await run.TickAsync();

            Assert.IsFalse(_first.EnumerateMonsters().Any(m => m.IsAlive));
            Assert.AreEqual(0, run.MonstersAlive(1));
            Assert.IsTrue(_second.EnumerateMonsters().Single().IsAlive);
        }

        [TestMethod]
        public async Task AnAllyIsSetAgainstTheMonstersAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.SummonNpcs(1, new NpcSpawn(Villager, new Spot(2, 2), IsAlly: true), new NpcSpawn(Villager, new Spot(3, 2)))
            });

            await run.StartAsync();

            var npcs = _first.EnumerateNpcs().OrderBy(n => n.PositionX).ToList();
            Assert.IsTrue(npcs[0].IsHostile);
            Assert.IsFalse(npcs[1].IsHostile);
        }

        [TestMethod]
        public async Task AnNpcsOwnDeathStepRunsWhenItFallsAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.SummonNpcs(1, new NpcSpawn(Grunt, new Spot(2, 2), IsAlly: true,
                    OnDeath: d => d.Summon(1, new MonsterSpawn(Grunt, new Spot(7, 1)))))
            });
            await run.StartAsync();
            var deathStep = _first.EnumerateNpcs().Single().DeathStep ?? throw new AssertFailedException("No death step.");

            await run.RunStepAsync(_first.MapInstanceId, deathStep);

            Assert.AreEqual((short)7, _first.EnumerateMonsters().Single().PositionX);
            Assert.AreEqual(1, run.MonstersAlive(1));
        }

        [TestMethod]
        public async Task AFallenNpcThatIsNoEscortRunsItsDeathStepAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.SummonNpcs(1, new NpcSpawn(Grunt, new Spot(2, 2), IsAlly: true,
                    OnDeath: d => d.Summon(1, new MonsterSpawn(Grunt, new Spot(7, 1)))))
            });
            await run.StartAsync();
            World.Freeze<Mock<IScriptedInstanceService>>().Setup(s => s.GetRun(_first.MapInstanceId)).Returns(run);
            var npc = _first.EnumerateNpcs().Single();

            await World.Create<TimeSpaceProgressHandler>().Handle(new EntityDiedEvent(npc, null));

            Assert.AreEqual((short)7, _first.EnumerateMonsters().Single().PositionX);
            Assert.IsNull(run.EndState);
        }

        [TestMethod]
        public async Task AnItemPickedUpInARoomOfTheRunReachesTheScriptAsync()
        {
            var script = new Script();
            var run = Run(script);
            await run.StartAsync();
            World.Freeze<Mock<IScriptedInstanceService>>().Setup(s => s.GetRun(_second.MapInstanceId)).Returns(run);
            var session = await PlayerInRoomAsync(_second);

            await World.Create<TimeSpaceProgressHandler>().Handle(new ItemsReceivedEvent(session.Character, 1012, 2));

            CollectionAssert.AreEqual(new[] { "enter", "collected(2,1012)" }, script.Calls);
        }

        [TestMethod]
        public async Task AnItemPickedUpOutsideAnyRunTellsNoScriptAsync()
        {
            var service = World.Freeze<Mock<IScriptedInstanceService>>();
            var session = await PlayerInRoomAsync(_second);

            await World.Create<TimeSpaceProgressHandler>().Handle(new ItemsReceivedEvent(session.Character, 1012, 2));

            service.Verify(s => s.GetRun(_second.MapInstanceId), Times.Once);
        }

        [TestMethod]
        public async Task EnteringARoomOfTheRunReachesTheScriptAsync()
        {
            var script = new Script();
            var run = Run(script);
            World.Freeze<Mock<IScriptedInstanceService>>().Setup(s => s.GetRun(_second.MapInstanceId)).Returns(run);
            var session = await PlayerInRoomAsync(_second);

            await World.Create<TimeSpaceProgressHandler>().Handle(new MapInstanceEnteredEvent(session, _second, _first));

            CollectionAssert.Contains(script.Calls, "entered(2)");
        }

        [TestMethod]
        public async Task APlacedItemLiesOnItsCellForAnyoneAsync()
        {
            var run = Run(new Script { Enter = r => r.PlaceItem(2, 1012, new Spot(3, 1)) });

            await run.StartAsync();

            var item = _second.GetMapItemBundles().Single();
            Assert.AreEqual((short)1012, item.VNum);
            Assert.AreEqual((short)3, item.PositionX);
            Assert.AreEqual((short)1, item.PositionY);
            Assert.IsNull(item.OwnerId);
        }

        [TestMethod]
        public async Task PickingUpTheItemToCollectLetsThePartyOutAsync()
        {
            var script = new Script(0, new InstanceObjective(ObjectiveKind.CollectItem, 1059, 1))
            {
                Enter = r => r.SpawnExit(1, new Spot(3, 3), locked: false),
                Exit = (r, _) => r.Succeed()
            };
            var run = Run(script);
            await run.StartAsync();

            await run.ItemCollectedAsync(_second.MapInstanceId, 1012, 1);
            await run.ExitReachedAsync(_first.MapInstanceId);
            Assert.IsNull(run.EndState);

            await run.ItemCollectedAsync(_second.MapInstanceId, 1059, 1);
            await run.ExitReachedAsync(_first.MapInstanceId);
            Assert.AreEqual(EndStateType.Success, run.EndState);
            CollectionAssert.IsSubsetOf(new[] { "collected(2,1012)", "collected(2,1059)" }, script.Calls);
        }

        [TestMethod]
        public async Task RatesApplyToTheirRoomOnlyAsync()
        {
            var run = Run(new Script { Enter = r => r.SetRates(1, 3, 2) });

            await run.StartAsync();

            Assert.AreEqual(3, _first.XpRate);
            Assert.AreEqual(2, _first.DropRate);
            Assert.AreEqual(1, _second.XpRate);
        }

        [TestMethod]
        public async Task ARunJoiningAnEventLateStartsPartWayThroughItsTimelineAsync()
        {
            _host = new LateHost();
            var script = new Script { Enter = r => r.At(TimeSpan.FromMinutes(3), s => s.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1)))) };
            var run = Run(script);

            await run.StartAsync();
            Assert.AreEqual(TimeSpan.FromMinutes(5), run.Elapsed);

            await run.TickAsync();
            await run.TickAsync();
            Assert.AreEqual(1, _first.EnumerateMonsters().Count());
        }

        private sealed class LateHost : IInstanceRunHost
        {
            public string Name => "test";

            public TimeSpan AlreadyElapsed => TimeSpan.FromMinutes(5);

            public Task EndedAsync(ScriptedInstanceRun run, EndStateType state) => Task.CompletedTask;

            public Task ReturnAsync(NosCore.GameObject.Networking.ClientSession.ClientSession session) =>
                Task.CompletedTask;
        }

        [TestMethod]
        public async Task AStepDueBetweenTwoTicksIsPlayedAtItsOwnMomentAsync()
        {
            var landed = new TaskCompletionSource<TimeSpan>(TaskCreationOptions.RunContinuationsAsynchronously);
            var script = new Script { Enter = r => r.At(TimeSpan.FromSeconds(1.65), s => landed.SetResult(s.Elapsed)) };
            var run = Run(script);
            await run.StartAsync();
            World.Clock.AdvanceSeconds(1);
            await run.TickAsync();

            World.Clock.AdvanceMilliseconds(649);
            await run.StartAsync();
            Assert.IsFalse(landed.Task.IsCompleted);
            World.Clock.AdvanceMilliseconds(1);

            Assert.AreEqual(TimeSpan.FromSeconds(1.65), await landed.Task.WaitAsync(TimeSpan.FromSeconds(30)));
        }

        [TestMethod]
        public async Task AScheduledStepRunsOnceItsTimeHasComeAsync()
        {
            var script = new Script { Enter = r => r.At(TimeSpan.FromSeconds(5), s => s.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1)))) };
            var run = Run(script);
            await run.StartAsync();

            World.Clock.AdvanceSeconds(4);
            await run.TickAsync();
            Assert.AreEqual(0, _first.EnumerateMonsters().Count());

            World.Clock.AdvanceSeconds(1);
            await run.TickAsync();
            await run.TickAsync();
            Assert.AreEqual(1, _first.EnumerateMonsters().Count());
        }

        [TestMethod]
        public async Task AWaveBringsInTheHostsMonstersAndCountsThemAsync()
        {
            _host = new Host();
            var run = Run(new Script { Enter = r => r.SummonWave(2, 1) });
            await run.StartAsync();

            Assert.AreEqual(3, _second.EnumerateMonsters().Count());
            Assert.AreEqual(3, run.MonstersAlive(2));

            await run.MonsterKilledAsync(_second.MapInstanceId, Grunt);

            Assert.AreEqual(2, run.MonstersAlive(2));
            Assert.AreEqual(0, run.MonstersAlive(1));
        }

        [TestMethod]
        public async Task TheEndingGoesToTheHostAndCancelsWhatIsStillScheduledAsync()
        {
            var host = new Host();
            _host = host;
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.At(TimeSpan.FromSeconds(5), s => s.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1))));
                    r.Succeed();
                }
            });
            await run.StartAsync();

            World.Clock.AdvanceSeconds(5);
            await run.TickAsync();

            CollectionAssert.AreEqual(new[] { EndStateType.Success }, host.Endings);
            Assert.AreEqual(0, _first.EnumerateMonsters().Count());
        }

        // A level 10 character killing five marked monsters of levels 6 to 10 in a row, as in a packet trace.
        [TestMethod]
        public async Task MarkedKillsInARowScoreFiveMoreEachAsync()
        {
            var run = Run(new Script());
            await run.StartAsync();

            var scores = new List<int>();
            foreach (var vNum in new[] { LevelSixMonster, LevelSixMonster, LevelNineMonster, LevelNineMonster, LevelTenMonster })
            {
                await run.MonsterKilledAsync(_first.MapInstanceId, vNum, isBonus: true, killerLevel: 10, scorer: Scorer);
                scores.Add(run.ScoreOf(Scorer));
            }

            CollectionAssert.AreEqual(new[] { 6, 17, 34, 56, 84 }, scores);
        }

        // A level 98 character killing level 33 monsters, only some of them marked, as in a packet trace.
        [TestMethod]
        public async Task AnUnmarkedKillScoresOneAndEndsTheChainAsync()
        {
            var run = Run(new Script());
            await run.StartAsync();

            var scores = new List<int>();
            foreach (var marked in new[] { true, false, false, true, false, true })
            {
                await run.MonsterKilledAsync(_first.MapInstanceId, LevelThirtyThreeMonster, marked, killerLevel: 98, scorer: Scorer);
                scores.Add(run.ScoreOf(Scorer));
            }

            CollectionAssert.AreEqual(new[] { 6, 7, 8, 14, 15, 21 }, scores);
        }

        // A level 17 character killing a level 27 monster, as in a packet trace.
        [TestMethod]
        public async Task AMonsterFarAboveItsKillerScoresFourAsync()
        {
            var run = Run(new Script());
            await run.StartAsync();

            await run.MonsterKilledAsync(_first.MapInstanceId, LevelTwentySevenMonster, isBonus: true, killerLevel: 17, scorer: Scorer);
            Assert.AreEqual(9, run.ScoreOf(Scorer));
            await run.MonsterKilledAsync(_first.MapInstanceId, LevelTwentySevenMonster, killerLevel: 17, scorer: Scorer);
            Assert.AreEqual(13, run.ScoreOf(Scorer));
        }

        [TestMethod]
        public async Task AKillNobodyIsCreditedWithScoresNothingAsync()
        {
            var run = Run(new Script());
            await run.StartAsync();

            await run.MonsterKilledAsync(_first.MapInstanceId, LevelTenMonster, isBonus: true);

            Assert.AreEqual(0, run.ScoreOf(Scorer));
        }

        [TestMethod]
        public async Task AMarkedKillNobodyIsCreditedWithEndsTheChainAsync()
        {
            var run = Run(new Script());
            await run.StartAsync();

            await run.MonsterKilledAsync(_first.MapInstanceId, LevelTenMonster, isBonus: true, killerLevel: 10, scorer: Scorer);
            await run.MonsterKilledAsync(_first.MapInstanceId, LevelTenMonster, isBonus: true);
            await run.MonsterKilledAsync(_first.MapInstanceId, LevelTenMonster, isBonus: true, killerLevel: 10, scorer: Scorer);

            Assert.AreEqual(8 + 8, run.ScoreOf(Scorer));
        }

        [TestMethod]
        public async Task AKillAfterTheRunEndedScoresNothingAsync()
        {
            var run = Run(new Script { Enter = r => r.Succeed() });
            await run.StartAsync();

            await run.MonsterKilledAsync(_first.MapInstanceId, LevelTenMonster, isBonus: true, killerLevel: 10, scorer: Scorer);

            Assert.AreEqual(0, run.ScoreOf(Scorer));
        }

        [TestMethod]
        public async Task ARoomClearedAfterTheRunEndedAddsNothingAsync()
        {
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.SetMonsterLocker(1, 1);
                    r.Succeed();
                }
            });
            await run.StartAsync();

            await run.MonsterKilledAsync(_first.MapInstanceId, LevelTenMonster, killerLevel: 10, scorer: Scorer);

            Assert.AreEqual(0, run.ScoreOf(Scorer));
        }

        [TestMethod]
        public async Task AMonstersKillStepRunsWhenItFellsAPlayerAsync()
        {
            var run = await StartWithAGruntCallingHelpOnAKillAsync();
            var grunt = _first.EnumerateMonsters().Single();

            await World.Create<TimeSpaceProgressHandler>()
                .Handle(new EntityDiedEvent((await PlayerInFirstRoomAsync()).Character, grunt));

            Assert.AreEqual(2, run.MonstersAlive(1));
        }

        [TestMethod]
        public async Task AMonsterFallingToAnotherRunsNoKillStepAsync()
        {
            var run = await StartWithAGruntCallingHelpOnAKillAsync();
            var grunt = _first.EnumerateMonsters().Single();

            await World.Create<TimeSpaceProgressHandler>().Handle(new EntityDiedEvent(grunt, grunt));

            Assert.AreEqual(0, run.MonstersAlive(1));
        }

        private async Task<ScriptedInstanceRun> StartWithAGruntCallingHelpOnAKillAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1),
                    OnKill: k => k.Summon(1, new MonsterSpawn(Grunt, new Spot(3, 1)))))
            });
            await run.StartAsync();
            World.Freeze<Mock<IScriptedInstanceService>>().Setup(s => s.GetRun(_first.MapInstanceId)).Returns(run);
            return run;
        }

        [TestMethod]
        public async Task TheKillersLevelIsTakenAtTheKillAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            session.Character.Level = 10;
            var died = new EntityDiedEvent(session.Character, session.Character);

            session.Character.Level = 11;

            Assert.AreEqual((byte)10, died.KillerLevel);
        }

        [TestMethod]
        public async Task APlayerSeesTheScoreOnEntryAndTheRoomsAfterAKillAndAClearedRoomAsync()
        {
            var run = Run(new Script { Enter = r => r.SetMonsterLocker(1, 1) });
            var session = await PlayerInFirstRoomAsync();
            await run.EnteredAsync(session, _first.MapInstanceId);

            await run.MonsterKilledAsync(_first.MapInstanceId, LevelTenMonster, isBonus: true, killerLevel: 10,
                scorer: session.Character.CharacterId);
            await TheClearDelayPassesAsync(run);

            CollectionAssert.AreEqual(new[] { 0, 8, 58 }, session.LastPackets.OfType<RnscPacket>().Select(p => p.Score).ToList());
            Assert.IsFalse(_first.LastPackets.OfType<RnscPacket>().Any());
        }

        [TestMethod]
        public async Task APartyMembersKillScoresForThemAloneButTheClearedRoomScoresForEveryoneInItAsync()
        {
            var run = Run(new Script { Enter = r => r.SetMonsterLocker(1, 2) });
            var me = await PlayerInFirstRoomAsync();
            var mate = await PlayerInFirstRoomAsync();
            await run.EnteredAsync(me, _first.MapInstanceId);
            await run.EnteredAsync(mate, _first.MapInstanceId);

            await run.MonsterKilledAsync(_first.MapInstanceId, LevelTenMonster, isBonus: true, killerLevel: 10,
                scorer: me.Character.CharacterId);
            await run.MonsterKilledAsync(_first.MapInstanceId, LevelTenMonster, killerLevel: 10,
                scorer: mate.Character.CharacterId);
            await TheClearDelayPassesAsync(run);

            Assert.AreEqual(8 + 50, run.ScoreOf(me.Character.CharacterId));
            Assert.AreEqual(3 + 50, run.ScoreOf(mate.Character.CharacterId));
        }

        [TestMethod]
        public async Task AFallResetsOnlyTheFallenPlayersScoreAndTellsTheRoomAsync()
        {
            var run = Run(new Script());
            var me = await PlayerInFirstRoomAsync();
            var mate = await PlayerInFirstRoomAsync();
            await run.MonsterKilledAsync(_first.MapInstanceId, LevelTenMonster, isBonus: true, killerLevel: 10,
                scorer: me.Character.CharacterId);
            await run.MonsterKilledAsync(_first.MapInstanceId, LevelTenMonster, isBonus: true, killerLevel: 10,
                scorer: mate.Character.CharacterId);
            _first.LastPackets.Clear();

            await run.ResetScoreAsync(mate.Character);

            Assert.AreEqual(0, run.ScoreOf(mate.Character.CharacterId));
            Assert.AreEqual(8, run.ScoreOf(me.Character.CharacterId));
            Assert.AreEqual(0, _first.LastPackets.OfType<RnscPacket>().Single().Score);
        }

        [TestMethod]
        public async Task AHostWithoutAScoreSendsNoneAsync()
        {
            _host = new Host();
            var run = Run(new Script { Enter = r => r.SetMonsterLocker(1, 1) });
            var session = await PlayerInFirstRoomAsync();
            await run.EnteredAsync(session, _first.MapInstanceId);

            await run.MonsterKilledAsync(_first.MapInstanceId, LevelTenMonster, isBonus: true, killerLevel: 10, scorer: Scorer);

            Assert.AreEqual(0, run.ScoreOf(Scorer));
            Assert.IsFalse(session.LastPackets.OfType<RnscPacket>().Any());
            Assert.IsFalse(_first.LastPackets.OfType<RnscPacket>().Any());
        }

        [TestMethod]
        public async Task TheMonsterAKillObjectiveCountsIsMarkedAsync()
        {
            var run = Run(new Script(0, new InstanceObjective(ObjectiveKind.KillMonster, LevelTenMonster, 1))
            {
                Enter = r => r.Summon(1, new MonsterSpawn(LevelTenMonster, new Spot(1, 1)), new MonsterSpawn(Grunt, new Spot(2, 1)))
            });

            await run.StartAsync();

            var monsters = _first.EnumerateMonsters().OrderBy(s => s.PositionX).ToList();
            Assert.IsTrue(monsters[0].IsObjective);
            Assert.IsFalse(monsters[1].IsObjective);
        }

        [TestMethod]
        public async Task TheMonsterARoomWaitsForIsMarkedAsync()
        {
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.SetMonsterLocker(1, 1, Grunt);
                    r.Summon(1, new MonsterSpawn(LevelTenMonster, new Spot(1, 1)), new MonsterSpawn(Grunt, new Spot(2, 1)));
                }
            });

            await run.StartAsync();

            var monsters = _first.EnumerateMonsters().OrderBy(s => s.PositionX).ToList();
            Assert.IsFalse(monsters[0].IsObjective);
            Assert.IsTrue(monsters[1].IsObjective);
        }

        [TestMethod]
        public async Task OneMonsterOfARoomFlashesAsync()
        {
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1)), new MonsterSpawn(Grunt, new Spot(2, 1)));
                    r.Summon(1, new MonsterSpawn(Grunt, new Spot(3, 1)));
                }
            });

            await run.StartAsync();

            Assert.AreEqual(826, _first.EnumerateMonsters().Single(m => m.IsBonus).Effect);
            Assert.AreEqual(2, _first.EnumerateMonsters().Count(m => m.Effect == 0));
        }

        [TestMethod]
        public async Task ARunWithoutAScoreMarksNoMonsterAsync()
        {
            _host = new Host();
            var run = Run(new Script { Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1))) });

            await run.StartAsync();

            Assert.IsFalse(_first.EnumerateMonsters().Any(m => m.IsBonus));
        }

        [TestMethod]
        public async Task KillingTheMarkedMonsterMarksAnotherOfItsRoomAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1)), new MonsterSpawn(Grunt, new Spot(2, 1)))
            });
            await run.StartAsync();
            var marked = _first.EnumerateMonsters().Single(m => m.IsBonus);
            marked.IsAlive = false;

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt, isBonus: true, killerLevel: 1);

            var next = _first.EnumerateMonsters().Single(m => m.IsAlive);
            Assert.IsTrue(next.IsBonus);
            Assert.AreEqual(826, next.Effect);
        }

        [TestMethod]
        public async Task WithNoMonsterLeftTheMarkGoesToTheNextOneSummonedAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1),
                    OnDeath: d => d.Summon(1, new MonsterSpawn(Grunt, new Spot(3, 1)))))
            });
            await run.StartAsync();
            var marked = _first.EnumerateMonsters().Single();
            marked.IsAlive = false;

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt, isBonus: true, marked.DeathStep, killerLevel: 1);

            var summoned = _first.EnumerateMonsters().Single(m => m.PositionX == 3);
            Assert.IsTrue(summoned.IsBonus);
            Assert.AreEqual(826, summoned.Effect);
        }

        [TestMethod]
        public async Task ARoomClockTakesTheMarkOffUntilItRunsOutAsync()
        {
            var run = Run(new Script { Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1))) });
            await run.StartAsync();
            var marked = _first.EnumerateMonsters().Single();
            Assert.IsTrue(marked.IsBonus);

            await run.RunStepAsync(_first.MapInstanceId, r =>
            {
                r.StartRoomClock(1, TimeSpan.FromSeconds(60));
                r.Summon(1, new MonsterSpawn(Grunt, new Spot(2, 1)));
            });

            Assert.IsFalse(_first.EnumerateMonsters().Any(m => m.IsBonus || m.Effect != 0));
            var sent = _first.LastPackets.OfType<EffectPacket>().Single();
            Assert.AreEqual((marked.VisualId, 0), (sent.VisualEntityId, sent.Id));

            await run.RunStepAsync(_first.MapInstanceId, r =>
            {
                r.StopRoomClock(1);
                r.Summon(1, new MonsterSpawn(Grunt, new Spot(3, 1)));
            });

            Assert.AreEqual(1, _first.EnumerateMonsters().Count(m => m.IsBonus));
        }

        [TestMethod]
        public async Task ARoomOnItsClockScoresOnceWhenTheClockRunsOutAsync()
        {
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.StartRoomClock(1, TimeSpan.FromSeconds(60));
                    r.At(TimeSpan.FromSeconds(60), over => over.StopRoomClock(1));
                    r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1)));
                }
            });
            var player = await PlayerInFirstRoomAsync();
            await run.StartAsync();

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await TheClearDelayPassesAsync(run);
            Assert.AreEqual(0, run.ScoreOf(player.Character.CharacterId));

            World.Clock.AdvanceSeconds(60);
            await run.TickAsync();

            Assert.AreEqual(50, run.ScoreOf(player.Character.CharacterId));
        }

        [TestMethod]
        public async Task ARoomEmptiedAMomentBeforeItsClockRunsOutScoresOnceAsync()
        {
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.StartRoomClock(1, TimeSpan.FromSeconds(60));
                    r.At(TimeSpan.FromSeconds(60), over => over.StopRoomClock(1));
                    r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1)));
                }
            });
            var player = await PlayerInFirstRoomAsync();
            await run.StartAsync();

            World.Clock.AdvanceSeconds(59);
            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            World.Clock.AdvanceSeconds(1);
            await run.TickAsync();
            await TheClearDelayPassesAsync(run);

            Assert.AreEqual(50, run.ScoreOf(player.Character.CharacterId));
        }

        [TestMethod]
        public async Task ARoomEmptiedBeforeItsClockRunsOutScoresOnceAsync()
        {
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.StartRoomClock(1, TimeSpan.FromSeconds(60));
                    r.At(TimeSpan.FromSeconds(60), over => over.StopRoomClock(1));
                    r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1)));
                },
                Cleared = (r, room) => r.StopRoomClock(room)
            });
            var player = await PlayerInFirstRoomAsync();
            await run.StartAsync();

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await TheClearDelayPassesAsync(run);
            Assert.AreEqual(50, run.ScoreOf(player.Character.CharacterId));

            World.Clock.AdvanceSeconds(60);
            await run.TickAsync();

            Assert.AreEqual(50, run.ScoreOf(player.Character.CharacterId));
        }

        [TestMethod]
        public async Task AMonstersOwnDeathStepRunsWhenItFallsAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1),
                    OnDeath: d => d.Summon(1, new MonsterSpawn(Grunt, new Spot(3, 1)))))
            });
            await run.StartAsync();
            var first = _first.EnumerateMonsters().Single();

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt, first.IsBonus, first.DeathStep);

            Assert.IsTrue(_first.EnumerateMonsters().Any(s => s.PositionX == 3));
            Assert.AreEqual(1, run.MonstersAlive(1));
        }

        [TestMethod]
        public async Task AMonstersHitStepRunsOnEachHitItSurvivesAsync()
        {
            var hits = 0;
            var run = Run(new Script { Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1), OnHit: _ => hits++)) });
            await run.StartAsync();
            var monster = _first.EnumerateMonsters().Single();

            await HitAsync(run, monster, 9);
            await HitAsync(run, monster, 8);

            Assert.AreEqual(2, hits);
        }

        [TestMethod]
        public async Task AnHpThresholdRunsOnceAsTheMonsterFallsBelowItAsync()
        {
            var crossed = new List<byte>();
            var run = Run(new Script
            {
                Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1), OnHpBelow:
                [
                    new HpThreshold(75, (_, _) => crossed.Add(75)),
                    new HpThreshold(50, (_, _) => crossed.Add(50))
                ]))
            });
            await run.StartAsync();
            var monster = _first.EnumerateMonsters().Single();

            await HitAsync(run, monster, 8);
            await HitAsync(run, monster, 7);
            await HitAsync(run, monster, 9);
            await HitAsync(run, monster, 3);

            CollectionAssert.AreEqual(new byte[] { 75, 50 }, crossed);
        }

        [TestMethod]
        public async Task AnHpThresholdIsToldWhereTheMonsterStandsByThenAsync()
        {
            Spot? where = null;
            var run = Run(new Script
            {
                Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1), OnHpBelow: [new HpThreshold(50, (_, at) => where = at)]))
            });
            await run.StartAsync();
            var monster = _first.EnumerateMonsters().Single();
            monster.PositionX = 7;
            monster.PositionY = 4;

            await HitAsync(run, monster, 3);

            Assert.AreEqual(new Spot(7, 4), where);
        }

        [TestMethod]
        public async Task AHitThatCrossesTwoThresholdsRunsBothAsync()
        {
            var crossed = new List<byte>();
            var run = Run(new Script
            {
                Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1), OnHpBelow:
                [
                    new HpThreshold(75, (_, _) => crossed.Add(75)),
                    new HpThreshold(50, (_, _) => crossed.Add(50))
                ]))
            });
            await run.StartAsync();

            await HitAsync(run, _first.EnumerateMonsters().Single(), 2);

            CollectionAssert.AreEqual(new byte[] { 75, 50 }, crossed);
        }

        [TestMethod]
        public async Task AThresholdAHitCrossedRunsThoughALaterHitKilledTheMonsterFirstAsync()
        {
            var crossed = new List<byte>();
            var run = Run(new Script
            {
                Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1), OnHpBelow:
                [
                    new HpThreshold(75, (_, _) => crossed.Add(75)),
                    new HpThreshold(50, (_, _) => crossed.Add(50))
                ]))
            });
            await run.StartAsync();
            var monster = _first.EnumerateMonsters().Single();
            monster.Hp = 0;
            monster.IsAlive = false;

            await HitAsync(run, monster, 6);

            CollectionAssert.AreEqual(new byte[] { 75 }, crossed);
        }

        [TestMethod]
        public async Task AHitStepCanActOnTheRunAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1),
                    OnHit: h => h.Summon(1, new MonsterSpawn(Grunt, new Spot(3, 1)))))
            });
            await run.StartAsync();

            await HitAsync(run, _first.EnumerateMonsters().Single(), 9);

            Assert.AreEqual(2, _first.EnumerateMonsters().Count());
        }

        [TestMethod]
        public async Task AHitOnAMonsterWithoutHitStepsLeavesTheRunAloneAsync()
        {
            var run = Run(new Script { Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1))) });
            await run.StartAsync();
            var service = World.Freeze<Mock<IScriptedInstanceService>>();
            var attacker = (await World.CreateSessionAsync()).Character;

            await World.Create<TimeSpaceProgressHandler>()
                .Handle(new EntityDamagedEvent(attacker, _first.EnumerateMonsters().Single(), 1, false, 9, 10));

            service.Verify(s => s.GetRun(It.IsAny<Guid>()), Times.Never);
        }

        [TestMethod]
        public async Task AKillingHitRunsNoHitStepAsync()
        {
            var service = World.Freeze<Mock<IScriptedInstanceService>>();
            var run = Run(new Script { Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1), OnHit: _ => { })) });
            await run.StartAsync();
            var attacker = (await World.CreateSessionAsync()).Character;

            await World.Create<TimeSpaceProgressHandler>()
                .Handle(new EntityDamagedEvent(attacker, _first.EnumerateMonsters().Single(), 10, true, 0, 10));

            service.Verify(s => s.GetRun(It.IsAny<Guid>()), Times.Never);
        }

        private Mock<IScriptedInstanceService>? _runs;

        private async Task HitAsync(ScriptedInstanceRun run, MonsterComponentBundle monster, int hpLeft)
        {
            if (_runs == null)
            {
                _runs = World.Freeze<Mock<IScriptedInstanceService>>();
                _runs.Setup(s => s.GetRun(_first.MapInstanceId)).Returns(run);
            }

            var attacker = (await World.CreateSessionAsync()).Character;
            await World.Create<TimeSpaceProgressHandler>()
                .Handle(new EntityDamagedEvent(attacker, monster, 1, false, hpLeft, hpLeft + 1));
        }

        [TestMethod]
        public void ACellAroundASpotIsWalkableAndWithinReach()
        {
            var run = Run(new Script());

            var cells = Enumerable.Range(0, 50).Select(_ => run.RandomCell(1, new Spot(1, 1), 1)).ToList();

            Assert.IsTrue(cells.All(c => c.X is >= 0 and <= 2 && c.Y is >= 0 and <= 2));
            Assert.AreEqual(new Spot(30, 30), run.RandomCell(1, new Spot(30, 30), 2));
        }

        [TestMethod]
        public void EachEntryLandsOnItsOwnWalkableCellNearTheStart()
        {
            var run = Run(new Script(new ScriptedInstanceDefinition
            {
                StartX = 1,
                StartY = 1,
                Rooms = [new InstanceRoom(1, 2004, 0, 0)]
            }));

            var cells = Enumerable.Range(0, 50).Select(_ => run.StartCell()).ToList();

            Assert.IsTrue(cells.All(c => c.X is >= 0 and <= 3 && c.Y is >= 0 and <= 3));
            Assert.IsTrue(cells.Distinct().Count() > 1);
        }

        [TestMethod]
        public void AStartTooFarFromAnyWalkableCellIsKept()
        {
            var run = Run(new Script(new ScriptedInstanceDefinition
            {
                StartX = 30,
                StartY = 30,
                Rooms = [new InstanceRoom(1, 2004, 0, 0)]
            }));

            Assert.AreEqual(new Spot(30, 30), run.StartCell());
        }

        [TestMethod]
        public async Task ARoomOfATimeSpaceClearsAMomentAfterItsLastMonsterFallsAsync()
        {
            var script = new Script { Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1))) };
            var run = Run(script);
            await run.StartAsync();

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            World.Clock.AdvanceSeconds(1);
            await run.TickAsync();
            CollectionAssert.DoesNotContain(script.Calls, "cleared(1)");

            await TheClearDelayPassesAsync(run);
            CollectionAssert.Contains(script.Calls, "cleared(1)");
        }

        [TestMethod]
        public async Task AMonsterArrivingBeforeTheClearKeepsTheRoomOpenUntilItFallsAsync()
        {
            var script = new Script { Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1))) };
            var run = Run(script);
            await run.StartAsync();

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await run.MonstersCalledAsync(_first.MapInstanceId, 1);
            await TheClearDelayPassesAsync(run);
            CollectionAssert.DoesNotContain(script.Calls, "cleared(1)");

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await TheClearDelayPassesAsync(run);
            Assert.AreEqual(1, script.Calls.Count(s => s == "cleared(1)"));
        }

        [TestMethod]
        public async Task ARoomWithoutALockerClearsWithItsLastMonsterAsync()
        {
            var script = new Script
            {
                Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1)), new MonsterSpawn(Grunt, new Spot(2, 1)))
            };
            var run = Run(script);
            await run.StartAsync();

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            CollectionAssert.DoesNotContain(script.Calls, "cleared(1)");
            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await TheClearDelayPassesAsync(run);

            Assert.AreEqual(1, script.Calls.Count(s => s == "cleared(1)"));
        }

        [TestMethod]
        public async Task AReinforcementKeepsTheRoomFromClearingAsync()
        {
            var script = new Script
            {
                Enter = r => r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1)))
            };
            var run = Run(script);
            await run.StartAsync();

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt,
                deathStep: d => d.Summon(1, new MonsterSpawn(Grunt, new Spot(2, 1))));

            CollectionAssert.DoesNotContain(script.Calls, "cleared(1)");
        }

        [TestMethod]
        public async Task EachRoomIsEnteredOnceAsync()
        {
            var script = new Script();
            var run = Run(script);
            var session = await World.CreateSessionAsync();

            await run.EnteredAsync(session, _first.MapInstanceId);
            await run.EnteredAsync(session, _second.MapInstanceId);
            await run.EnteredAsync(session, _first.MapInstanceId);

            CollectionAssert.AreEqual(new[] { "enter", "entered(1)", "entered(2)" }, script.Calls);
        }

        [TestMethod]
        public async Task TheExitOpensAndAsksTheScriptWhenReachedAsync()
        {
            var script = new Script
            {
                Enter = r => r.SpawnExit(1, new Spot(3, 3)),
                Cleared = (r, room) => r.UnlockExit(room),
                Exit = (r, _) => r.Succeed()
            };
            var run = Run(script);
            await run.StartAsync();
            var exit = _first.Portals.Single();
            Assert.AreEqual(PortalType.TsEndClosed, exit.Type);

            run.SetMonsterLocker(1, 1);
            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await TheClearDelayPassesAsync(run);
            Assert.AreEqual(PortalType.TsEnd, exit.Type);

            await run.ExitReachedAsync(_first.MapInstanceId);
            Assert.AreEqual(EndStateType.Success, run.EndState);
        }

        private sealed class ReturningHost : IInstanceRunHost
        {
            public List<long> Returned { get; } = [];

            public string Name => "test";

            public Task EndedAsync(ScriptedInstanceRun run, EndStateType state) => Task.CompletedTask;

            public Task ReturnAsync(NosCore.GameObject.Networking.ClientSession.ClientSession session)
            {
                Returned.Add(session.Character.CharacterId);
                return Task.CompletedTask;
            }
        }

        [TestMethod]
        public async Task TheWayHomeOpensAfterTheWinAndSendsWhoeverStepsInBackAsync()
        {
            var host = new ReturningHost();
            _host = host;
            var session = await PlayerInFirstRoomAsync();
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.Succeed();
                    r.SpawnWayOut(1, new Spot(3, 3));
                }
            });

            await run.StartAsync();

            Assert.AreEqual(EndStateType.Success, run.EndState);
            var wayOut = _first.Portals.Single();
            Assert.IsTrue(ScriptedInstanceRun.IsWayOut(wayOut));
            PacketAssert.AreEqual(new GpPacket
            {
                SourceX = 3,
                SourceY = 3,
                MapId = ScriptedInstanceRun.WayOutMapId,
                PortalType = PortalType.TsNormal,
                PortalId = wayOut.PortalId,
            }, _first.LastPackets.OfType<GpPacket>().Single());

            await run.LeaveAsync(session);

            CollectionAssert.AreEqual(new[] { session.Character.CharacterId }, host.Returned);
        }

        [TestMethod]
        public async Task AnUnlockedExitIsTakenOffBeforeItIsShownOpenAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.SpawnExit(1, new Spot(3, 3)),
                Cleared = (r, room) => r.UnlockExit(room)
            });
            await run.StartAsync();
            run.SetMonsterLocker(1, 1);
            _first.LastPackets.Clear();

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await TheClearDelayPassesAsync(run);

            var lines = _first.LastPackets.OfType<GpPacket>().ToList();
            Assert.HasCount(2, lines);
            Assert.AreEqual((PortalType.TsEndClosed, true), (lines[0].PortalType, lines[0].IsDisabled));
            Assert.AreEqual((PortalType.TsEnd, false), (lines[1].PortalType, lines[1].IsDisabled));
        }

        [TestMethod]
        public async Task TheExitHoldsThePartyUntilTheMonsterToKillFallsAsync()
        {
            var run = Run(new Script(0, new InstanceObjective(ObjectiveKind.KillMonster, Boss, 1))
            {
                Enter = r => r.SpawnExit(1, new Spot(3, 3), locked: false),
                Exit = (r, _) => r.Succeed()
            });
            await run.StartAsync();

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await run.ExitReachedAsync(_first.MapInstanceId);
            Assert.IsNull(run.EndState);
            Assert.IsTrue(_first.LastPackets.OfType<MsgiPacket>().Any(m => m.Message == Game18NConstString.HaveIncompleteMission));

            await run.MonsterKilledAsync(_first.MapInstanceId, Boss);
            await run.ExitReachedAsync(_first.MapInstanceId);
            Assert.AreEqual(EndStateType.Success, run.EndState);
        }

        [TestMethod]
        public async Task TheExitHoldsThePartyUntilEnoughObjectsAreUsedAsync()
        {
            var run = Run(new Script(0, new InstanceObjective(ObjectiveKind.UseObject, 1055, 2))
            {
                Enter = r =>
                {
                    r.SpawnExit(1, new Spot(3, 3), locked: false);
                    r.PlaceButton(1, 1, new Spot(2, 2), 1055, 1056, kind: ButtonKind.Sculpture);
                    r.PlaceButton(2, 1, new Spot(2, 2), 1055, 1056, kind: ButtonKind.Sculpture);
                },
                Exit = (r, _) => r.Succeed()
            });
            await run.StartAsync();

            await run.UseButtonAsync(_first.MapInstanceId, 1, 1);
            await run.ExitReachedAsync(_first.MapInstanceId);
            Assert.IsNull(run.EndState);

            await run.UseButtonAsync(_second.MapInstanceId, 1, 1);
            await run.ExitReachedAsync(_first.MapInstanceId);
            Assert.AreEqual(EndStateType.Success, run.EndState);
        }

        [TestMethod]
        public async Task ADecoyLeverIsPulledButCountsForNoObjectiveAsync()
        {
            var run = Run(new Script(0, new InstanceObjective(ObjectiveKind.UseObject, 1135, 1))
            {
                Enter = r =>
                {
                    r.SpawnExit(1, new Spot(3, 3), locked: false);
                    r.PlaceButton(1, 1, new Spot(2, 2), 1135, 1136, kind: ButtonKind.Decoy);
                    r.PlaceButton(1, 2, new Spot(2, 4), 1135, 1136);
                },
                Exit = (r, _) => r.Succeed()
            });
            await run.StartAsync();
            Assert.AreEqual(((short)1, (short)1), run.LeversOf(1));

            await run.UseButtonAsync(_first.MapInstanceId, 1, 1);
            Assert.IsTrue(run.IsButtonOn(1, 1));
            Assert.AreEqual(((short)1, (short)1), run.LeversOf(1));
            await run.ExitReachedAsync(_first.MapInstanceId);
            Assert.IsNull(run.EndState);

            await run.UseButtonAsync(_first.MapInstanceId, 2, 1);
            Assert.AreEqual(((short)1, (short)0), run.LeversOf(1));
            await run.ExitReachedAsync(_first.MapInstanceId);
            Assert.AreEqual(EndStateType.Success, run.EndState);
        }

        [TestMethod]
        public async Task AddedTimeRaisesTheClockAndItsLimitAsync()
        {
            var extended = Run(new Script
            {
                Enter = r =>
                {
                    r.StartClock(TimeSpan.FromMinutes(2));
                    r.AddClockTime(TimeSpan.FromSeconds(80));
                }
            });
            await extended.StartAsync();

            var clock = _first.LastPackets.OfType<EventPacket>().Last(s => s.Type == EventPacketType.TSTimer);
            Assert.AreEqual(2000, clock.Parameter);
            Assert.AreEqual(2000, clock.SecondParameter);
        }

        [TestMethod]
        public async Task AddedTimeThatStaysUnderTheLimitKeepsTheLimitAsync()
        {
            // Traced: 14 s left of a 180 s clock, a room clear adds 60 s, and the clock shows 74 s left of 180.
            await PlayerInFirstRoomAsync();
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.StartClock(TimeSpan.FromSeconds(180));
                    r.PlaceButton(1, 1, new Spot(2, 2), 1055, 1056);
                },
                Button = r => r.AddClockTime(TimeSpan.FromSeconds(60))
            });
            await run.StartAsync();
            World.Clock.AdvanceSeconds(166);

            await run.UseButtonAsync(_first.MapInstanceId, 1, 1);
            await run.TickAsync();

            var clock = _first.LastPackets.OfType<EventPacket>().Last(s => s.Type == EventPacketType.TSTimer);
            Assert.AreEqual(740, clock.Parameter);
            Assert.AreEqual(1800, clock.SecondParameter);
        }

        [TestMethod]
        public async Task TheRunKeepsTheWholePercentOfItsClockLeftWhenItEndsAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.StartClock(TimeSpan.FromSeconds(200)),
                Exit = (r, _) => r.Succeed()
            });
            await run.StartAsync();
            World.Clock.AdvanceSeconds(101);

            await run.ExitReachedAsync(_first.MapInstanceId);

            Assert.AreEqual(49, run.PercentOfClockLeft);
        }

        [TestMethod]
        public async Task ARunWithoutAClockEndsWithNoneOfItLeftAsync()
        {
            var run = Run(new Script { Exit = (r, _) => r.Succeed() });
            await run.StartAsync();

            await run.ExitReachedAsync(_first.MapInstanceId);

            Assert.AreEqual(0, run.PercentOfClockLeft);
        }

        [TestMethod]
        public async Task TheRoomClockStartsAndStopsAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.StartRoomClock(1, TimeSpan.FromMinutes(3)),
                Cleared = (r, room) => r.StopRoomClock(room)
            });
            await run.StartAsync();
            var started = _first.LastPackets.OfType<EventPacket>().Last(s => s.Type == EventPacketType.RedTimer);
            Assert.AreEqual(1800, started.Parameter);
            Assert.AreEqual(EventTimerState.Running, started.State);

            run.SetMonsterLocker(1, 1);
            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await TheClearDelayPassesAsync(run);

            var stopped = _first.LastPackets.OfType<EventPacket>().Last(s => s.Type == EventPacketType.RedTimer);
            Assert.AreEqual(EventTimerState.Stopped, stopped.State);
        }

        [TestMethod]
        public async Task APlayerWhoEntersARoomOnAClockSeesTheTimeLeftAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            var run = Run(new Script { Enter = r => r.StartRoomClock(1, TimeSpan.FromSeconds(60)) });
            await run.StartAsync();
            World.Clock.AdvanceSeconds(20);
            session.LastPackets.Clear();

            await run.EnteredAsync(session, _first.MapInstanceId);

            var clock = session.LastPackets.OfType<EventPacket>().Single(s => s.Type == EventPacketType.RedTimer);
            Assert.AreEqual(EventTimerState.Running, clock.State);
            Assert.AreEqual(400, clock.Parameter);
            Assert.AreEqual(400, clock.SecondParameter);
        }

        [TestMethod]
        public async Task APlayerWhoEntersARoomWhoseClockStoppedSeesNeitherClockNorGoalAsync()
        {
            var session = await PlayerInFirstRoomAsync();
            ObjectiveText("You are trapped!");
            var run = Run(new Script
            {
                Enter = r =>
                {
                    r.StartRoomClock(1, TimeSpan.FromSeconds(60));
                    r.Objective(1, LanguageKey.TIMESPACE_GOAL_DARK_TRAP_ONE_MINUTE);
                }
            });
            await run.StartAsync();
            run.StopRoomClock(1);
            await run.TickAsync();
            session.LastPackets.Clear();

            await run.EnteredAsync(session, _first.MapInstanceId);

            Assert.IsFalse(session.LastPackets.OfType<EventPacket>().Any(s => s.Type == EventPacketType.RedTimer));
            Assert.IsFalse(session.LastPackets.OfType<SinfoPacket>().Any(s => s.Message != string.Empty));
        }

        [TestMethod]
        public async Task ADialogOpensForThePlayersInTheRoomAsync()
        {
            var run = Run(new Script { Enter = r => r.Dialog(1, 6111) });
            var session = await PlayerInFirstRoomAsync();

            await run.StartAsync();

            var request = session.LastPackets.OfType<NpcReqPacket>().Single();
            Assert.AreEqual(VisualType.Player, request.Type);
            Assert.AreEqual(session.Character.CharacterId, request.TargetId);
            Assert.AreEqual(6111L, request.Data);
        }

        [TestMethod]
        public async Task SummonedNpcsStandInTheRoomAsync()
        {
            var run = Run(new Script { Enter = r => r.SummonNpcs(1, new NpcSpawn(Grunt, new Spot(2, 2))) });

            await run.StartAsync();

            var npc = _first.EnumerateNpcs().Single();
            Assert.AreEqual(Grunt, npc.VNum);
            Assert.AreEqual(1, run.NpcsSummoned);
        }

        [TestMethod]
        public async Task AnAlliedEscortStaysAnAllyInTheNextRoomAsync()
        {
            var run = Run(new Script { Enter = r => r.SummonNpcs(1, new NpcSpawn(Villager, new Spot(2, 2), IsEscort: true, IsAlly: true)) });
            var session = await PlayerInFirstRoomAsync();
            await run.EnteredAsync(session, _first.MapInstanceId);
            _first.EnumerateNpcs().Single().LeaderId = session.Character.CharacterId;

            session.Character.MapInstance = _second;
            session.Character.PositionX = 1;
            session.Character.PositionY = 0;
            await run.EnteredAsync(session, _second.MapInstanceId);

            Assert.IsTrue(_second.EnumerateNpcs().Single().IsHostile);
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task ALedEscortFollowsItsLeaderIntoTheNextRoomAsync(bool isProtected)
        {
            var run = Run(new Script
            {
                Enter = r => r.SummonNpcs(1, new NpcSpawn(Grunt, new Spot(2, 2), IsEscort: true, IsProtected: isProtected))
            });
            var session = await PlayerInFirstRoomAsync();
            await run.EnteredAsync(session, _first.MapInstanceId);
            var escort = _first.EnumerateNpcs().Single();
            escort.LeaderId = session.Character.CharacterId;
            escort.Hp = 4;

            session.Character.MapInstance = _second;
            session.Character.PositionX = 1;
            session.Character.PositionY = 0;
            await run.EnteredAsync(session, _second.MapInstanceId);

            Assert.AreEqual(0, _first.EnumerateNpcs().Count());
            var moved = _second.EnumerateNpcs().Single();
            Assert.AreEqual(session.Character.CharacterId, moved.LeaderId);
            Assert.IsTrue(moved.IsEscort);
            Assert.AreEqual(isProtected, moved.IsProtected);
            Assert.AreEqual(4, moved.Hp);
            Assert.AreEqual((short)1, moved.PositionX);

            await run.NpcFellAsync(_second.MapInstanceId, moved.VisualId, moved.VNum);

            Assert.AreEqual(1, run.NpcsLost);
        }

        [TestMethod]
        public async Task AnEscortNobodyLeadsStaysInItsRoomAsync()
        {
            var run = Run(new Script { Enter = r => r.SummonNpcs(1, new NpcSpawn(Grunt, new Spot(2, 2), IsEscort: true)) });
            var session = await PlayerInFirstRoomAsync();
            await run.EnteredAsync(session, _first.MapInstanceId);

            session.Character.MapInstance = _second;
            await run.EnteredAsync(session, _second.MapInstanceId);

            Assert.AreEqual(1, _first.EnumerateNpcs().Count());
            Assert.AreEqual(0, _second.EnumerateNpcs().Count());
        }

        [TestMethod]
        public async Task TheRunFailsWhenTheEscortFallsAsync()
        {
            var run = Run(new Script());
            await run.StartAsync();

            await run.ProtectedNpcFellAsync(_first.MapInstanceId);
            await FailureDelayPassesAsync(run);

            Assert.AreEqual(EndStateType.Fail, run.EndState);
        }

        private async Task FailureDelayPassesAsync(ScriptedInstanceRun run)
        {
            World.Clock.AdvanceSeconds(2);
            await run.TickAsync();
        }

        [TestMethod]
        public async Task AnEscortFallingOnARoomDoesNotWaitForATriggerWaitingOnThatRoomAsync()
        {
            var scriptRunning = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var run = Run(new Script
            {
                Enter = r =>
                {
                    scriptRunning.SetResult();
                    r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1)));
                }
            });
            var start = Task.CompletedTask;

            await _first.Executor.RunAsync(async () =>
            {
                using (ExecutionContext.SuppressFlow())
                {
                    start = Task.Run(run.StartAsync);
                }

                await scriptRunning.Task;
                await run.ProtectedNpcFellAsync(_first.MapInstanceId).WaitAsync(TimeSpan.FromSeconds(5));
            });
            await start;

            Assert.AreEqual(1, _first.EnumerateMonsters().Count());
            Assert.IsTrue(await EventuallyAsync(() =>
            {
                World.Clock.AdvanceSeconds(2);
                _ = run.TickAsync();
                return run.EndState == EndStateType.Fail;
            }));
        }

        [TestMethod]
        public async Task AKillOnARoomDoesNotWaitForATriggerWaitingOnThatRoomAsync()
        {
            var scriptRunning = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var cleared = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var run = Run(new Script
            {
                Enter = r =>
                {
                    scriptRunning.SetResult();
                    r.SetMonsterLocker(1, 1);
                    r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1)));
                },
                Cleared = (_, _) => cleared.SetResult()
            });
            var start = Task.CompletedTask;

            await _first.Executor.RunAsync(async () =>
            {
                using (ExecutionContext.SuppressFlow())
                {
                    start = Task.Run(run.StartAsync);
                }

                await scriptRunning.Task;
                await run.MonsterKilledAsync(_first.MapInstanceId, Grunt).WaitAsync(TimeSpan.FromSeconds(5));
            });
            await start;
            await run.TickAsync();
            await TheClearDelayPassesAsync(run);

            await cleared.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.AreEqual(1, _first.EnumerateMonsters().Count());
            Assert.AreEqual(1, run.MonstersKilled);
        }

        [TestMethod]
        public async Task AnExitReachedAfterAnEscortFellComesAfterItAsync()
        {
            var scriptRunning = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var run = Run(new Script
            {
                Enter = r =>
                {
                    scriptRunning.SetResult();
                    r.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1)));
                },
                Exit = (r, _) => r.Succeed()
            });
            var start = Task.CompletedTask;
            var exit = Task.CompletedTask;

            await _first.Executor.RunAsync(async () =>
            {
                using (ExecutionContext.SuppressFlow())
                {
                    start = Task.Run(run.StartAsync);
                }

                await scriptRunning.Task;
                await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
                await run.ProtectedNpcFellAsync(_first.MapInstanceId);
                using (ExecutionContext.SuppressFlow())
                {
                    exit = Task.Run(() => run.ExitReachedAsync(_first.MapInstanceId));
                }

                await Task.Delay(100);
            });
            await Task.WhenAll(start, exit);
            await FailureDelayPassesAsync(run);

            Assert.AreEqual(EndStateType.Fail, run.EndState);
        }

        [TestMethod]
        public async Task ATriggerRaisedByAnotherOfTheRunsTriggersRunsAfterItAsync()
        {
            var run = Run(new Script { Exit = (r, _) => r.Succeed() });
            await run.StartAsync();

            await run.RunHostAsync(() => run.ExitReachedAsync(_first.MapInstanceId)).WaitAsync(TimeSpan.FromSeconds(5));

            Assert.IsTrue(await EventuallyAsync(() => run.EndState == EndStateType.Success));
        }

        [TestMethod]
        public async Task AClockRunningOutSeenFromARoomsWorkStillEndsTheRunAsATimeoutAsync()
        {
            var run = Run(new Script { Enter = r => r.StartClock(TimeSpan.FromMinutes(1)) });
            var player = await PlayerInFirstRoomAsync();
            await run.StartAsync();
            World.Clock.AdvanceSeconds(60);

            await _first.Executor.RunAsync(run.TickAsync);

            Assert.IsTrue(await EventuallyAsync(() => player.LastPackets.OfType<ScoreFailedPacket>().Any()));
            Assert.AreEqual(EndStateType.Timeout, run.EndState);
            PacketAssert.AreEqual(new ScoreFailedPacket { EndState = EndStateType.Timeout },
                player.LastPackets.OfType<ScoreFailedPacket>().Single());
        }

        [TestMethod]
        public async Task AFailureReachesAPlayerWalkingBetweenTwoRoomsAsync()
        {
            var run = Run(new Script { Enter = r => r.StartClock(TimeSpan.FromMinutes(1)) });
            var player = await PlayerInRoomAsync(_second);
            await run.StartAsync();
            Assert.AreEqual(0, _second.Sessions.Count, "the player is on their way, on no room's channel yet");

            World.Clock.AdvanceSeconds(60);
            await run.TickAsync();

            PacketAssert.AreEqual(new ScoreFailedPacket { EndState = EndStateType.Timeout },
                player.LastPackets.OfType<ScoreFailedPacket>().Single());
        }

        [TestMethod]
        public async Task AnNpcFallingDuringARoomsWorkIsStillCountedAsync()
        {
            var run = Run(new Script { Enter = r => r.SummonNpcs(1, new NpcSpawn(Grunt, new Spot(2, 2))) });
            await run.StartAsync();
            var npc = _first.EnumerateNpcs().Single();

            await _first.Executor.RunAsync(() => run.NpcFellAsync(_first.MapInstanceId, npc.VisualId, npc.VNum));

            Assert.IsTrue(await EventuallyAsync(() => run.NpcsLost == 1));
        }

        [TestMethod]
        [DataRow(false, 0)]
        [DataRow(true, 1)]
        public async Task AnNpcsFallCountsAsAKillOnlyInARoomThatCountsThemAsync(bool counts, int kills)
        {
            var script = new Script
            {
                Enter = r =>
                {
                    r.SummonNpcs(1, new NpcSpawn(Grunt, new Spot(2, 2)));
                    if (counts)
                    {
                        r.CountNpcFalls(1);
                    }
                }
            };
            var run = Run(script);
            await run.StartAsync();
            var npc = _first.EnumerateNpcs().Single();

            await run.NpcFellAsync(_first.MapInstanceId, npc.VisualId, npc.VNum);
            await run.NpcFellAsync(_first.MapInstanceId, npc.VisualId, npc.VNum);

            Assert.AreEqual((kills, kills, 0), (run.KillsIn(1), script.Calls.Count(c => c == $"killed(1,{Grunt})"), run.MonstersKilled));
        }

        [TestMethod]
        public async Task KillsDuringARoomsWorkReachTheScriptInTheOrderTheyHappenedAsync()
        {
            var script = new Script();
            var run = Run(script);
            await run.StartAsync();

            await _first.Executor.RunAsync(async () =>
            {
                await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
                await run.MonsterKilledAsync(_first.MapInstanceId, Boss);
            });

            Assert.IsTrue(await EventuallyAsync(() => script.Calls.Count == 3));
            CollectionAssert.AreEqual(new[] { "enter", $"killed(1,{Grunt})", $"killed(1,{Boss})" }, script.Calls);
        }

        // What a room's own work raises reaches the run once that work is over, so it is waited for.
        private static async Task<bool> EventuallyAsync(Func<bool> condition)
        {
            for (var i = 0; i < 100 && !condition(); i++)
            {
                await Task.Delay(50);
            }

            return condition();
        }

        [TestMethod]
        public async Task TheScoreCarriesTheRunningScoreAsync()
        {
            var run = Run(new Script { Enter = r => r.SetMonsterLocker(1, 1), Cleared = (r, _) => r.Succeed() });
            var session = await PlayerInFirstRoomAsync();
            session.Character.Level = 1;
            await run.EnteredAsync(session, _first.MapInstanceId);

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt, killerLevel: 1, scorer: session.Character.CharacterId);
            await TheClearDelayPassesAsync(run);

            var score = session.LastPackets.OfType<ScorePacket>().Single();
            Assert.AreEqual(52, score.Points);
        }

        [TestMethod]
        public async Task TheScoreCarriesTheGoldEarnedPerKillAsync()
        {
            var run = Run(new Script(new ScriptedInstanceDefinition { GoldPerKill = 60 })
            {
                Enter = r => r.SetMonsterLocker(1, 1),
                Cleared = (r, _) => r.Succeed()
            });
            var session = await PlayerInFirstRoomAsync();
            await run.EnteredAsync(session, _first.MapInstanceId);

            await run.MonsterKilledAsync(_first.MapInstanceId, Grunt);
            await TheClearDelayPassesAsync(run);

            Assert.AreEqual(60, session.LastPackets.OfType<ScorePacket>().Single().Gold);
        }
    }
}
