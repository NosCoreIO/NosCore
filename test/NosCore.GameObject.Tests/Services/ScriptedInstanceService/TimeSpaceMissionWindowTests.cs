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
using NosCore.GameObject.Messaging.Handlers.TimeSpace;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.TimeSpaces;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ScriptedInstanceService
{
    [TestClass]
    public class TimeSpaceMissionWindowTests
    {
        private const short Boss = 109;
        private const short Seal = 1048;
        private const short Artifact = 1059;
        private const short Bob = 317;
        private const short Talk = 7119;
        private const short OtherTalk = 7118;

        private TestWorld World;
        private ClientSession _session;
        private MapInstance _room;
        private ScriptedInstanceRun _run;
        private readonly Mock<ISessionGroup> _roomSessions = new();
        private readonly List<IPacket> _shownBeforeTheScore = [];

        private sealed class Script : InstanceScript
        {
            private readonly bool _withExit;

            public Script(ScriptedInstanceDefinition definition, bool withExit)
            {
                Definition = definition;
                _withExit = withExit;
            }

            public bool WonByPickUp { get; init; }

            public bool SummonsBob { get; init; }

            public bool KillsAllInTheFirstRoom { get; init; }

            public bool OpensTheTalk { get; init; }

            public override void OnRoomCleared(IInstanceRun run, int room)
            {
                if (KillsAllInTheFirstRoom && room == 1)
                {
                    run.CompleteKillAll();
                }
            }

            public override void OnExitReached(IInstanceRun run, int room) => run.Succeed();

            public override void OnItemCollected(IInstanceRun run, int room, short vNum)
            {
                if (WonByPickUp)
                {
                    run.Succeed();
                }
            }

            public override void OnFirstEnter(IInstanceRun run)
            {
                run.StartClock(TimeSpan.FromSeconds(60));
                if (_withExit)
                {
                    run.SpawnExit(1, new Spot(2, 2), locked: false);
                }

                if (SummonsBob)
                {
                    run.SummonNpcs(1, new NpcSpawn(Bob, new Spot(3, 3), IsProtected: true));
                }

                if (KillsAllInTheFirstRoom)
                {
                    run.Summon(1, new MonsterSpawn(Boss, new Spot(1, 1)));
                }

                if (OpensTheTalk)
                {
                    run.Dialog(1, Talk);
                }
            }
        }

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
        }

        [TestMethod]
        public async Task EnteringShowsTheLivesAndTheWayOut()
        {
            await new Spec("Entering a time-space with an exit shows its lives and that the exit is the goal")
                .Given(ATimeSpaceWith_LivesAndAnExit, (byte)3)
                .WhenAsync(ThePlayerEnters)
                .Then(ThePlayerShouldBeShown_, new MinfoPacket { GoToExit = true, MaxLives = 3 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EnteringShowsTheObjectivesStillToDo()
        {
            await new Spec("Entering a time-space whose goal is a kill and two seals shows both counters at zero, and no exit")
                .Given(ATimeSpaceWith_LivesKillingTheBossAndUsingTwoSeals, (byte)4)
                .WhenAsync(ThePlayerEnters)
                .Then(ThePlayerShouldBeShown_, new MinfoPacket
                {
                    KillMonster = new MinfoObjectiveSubPacket { Vnum = Boss, Current = 0, Total = 1 },
                    InteractObjects = new MinfoObjectiveSubPacket { Vnum = Seal, Current = 0, Total = 2 },
                    MaxLives = 4
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AKillTowardsTheObjectiveMovesItsCounter()
        {
            await new Spec("Killing the monster an objective counts shows the new count to the run")
                .Given(ATimeSpaceWith_LivesKillingTheBossAndUsingTwoSeals, (byte)4)
                .AndAsync(ThePlayerEnters)
                .WhenAsync(TheBossIsKilled)
                .Then(TheRunShouldBeShown_, new MinfoPacket
                {
                    KillMonster = new MinfoObjectiveSubPacket { Vnum = Boss, Current = 1, Total = 1 },
                    InteractObjects = new MinfoObjectiveSubPacket { Vnum = Seal, Current = 0, Total = 2 },
                    MaxLives = 4
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PickingUpTheItemToCollectMovesItsCounter()
        {
            await new Spec("Picking up the item a time-space asks for shows it collected to the run")
                .Given(ATimeSpaceWith_LivesCollectingTheArtifact, (byte)2)
                .AndAsync(ThePlayerEnters)
                .WhenAsync(TheArtifactIsPickedUp)
                .Then(TheRunShouldBeShown_, new MinfoPacket
                {
                    CollectItem = new MinfoObjectiveSubPacket { Vnum = Artifact, Current = 1, Total = 1 },
                    MaxLives = 2
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APickUpThatWinsTheRunStillShowsTheItemCollected()
        {
            await new Spec("Picking up the item that wins the run shows it collected before the run ends")
                .Given(ATimeSpaceWith_LivesWonByPickingUpTheArtifact, (byte)2)
                .AndAsync(ThePlayerEnters)
                .WhenAsync(TheArtifactIsPickedUp)
                .Then(TheRunShouldBeShown_, new MinfoPacket
                {
                    CollectItem = new MinfoObjectiveSubPacket { Vnum = Artifact, Current = 1, Total = 1 },
                    MaxLives = 2
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AKillThatCountsForNothingLeavesTheWindowAlone()
        {
            await new Spec("Killing a monster no objective counts sends no new window")
                .Given(ATimeSpaceWith_LivesKillingTheBossAndUsingTwoSeals, (byte)4)
                .AndAsync(ThePlayerEnters)
                .WhenAsync(AnotherMonsterIsKilled)
                .Then(TheRunShouldBeShownNoWindow)
                .ExecuteAsync();
        }

        // The window sent on the next room change still reads the time-space's lives.
        [TestMethod]
        public async Task ALostLifeLeavesTheWindowAlone()
        {
            await new Spec("A death that uses one of the party's lives sends no new window")
                .Given(ATimeSpaceWith_LivesAndAnExit, (byte)3)
                .AndAsync(ThePlayerEnters)
                .WhenAsync(ThePlayerDies)
                .Then(TheRunShouldBeShownNoWindow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheWindowKeepsTheTimeSpacesLivesAfterADeath()
        {
            await new Spec("A player entering after a death is shown the time-space's lives, not what is left")
                .Given(ATimeSpaceWith_LivesAndAnExit, (byte)3)
                .AndAsync(ThePlayerEnters)
                .AndAsync(ThePlayerDies)
                .WhenAsync(ThePlayerEntersAgain)
                .Then(ThePlayerShouldLastBeShown_, new MinfoPacket { GoToExit = true, MaxLives = 3 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EnteringATimeSpaceToClearShowsTheKillOfEverythingStillToDo()
        {
            await new Spec("Entering a time-space whose goal is killing every monster shows that goal pending")
                .Given(ATimeSpaceWith_LivesWhereEveryMonsterMustDie, (byte)2)
                .WhenAsync(ThePlayerEnters)
                .Then(ThePlayerShouldBeShown_, new MinfoPacket
                {
                    KillAllMonsters = MinfoObjectiveState.Pending, GoToExit = true, MaxLives = 2
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLastFightClearedShowsTheKillOfEverythingDone()
        {
            await new Spec("Clearing the fight the script calls the last one shows the kill of everything done")
                .Given(ATimeSpaceWith_LivesWhereEveryMonsterMustDie, (byte)2)
                .AndAsync(ThePlayerEnters)
                .WhenAsync(TheBossIsKilled)
                .Then(TheRunShouldBeShown_, new MinfoPacket
                {
                    KillAllMonsters = MinfoObjectiveState.Completed, GoToExit = true, MaxLives = 2
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheExitWaitsForTheKillOfEverything()
        {
            await new Spec("Reaching the exit before every monster is dead leaves the run going")
                .Given(ATimeSpaceWith_LivesWhereEveryMonsterMustDie, (byte)2)
                .AndAsync(ThePlayerEnters)
                .WhenAsync(TheExitIsReached)
                .Then(TheRunShouldStillBeGoing)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheExitLetsThePartyOutOnceEverythingIsKilled()
        {
            await new Spec("Reaching the exit once every monster is dead ends the run")
                .Given(ATimeSpaceWith_LivesWhereEveryMonsterMustDie, (byte)2)
                .AndAsync(ThePlayerEnters)
                .AndAsync(TheBossIsKilled)
                .WhenAsync(TheExitIsReached)
                .Then(TheRunShouldHaveEnded_, EndStateType.Success)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EnteringATimeSpaceWithAnNpcToProtectSaysSo()
        {
            await new Spec("Entering a time-space with an NPC to protect shows it in the mission window")
                .Given(ATimeSpaceWith_LivesAndBobToProtect, (byte)2)
                .WhenAsync(ThePlayerEnters)
                .Then(ThePlayerShouldBeShown_, new MinfoPacket { ProtectNpc = true, MaxLives = 2 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheProtectedNpcFallingFailsTheRunAMomentLater()
        {
            await new Spec("The protected NPC falling leaves the run going for a second, then fails it")
                .Given(ATimeSpaceWith_LivesAndBobToProtect, (byte)2, false)
                .AndAsync(ThePlayerEnters)
                .AndAsync(BobFalls)
                .AndAsync(_SecondsPass, 1)
                .Then(TheRunShouldStillBeGoing)
                .AndAsync(_SecondsPass, 1)
                .Then(TheRunShouldHaveEnded_, EndStateType.Fail)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFollowerNobodyHasToProtectFallingLeavesTheRunGoing()
        {
            await new Spec("A follower the mission window does not ask to protect can fall without losing the time-space")
                .Given(ATimeSpaceWith_LivesAndBobToProtect, (byte)2, false)
                .AndAsync(ThePlayerEnters)
                .And(BobOnlyFollows)
                .AndAsync(BobFalls)
                .WhenAsync(_SecondsPass, 3)
                .Then(TheRunShouldStillBeGoing)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheProtectedNpcFallingShowsTheFailedScoreAlone()
        {
            await new Spec("A time-space like 76 fails on the protected NPC's fall with the failed score alone")
                .Given(ATimeSpaceWith_LivesAndBobToProtect, (byte)2, false)
                .AndAsync(ThePlayerEnters)
                .AndAsync(BobFalls)
                .WhenAsync(_SecondsPass, 2)
                .Then(TheRunShouldNotBeToldTheMissionFailed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheProtectedNpcFallingCanBeAnnounced()
        {
            await new Spec("A time-space like 13 shows the failed-mission line before the failed score")
                .Given(ATimeSpaceWith_LivesAndBobToProtect, (byte)2, true)
                .AndAsync(ThePlayerEnters)
                .AndAsync(BobFalls)
                .WhenAsync(_SecondsPass, 2)
                .Then(TheRunShouldBeToldTheMissionFailedBeforeItsScore)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EnteringShowsTheTalkStillToHave()
        {
            await new Spec("Entering a time-space whose goal is a talk shows the talk counter at zero beside the way out")
                .Given(ATimeSpaceWith_LivesAndATalkToHave, (byte)3)
                .WhenAsync(ThePlayerEnters)
                .Then(ThePlayerShouldBeShown_, new MinfoPacket
                {
                    GoToExit = true,
                    Conversation = new MinfoConversationSubPacket { Had = 0, Total = 1 },
                    MaxLives = 3
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClosingTheTalkToHaveMovesItsCounter()
        {
            await new Spec("Closing the talk an objective counts shows it had to the run")
                .Given(ATimeSpaceWith_LivesAndATalkToHave, (byte)3)
                .AndAsync(ThePlayerEnters)
                .WhenAsync(TheTalkIsClosed)
                .Then(TheRunShouldBeShown_, new MinfoPacket
                {
                    GoToExit = true,
                    Conversation = new MinfoConversationSubPacket { Had = 1, Total = 1 },
                    MaxLives = 3
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATalkCountedWithOthersMovesTheSharedCounter()
        {
            await new Spec("Closing one of the talks a goal counts with others moves their shared counter")
                .Given(ATimeSpaceWith_LivesAndTwoTalksToHave, (byte)3)
                .AndAsync(ThePlayerEnters)
                .WhenAsync(TheTalkIsClosed)
                .Then(TheRunShouldBeShown_, new MinfoPacket
                {
                    GoToExit = true,
                    Conversation = new MinfoConversationSubPacket { Had = 1, Total = 2 },
                    MaxLives = 3
                })
                .ExecuteAsync();
        }

        private void ATimeSpaceWith_LivesAndTwoTalksToHave(byte lives) =>
            ATimeSpace(InstanceDefinitionBuilder.Named(1, "timespace", "timespace").WithLives(lives)
                .WithObjective(ObjectiveKind.Conversation, [OtherTalk, Talk], 2)
                .Build(), true, opensTheTalk: true);

        private void ATimeSpaceWith_LivesAndATalkToHave(byte lives) =>
            ATimeSpace(InstanceDefinitionBuilder.Named(1, "timespace", "timespace").WithLives(lives)
                .WithObjective(ObjectiveKind.Conversation, Talk, 1)
                .Build(), true, opensTheTalk: true);

        private Task TheTalkIsClosed() => _run.DialogClosedAsync(_session.Character.CharacterId);

        private void ATimeSpaceWith_LivesWhereEveryMonsterMustDie(byte lives) =>
            ATimeSpace(InstanceDefinitionBuilder.Named(1, "timespace", "timespace").WithLives(lives)
                .WithKillAllMonsters()
                .Build(), true, killsAllInTheFirstRoom: true);

        private void ATimeSpaceWith_LivesAndBobToProtect(byte lives, bool announcesFall) =>
            ATimeSpace(InstanceDefinitionBuilder.Named(1, "timespace", "timespace").WithLives(lives)
                .WithNpcToProtect(announcesFall)
                .Build(), false, summonsBob: true);

        private void ATimeSpaceWith_LivesAndBobToProtect(byte lives) => ATimeSpaceWith_LivesAndBobToProtect(lives, false);

        private async Task _SecondsPass(int seconds)
        {
            World.Clock.Advance(NodaTime.Duration.FromSeconds(seconds));
            await _run.TickAsync();
        }

        private void TheRunShouldNotBeToldTheMissionFailed()
        {
            Assert.IsTrue(_session.LastPackets.OfType<ScoreFailedPacket>().Any());
            Assert.IsFalse(PacketsShownToTheRun().OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.QuickMissionFailed));
        }

        private Task ThePlayerEntersAgain()
        {
            _session.LastPackets.Clear();
            return _run.EnteredAsync(_session, _room.MapInstanceId);
        }

        private void ThePlayerShouldLastBeShown_(MinfoPacket expected) =>
            PacketAssert.AreEqual(expected, _session.LastPackets.OfType<MinfoPacket>().Last());

        private Task TheExitIsReached() => _run.ExitReachedAsync(_room.MapInstanceId);

        private void BobOnlyFollows()
        {
            var bob = _room.EnumerateNpcs().Single(n => n.VNum == Bob);
            bob.IsEscort = true;
            bob.IsProtected = false;
        }

        private Task BobFalls()
        {
            World.Freeze<Mock<IScriptedInstanceService>>().Setup(s => s.GetRun(_room.MapInstanceId)).Returns(_run);
            var bob = _room.EnumerateNpcs().Single(n => n.VNum == Bob);
            return World.Create<TimeSpaceProgressHandler>().Handle(new EntityDiedEvent(bob, null));
        }

        private void TheRunShouldStillBeGoing() => Assert.IsNull(_run.EndState);

        private void TheRunShouldHaveEnded_(EndStateType state) => Assert.AreEqual(state, _run.EndState);

        private void TheRunShouldBeToldTheMissionFailedBeforeItsScore()
        {
            Assert.IsTrue(_shownBeforeTheScore.Any(p => p is MsgiPacket { Type: MessageType.Notification, Message: Game18NConstString.QuickMissionFailed }));
            Assert.IsTrue(_session.LastPackets.Any(p => p is ScoreFailedPacket { EndState: EndStateType.Fail }));
        }

        private void ATimeSpaceWith_LivesAndAnExit(byte lives) =>
            ATimeSpace(InstanceDefinitionBuilder.Named(1, "timespace", "timespace").WithLives(lives).Build(), true);

        private void ATimeSpaceWith_LivesKillingTheBossAndUsingTwoSeals(byte lives) =>
            ATimeSpace(InstanceDefinitionBuilder.Named(1, "timespace", "timespace").WithLives(lives)
                .WithObjective(ObjectiveKind.KillMonster, Boss, 1)
                .WithObjective(ObjectiveKind.UseObject, Seal, 2)
                .Build(), false);

        private void ATimeSpaceWith_LivesCollectingTheArtifact(byte lives) =>
            ATimeSpace(InstanceDefinitionBuilder.Named(1, "timespace", "timespace").WithLives(lives)
                .WithObjective(ObjectiveKind.CollectItem, Artifact, 1)
                .Build(), false);

        private void ATimeSpaceWith_LivesWonByPickingUpTheArtifact(byte lives) =>
            ATimeSpace(InstanceDefinitionBuilder.Named(1, "timespace", "timespace").WithLives(lives)
                .WithObjective(ObjectiveKind.CollectItem, Artifact, 1)
                .Build(), false, wonByPickUp: true);

        private Task TheArtifactIsPickedUp() => _run.ItemCollectedAsync(_room.MapInstanceId, Artifact, 1);

        private void ATimeSpace(ScriptedInstanceDefinition definition, bool withExit, bool wonByPickUp = false,
            bool summonsBob = false, bool killsAllInTheFirstRoom = false, bool opensTheTalk = false)
        {
            _room = World.CreateTimeSpaceRoom();
            _room.Sessions = _roomSessions.Object;
            _roomSessions.Setup(g => g.Broadcast(It.IsAny<IPacket[]>())).Returns(Task.CompletedTask).Callback<IPacket[]>(packets =>
            {
                if (!_session.LastPackets.OfType<ScoreFailedPacket>().Any())
                {
                    _shownBeforeTheScore.AddRange(packets);
                }
            });
            var script = new Script(definition, withExit)
            {
                WonByPickUp = wonByPickUp, SummonsBob = summonsBob, KillsAllInTheFirstRoom = killsAllInTheFirstRoom,
                OpensTheTalk = opensTheTalk
            };
            _run = World.CreateInstanceRun(
                World.CreateTimeSpaceRunHost(new GameObject.Services.ScriptedInstanceService.ScriptedInstance { ScriptedInstanceId = 1, MapId = 1, Logic = script }),
                script,
                new Dictionary<int, MapInstance> { [1] = _room },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog([
                    new NpcMonsterDto { NpcMonsterVNum = Bob, MaxHp = 10 },
                    new NpcMonsterDto { NpcMonsterVNum = Boss, MaxHp = 10, IsHostile = true }]));
            _session.Character.MapInstance = _room;
            World.SessionRegistry.UpdateCharacter(_session.Channel?.Id ?? string.Empty, _session.Character.CharacterId, _room.MapInstanceId);
        }

        private async Task ThePlayerEnters()
        {
            await _run.EnteredAsync(_session, _room.MapInstanceId);
            _roomSessions.Invocations.Clear();
        }

        private async Task TheBossIsKilled()
        {
            await _run.MonsterKilledAsync(_room.MapInstanceId, Boss);
            await _SecondsPass(2);
        }

        private Task AnotherMonsterIsKilled() => _run.MonsterKilledAsync(_room.MapInstanceId, 333);

        private Task ThePlayerDies()
        {
            _session.Character.IsAlive = false;
            _session.Character.Hp = 0;
            return _run.PlayerDownAsync(_session.Character);
        }

        private IEnumerable<IPacket> PacketsShownToTheRun() =>
            _roomSessions.Invocations.SelectMany(call => call.Arguments.OfType<IPacket[]>()).SelectMany(packets => packets);

        private IEnumerable<MinfoPacket> WindowsShownToTheRun() => PacketsShownToTheRun().OfType<MinfoPacket>();

        private void ThePlayerShouldBeShown_(MinfoPacket expected) =>
            PacketAssert.AreEqual(expected, _session.LastPackets.OfType<MinfoPacket>().Single());

        private void TheRunShouldBeShown_(MinfoPacket expected) =>
            PacketAssert.AreEqual(expected, WindowsShownToTheRun().Last());

        private void TheRunShouldBeShownNoWindow() => Assert.IsFalse(WindowsShownToTheRun().Any());
    }
}
