//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.ExperienceService;
using NosCore.Algorithm.JobExperienceService;
using NosCore.Algorithm.SkillPointService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.TimeSpace;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.TimeSpaces;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ScriptedInstanceService
{
    [TestClass]
    public class TimeSpaceScoreTests
    {
        private const short TimeSpaceId = 7;
        private const byte LevelMinimum = 10;
        private const byte JobLevel = 10;
        private const short Grunt = 58;
        private const short Villager = 59;
        private const long Gold = 7462;
        private const short Stone = 1184;

        // Each kill is of a monster one level above its killer; killing every monster of the room clears it.
        private const int KillPoints = 4;
        private const int RoomClearedPoints = 50;
        private const int RunningScore = 2 * KillPoints + RoomClearedPoints;

        // No clock, so only the Perfect stamps add to the running score: 30% for the monsters, 10% for the rooms
        // and 30% for the NPCs, each rounded down.
        private const int MonstersPerfectPoints = RunningScore * 30 / 100;
        private const int RoomsPerfectPoints = RunningScore * 10 / 100;
        private const int NpcsPerfectPoints = RunningScore * 30 / 100;
        private const int PerfectClearPoints = RunningScore + MonstersPerfectPoints + RoomsPerfectPoints + NpcsPerfectPoints;

        // The stamps take the same shares of a running score the kills add nothing to.
        private const int LoserModeClearPoints = RoomClearedPoints + 15 + 5 + 15;

        private TestWorld World;
        private ClientSession _session;
        private EndingWatcher _watcher;
        private MapInstance _room;
        private MapInstance _outside;
        private ScriptedInstanceRun _run;
        private readonly Mock<IGameEventDispatcher> _gameEvents = new();
        private Mock<IExperienceProgressionService> _progression;
        private ClientSession _second;
        private long _awarded;
        private Task<bool> _departure;
        private bool _leftBeforeTheRecord;

        private sealed class Script : InstanceScript
        {
            private readonly bool _succeeds;
            private readonly bool _hunts;
            private readonly bool _succeedsOnClear;

            public bool DismissesAtTheExit { get; init; }

            public bool LocksWithOneKill { get; init; }

            public Script(bool succeeds, bool hunts, bool succeedsOnClear = false)
            {
                _succeeds = succeeds;
                _hunts = hunts;
                _succeedsOnClear = succeedsOnClear;
                Definition = new ScriptedInstanceDefinition
                {
                    Id = TimeSpaceId,
                    Gold = Gold,
                    DrawItems = [new InstanceGift(1, 1), new InstanceGift(2, 1), new InstanceGift(3, 1)]
                };
            }

            public TimeSpan? Clock { get; init; }

            public override void OnFirstEnter(IInstanceRun run)
            {
                if (Clock is { } clock)
                {
                    run.StartClock(clock);
                }

                if (LocksWithOneKill)
                {
                    run.SetMonsterLocker(1, 1);
                }

                run.Summon(1, new MonsterSpawn(Grunt, new Spot(1, 1)), new MonsterSpawn(Grunt, new Spot(2, 1)));
                run.SummonNpcs(1, new NpcSpawn(Villager, new Spot(1, 2)), new NpcSpawn(Villager, new Spot(2, 2)));
                if (_hunts)
                {
                    run.Hunt(1, Grunt);
                }
            }

            public override void OnRoomCleared(IInstanceRun run, int room)
            {
                if (LocksWithOneKill)
                {
                    run.Dismiss(1);
                }

                if (_succeedsOnClear)
                {
                    run.Succeed();
                }
            }

            public override void OnExitReached(IInstanceRun run, int room)
            {
                if (DismissesAtTheExit)
                {
                    run.Dismiss(room);
                }

                if (_succeeds)
                {
                    run.Succeed();
                }
                else
                {
                    run.Fail();
                }
            }
        }

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.UseReal<IExperienceProgressionService, ExperienceProgressionService>();
            World.Inject(_gameEvents.Object);
            _session = await World.CreateSessionAsync();
            _session.Character.Level = LevelMinimum;
            _session.Character.JobLevel = JobLevel;
        }

        [TestMethod]
        public async Task AFirstClearShowsEveryCategoryPerfect()
        {
            await new Spec("A first clear that kills every monster and keeps every NPC alive scores a perfect first clear")
                .GivenAsync(ATimeSpaceThatSucceeds)
                .AndAsync(_MonstersAreKilled, 2)
                .And(TheClearIsRecordedWhenItSucceeds)
                .WhenAsync(TheExitIsReached)
                .Then(TheScoreShouldBe, new ScorePacket
                {
                    Points = PerfectClearPoints,
                    Experience = 60,
                    JobExperience = 10,
                    Gold = (int)Gold,
                    DrawRewardCount = 3,
                    MonstersKilled = 2,
                    RoomsExplored = 1,
                    NpcsLeft = 2,
                    Perfect = [true, true, true],
                    ClearType = TimeSpaceClearType.FirstClear,
                    Unknown = 1
                })
                .And(TheClearShouldBeRecorded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EachWholePercentOfTheClockLeftAddsFivePoints()
        {
            await new Spec("A perfect clear ending with 121 of its 200 s left, 60%, scores 300 more than the same clear without a clock")
                .GivenAsync(ATimeSpaceWithA_SecondClockThatSucceeds, 200)
                .AndAsync(_MonstersAreKilled, 2)
                .And(_SecondsPass, 77)
                .WhenAsync(TheExitIsReached)
                .Then(TheScorePointsShouldBe, PerfectClearPoints + 5 * 60)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARepeatedClearIsMarkedClearedBefore()
        {
            await new Spec("A time-space the character cleared before scores as a repeat")
                .Given(TheCharacterHasClearedItBefore)
                .AndAsync(ATimeSpaceThatSucceeds)
                .AndAsync(_MonstersAreKilled, 2)
                .WhenAsync(TheExitIsReached)
                .Then(TheScoreShouldBe, new ScorePacket
                {
                    Points = PerfectClearPoints,
                    Experience = 60,
                    JobExperience = 10,
                    Gold = (int)Gold,
                    DrawRewardCount = 3,
                    MonstersKilled = 2,
                    RoomsExplored = 1,
                    NpcsLeft = 2,
                    Perfect = [true, true, true],
                    ClearType = TimeSpaceClearType.ClearedBefore,
                    Unknown = 1
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALoserModeClearShowsNothingEarned()
        {
            await new Spec("A Loser Mode clear shows no kills, experience, gold or draw, and only its room and stamps score")
                .GivenAsync(ATimeSpaceThatSucceeds)
                .And(TheRunIsInLoserMode)
                .AndAsync(_MonstersAreKilled, 2)
                .WhenAsync(TheExitIsReached)
                .Then(TheScoreShouldBe, new ScorePacket
                {
                    Points = LoserModeClearPoints,
                    Experience = 0,
                    JobExperience = 0,
                    Gold = 0,
                    DrawRewardCount = 0,
                    MonstersKilled = 0,
                    RoomsExplored = 1,
                    NpcsLeft = 2,
                    Perfect = [true, true, true],
                    ClearType = TimeSpaceClearType.LoserMode,
                    Unknown = 1
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLastRoomsClearIsShownBeforeTheMissionClear()
        {
            await new Spec("When clearing the last room ends the run, its points are shown and counted before the Mission Clear")
                .GivenAsync(ATimeSpaceThatSucceedsWhenItsRoomIsCleared)
                .WhenAsync(_MonstersAreKilled, 2)
                .Then(TheRunningScoreShownWhenTheRunEndedShouldBe, RunningScore)
                .And(TheScorePointsShouldBe, PerfectClearPoints)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallenNpcAndASurvivingMonsterAreNotPerfect()
        {
            await new Spec("A clear that leaves a monster alive and loses an NPC counts the NPCs left and marks only the rooms perfect")
                .GivenAsync(ATimeSpaceThatSucceeds)
                .AndAsync(_MonstersAreKilled, 1)
                .AndAsync(AnNpcFalls)
                .WhenAsync(TheExitIsReached)
                .Then(TheScoreShouldBe, new ScorePacket
                {
                    Points = KillPoints,
                    Experience = 30,
                    JobExperience = 5,
                    Gold = (int)Gold,
                    DrawRewardCount = 3,
                    MonstersKilled = 1,
                    RoomsExplored = 1,
                    NpcsLeft = 1,
                    Perfect = [false, true, false],
                    ClearType = TimeSpaceClearType.FirstClear,
                    Unknown = 1
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MonstersTakenAwayLeaveTheMonstersPerfectWithoutCountingAsKills()
        {
            await new Spec("A clear that kills one monster and takes the other away is perfect on monsters and counts one kill")
                .GivenAsync(ATimeSpaceThatTakesItsMonstersAwayAtTheExit)
                .AndAsync(_MonstersAreKilled, 1)
                .WhenAsync(TheExitIsReached)
                .Then(TheKillsShouldBe_AndTheMonstersPerfect, (short)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MonstersTakenAwayByTheClearOfTheirRoomCountAsKills()
        {
            await new Spec("A room cleared by one kill whose clear takes the other monster away counts both")
                .GivenAsync(ATimeSpaceWhoseFirstKillClearsTheRoom)
                .AndAsync(_MonstersAreKilled, 1)
                .WhenAsync(TheExitIsReached)
                .Then(TheKillsShouldBe_AndTheMonstersPerfect, (short)2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASummonTakenAwayByTheClearOfItsRoomIsNoKill()
        {
            await new Spec("A room's clear that also takes the player's own summon away counts only the room's monsters")
                .GivenAsync(ATimeSpaceWhoseFirstKillClearsTheRoom)
                .And(ThePlayerHasASummonInTheRoom)
                .AndAsync(_MonstersAreKilled, 1)
                .WhenAsync(TheExitIsReached)
                .Then(TheKillsShouldBe_AndTheMonstersPerfect, (short)2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHuntingMonsterLeftAliveKeepsTheMonstersFromBeingPerfect()
        {
            await new Spec("A clear that kills the two monsters set in the room but not the one hunting the player is not perfect on monsters")
                .GivenAsync(ATimeSpaceWithAHunterThatSucceeds)
                .AndAsync(_MonstersAreKilled, 2)
                .WhenAsync(TheExitIsReached)
                .Then(TheScoreShouldBe, new ScorePacket
                {
                    Points = RunningScore + RoomsPerfectPoints + NpcsPerfectPoints,
                    Experience = 60,
                    JobExperience = 10,
                    Gold = (int)Gold,
                    DrawRewardCount = 3,
                    MonstersKilled = 2,
                    RoomsExplored = 1,
                    NpcsLeft = 2,
                    Perfect = [false, true, true],
                    ClearType = TimeSpaceClearType.FirstClear,
                    Unknown = 1
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AClearClosesTheRunsWindowsBeforeTheScoreAndShowsTheClearedMapAfterIt()
        {
            await new Spec("A clear closes the clock and the mission window, then shows the score, the act progress and the cleared room map")
                .GivenAsync(ATimeSpaceThatSucceeds)
                .WhenAsync(TheExitIsReached)
                .Then(TheEndShouldGoWindowsClosedScoreActProgressClearedMap)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedRunShowsTheFailedScore()
        {
            await new Spec("A failed run shows only its end state and no cleared score")
                .GivenAsync(ATimeSpaceThatFails)
                .AndAsync(_MonstersAreKilled, 2)
                .WhenAsync(TheExitIsReached)
                .Then(TheFailedScoreShouldBe, EndStateType.Fail)
                .And(NoClearedScoreShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AClearAwardsTheBoostedExperienceAfterTheScore()
        {
            await new Spec("A level 10 character clearing a minimum level 10 time-space with 2 kills sees 60 and 10 and gains them with its low-level boost")
                .GivenAsync(ATimeSpaceThatSucceeds)
                .AndAsync(_MonstersAreKilled, 2)
                .WhenAsync(TheExitIsReached)
                .Then(TheScoreShouldShow_Experience_AndJobExperience, 60, 10)
                .And(TheCharacterShouldGain_Experience_AndJobExperienceAfterTheScore, 120L, 30L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnExperienceBuffAndTheRoomRateRaiseOnlyTheGain()
        {
            await new Spec("A doubled room rate and a +100% experience buff quadruple the gain but not the score")
                .GivenAsync(TheCharacterHasAnExperienceBuff)
                .AndAsync(ATimeSpaceThatSucceeds)
                .And(TheRoomRateIs_, 2)
                .AndAsync(_MonstersAreKilled, 2)
                .WhenAsync(TheExitIsReached)
                .Then(TheScoreShouldShow_Experience_AndJobExperience, 60, 10)
                .And(TheCharacterShouldGain_Experience_AndJobExperienceAfterTheScore, 480L, 120L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARewardThatFailsForOnePlayerStillRewardsTheOthers()
        {
            await new Spec("When the first player's experience cannot be awarded, the second still gets the score, the experience and the clear")
                .Given(TheFirstPlayersExperienceCannotBeAwarded)
                .AndAsync(ATimeSpaceThatSucceeds)
                .AndAsync(ASecondPlayerHasEntered)
                .WhenAsync(TheExitIsReached)
                .Then(TheSecondPlayerShouldBeRewarded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWhoIsGoneWhenTheRunFailsDoesNotKeepTheOthersFromHearingOfIt()
        {
            await new Spec("When one of three players leaves the world while the failure is told, both others are still counted as failed")
                .GivenAsync(ATimeSpaceThatFails)
                .AndAsync(ASecondPlayerHasEntered)
                .AndAsync(ASecondPlayerHasEntered)
                .And(AnotherPlayerLeavesAsTheFirstFailureIsRecorded)
                .WhenAsync(TheExitIsReached)
                .Then(TheFailureShouldBeRecordedFor_Players, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnExperienceAwardThatFailsHalfwayStillTakesTheStoneAndRecordsTheClear()
        {
            await new Spec("When the award throws after adding the experience, the stone is still taken, the clear recorded and the experience added once")
                .Given(TheExperienceAwardFailsAfterAddingIt)
                .AndAsync(ATimeSpaceOpenedWithAStoneThatSucceeds)
                .WhenAsync(TheExitIsReached)
                .Then(TheStoneShouldBeTaken)
                .And(TheClearShouldBeRecordedOnce)
                .And(TheExperienceShouldBeAddedOnce)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AKillAwardedWhileTheClearIsRewardedKeepsBothExperiences()
        {
            await ATimeSpaceThatSucceeds();
            await _MonstersAreKilled(2);
            var before = _session.Character.LevelXp;
            long whileHeld = -1;
            var exit = Task.CompletedTask;

            await _room.Executor.RunAsync(async () =>
            {
                using (System.Threading.ExecutionContext.SuppressFlow())
                {
                    exit = Task.Run(TheExitIsReached);
                }

                await Task.Delay(300);
                whileHeld = _session.Character.LevelXp;
                _session.Character.LevelXp += 100;
            });
            await exit.WaitAsync(TimeSpan.FromSeconds(5));
            for (var i = 0; i < 100 && _session.Character.LevelXp == before + 100; i++)
            {
                await Task.Delay(50);
            }

            Assert.AreEqual(before, whileHeld);
            Assert.IsTrue(_session.Character.LevelXp > before + 100);
        }

        [TestMethod]
        public async Task APlayerWhoChangesMapWhileTheClearIsRewardedGetsTheWholeReward()
        {
            await new Spec("A player who leaves the room while their clear's experience waits on it still gains it, gives up the stone and has the clear recorded")
                .Given(TheClearIsRecordedWhenItSucceeds)
                .AndAsync(ATimeSpaceOpenedWithAStoneThatSucceeds)
                .AndAsync(_MonstersAreKilled, 2)
                .WhenAsync(TheExitIsReachedWhileThePlayerChangesMap)
                .Then(TheCharacterShouldGain_Experience_AndJobExperienceAfterTheScore, 120L, 30L)
                .And(TheStoneShouldBeTaken)
                .And(TheClearShouldBeRecorded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWhoDropsAsTheClearIsRewardedLeavesOnceItIsRecorded()
        {
            await new Spec("A player whose connection drops as the score is sent stays in the world until the clear is recorded")
                .Given(ThePlayerDropsAsTheClearIsRecorded)
                .AndAsync(ATimeSpaceThatSucceeds)
                .WhenAsync(TheExitIsReached)
                .Then(TheClearShouldBeRecorded)
                .AndAsync(ThePlayerShouldHaveLeftOnlyAfterwards)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerAlreadyLeavingWhenTheRunIsWonGetsNoPartOfTheReward()
        {
            await new Spec("A player already leaving as the run is won, and saved without what it pays, is not told of a reward")
                .GivenAsync(ATimeSpaceThatSucceeds)
                .AndAsync(ThePlayerIsLeaving)
                .WhenAsync(TheExitIsReached)
                .Then(NoClearedScoreShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedRunAwardsNoExperience()
        {
            await new Spec("A failed run awards no experience")
                .GivenAsync(ATimeSpaceThatFails)
                .AndAsync(_MonstersAreKilled, 2)
                .WhenAsync(TheExitIsReached)
                .Then(NoExperienceShouldBeGained)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AClearAboveTheRecordBreaksIt()
        {
            await new Spec("A clear scoring 97 on a stone whose record is 96 becomes the record and tells the player")
                .GivenAsync(TheRecordIs_, PerfectClearPoints - 1)
                .AndAsync(ATimeSpaceThatSucceeds)
                .AndAsync(_MonstersAreKilled, 2)
                .WhenAsync(TheExitIsReached)
                .Then(ThePlayerShouldBeToldTheRecordIsBroken_, true)
                .AndAsync(TheRecordShouldBe_ByThePlayerAsync, PerfectClearPoints)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AClearBelowTheRecordKeepsIt()
        {
            await new Spec("A clear scoring 97 on a stone whose record is 98 leaves the record alone")
                .GivenAsync(TheRecordIs_, PerfectClearPoints + 1)
                .AndAsync(ATimeSpaceThatSucceeds)
                .AndAsync(_MonstersAreKilled, 2)
                .WhenAsync(TheExitIsReached)
                .Then(ThePlayerShouldBeToldTheRecordIsBroken_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedRunSetsNoRecord()
        {
            await new Spec("A failed run never becomes the record")
                .GivenAsync(TheRecordIs_, 0)
                .AndAsync(ATimeSpaceThatFails)
                .AndAsync(_MonstersAreKilled, 2)
                .WhenAsync(TheExitIsReached)
                .Then(ThePlayerShouldBeToldTheRecordIsBroken_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALevelTwentyCharacterScoresOneInTheLastField()
        {
            await new Spec("A character of level 20 or below gets 1 in the score's last field")
                .Given(TheCharacterIsLevel_, (byte)20)
                .AndAsync(ATimeSpaceThatSucceeds)
                .WhenAsync(TheExitIsReached)
                .Then(TheScoresLastFieldShouldBe_, (byte)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHighLevelCharacterScoresFifteenInTheLastField()
        {
            await new Spec("A character of level 76 gets 15 in the score's last field")
                .Given(TheCharacterIsLevel_, (byte)76)
                .AndAsync(ATimeSpaceThatSucceeds)
                .WhenAsync(TheExitIsReached)
                .Then(TheScoresLastFieldShouldBe_, (byte)15)
                .ExecuteAsync();
        }

        private async Task TheCharacterHasAnExperienceBuff()
        {
            var buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(buffs);
            await buffs.ApplyAsync(_session.Character, new CardDto { CardId = 684, Duration = 30000 },
                [new BCardDto { Type = BCardType.CardType.StanceAndExperience, SubType = 41, FirstData = 100, CardId = 684 }],
                _session.Character);
        }

        private void TheRoomRateIs_(int rate) => _room.XpRate = rate;

        private void TheFirstPlayersExperienceCannotBeAwarded()
        {
            var firstId = _session.Character.CharacterId;
            _progression = World.Freeze<Mock<IExperienceProgressionService>>();
            _progression.Setup(p => p.AddExperienceAsync(It.Is<PlayerComponentBundle>(c => c.CharacterId == firstId),
                    It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<int>()))
                .ThrowsAsync(new InvalidOperationException());
        }

        private void TheExperienceAwardFailsAfterAddingIt()
        {
            _progression = World.Freeze<Mock<IExperienceProgressionService>>();
            _progression.Setup(p => p.AddExperienceAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<long>(), It.IsAny<long>(),
                    It.IsAny<long>(), It.IsAny<long>(), It.IsAny<int>()))
                .Callback((PlayerComponentBundle player, long experience, long _, long _, long _, int _) =>
                {
                    _awarded += experience;
                    player.LevelXp += experience;
                })
                .ThrowsAsync(new InvalidOperationException());
        }

        private void TheStoneShouldBeTaken() => Assert.AreEqual(0, _session.Character.Inventory.CountItem(Stone));

        private void TheClearShouldBeRecordedOnce() =>
            _gameEvents.Verify(e => e.RaiseAsync(It.IsAny<ScriptedInstanceSucceededEvent>()), Times.Once);

        private void TheExperienceShouldBeAddedOnce()
        {
            _progression.Verify(p => p.AddExperienceAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<long>(), It.IsAny<long>(),
                It.IsAny<long>(), It.IsAny<long>(), It.IsAny<int>()), Times.Once);
            Assert.AreEqual(_awarded, _session.Character.LevelXp);
        }

        private async Task ASecondPlayerHasEntered()
        {
            _second = await World.CreateSessionAsync();
            _second.Character.Level = LevelMinimum;
            GameObject.Services.MapChangeService.MapChangeService.MovePlayer(_second, _second.Character.MapInstance, _room, null, null);
            World.SessionRegistry.UpdateCharacter(_second.Channel?.Id ?? string.Empty, _second.Character.CharacterId, _room.MapInstanceId);
            await _run.EnteredAsync(_second, _room.MapInstanceId);
        }

        private void AnotherPlayerLeavesAsTheFirstFailureIsRecorded()
        {
            var left = false;
            _gameEvents.Setup(e => e.RaiseAsync(It.IsAny<TimeSpaceFailedEvent>())).Returns((TimeSpaceFailedEvent _) =>
            {
                if (!left)
                {
                    left = true;
                    var next = _run.Players().Skip(1).First();
                    var world = next.Character.World;
                    world.DestroyEntity(next.Character.Entity);
                }

                return Task.CompletedTask;
            });
        }

        private void TheFailureShouldBeRecordedFor_Players(int players) =>
            _gameEvents.Verify(e => e.RaiseAsync(It.IsAny<TimeSpaceFailedEvent>()), Times.Exactly(players));

        private void TheSecondPlayerShouldBeRewarded()
        {
            var secondId = _second.Character.CharacterId;
            Assert.AreEqual(1, _second.LastPackets.OfType<ScorePacket>().Count());
            _progression.Verify(p => p.AddExperienceAsync(It.Is<PlayerComponentBundle>(c => c.CharacterId == secondId),
                It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<int>()), Times.Once);
            _gameEvents.Verify(e => e.RaiseAsync(It.Is<ScriptedInstanceSucceededEvent>(evt => evt.Character.CharacterId == secondId)),
                Times.Once);
        }

        private async Task TheRecordIs_(int score)
        {
            World.UseReal<ITimeSpaceRecordService, TimeSpaceRecordService>();
            if (score > 0)
            {
                var holder = await World.CreateSessionAsync();
                await World.Create<ITimeSpaceRecordService>().TryBreakAsync(TimeSpaceId, holder.Character.CharacterId, score);
            }
        }

        private void ThePlayerShouldBeToldTheRecordIsBroken_(bool told) =>
            Assert.AreEqual(told, _session.LastPackets.OfType<MsgiPacket>().Any(m => m.Message == Game18NConstString.BrokeRecordScore));

        private async Task TheRecordShouldBe_ByThePlayerAsync(int score)
        {
            var record = (await World.TimeSpaceRecordDao.Where(r => r.TimeSpaceId == TimeSpaceId).ToListAsync()).Single();
            Assert.AreEqual(((int?)score, (long?)_session.Character.CharacterId), (record?.Score, record?.CharacterId));
        }

        private void TheCharacterIsLevel_(byte level) => _session.Character.Level = level;

        private void TheScoresLastFieldShouldBe_(byte unknown) =>
            Assert.AreEqual(unknown, _session.LastPackets.OfType<ScorePacket>().Single().Unknown);

        private void TheCharacterHasClearedItBefore() =>
            _session.Character.CompletedTimeSpaces = ImmutableHashSet.Create(TimeSpaceId);

        private void TheRunIsInLoserMode() => _run.IsLoserMode = true;

        private void TheClearIsRecordedWhenItSucceeds()
        {
            var handler = World.Create<TimeSpaceSucceededHandler>();
            _gameEvents.Setup(e => e.RaiseAsync(It.IsAny<ScriptedInstanceSucceededEvent>()))
                .Returns((ScriptedInstanceSucceededEvent evt) => handler.Handle(evt));
        }

        private Task ATimeSpaceThatSucceeds() => ATimeSpaceAsync(true);

        private Task ATimeSpaceThatTakesItsMonstersAwayAtTheExit() =>
            ATimeSpaceAsync(true, script: new Script(true, false) { DismissesAtTheExit = true });

        private Task ATimeSpaceWhoseFirstKillClearsTheRoom() =>
            ATimeSpaceAsync(true, script: new Script(true, false) { LocksWithOneKill = true });

        private void ThePlayerHasASummonInTheRoom()
        {
            var summon = _room.SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = Grunt, MaxHp = 10, Level = 1 }, 2, 2, false);
            summon.World.AddComponent(summon.Entity, new SummonerComponent(_session.Character.Entity, true, null));
        }

        private void TheKillsShouldBe_AndTheMonstersPerfect(short kills)
        {
            var score = _session.LastPackets.OfType<ScorePacket>().Single();
            Assert.AreEqual((kills, true), (score.MonstersKilled, score.Perfect[0]));
        }

        private Task ATimeSpaceWithAHunterThatSucceeds() => ATimeSpaceAsync(true, hunts: true);

        private Task ATimeSpaceOpenedWithAStoneThatSucceeds()
        {
            var stone = _session.Character.Hold(new ItemInstance(new Item
            {
                VNum = Stone, Type = NoscorePocketType.Main, ItemType = ItemType.Special
            })
            {
                Amount = 1,
            }, NoscorePocketType.Main, 0);
            return ATimeSpaceAsync(true, stone: Stone);
        }

        private Task ATimeSpaceThatFails() => ATimeSpaceAsync(false);

        private Task ATimeSpaceThatSucceedsWhenItsRoomIsCleared() => ATimeSpaceAsync(false, succeedsOnClear: true);

        private Task ATimeSpaceWithA_SecondClockThatSucceeds(int seconds) =>
            ATimeSpaceAsync(true, clock: TimeSpan.FromSeconds(seconds));

        private void _SecondsPass(int seconds) => World.Clock.AdvanceSeconds(seconds);

        private async Task ATimeSpaceAsync(bool succeeds, bool hunts = false, short? stone = null, bool succeedsOnClear = false,
            TimeSpan? clock = null, Script? script = null)
        {
            _room = World.CreateTimeSpaceRoom();
            script ??= new Script(succeeds, hunts, succeedsOnClear) { Clock = clock };
            var timeSpace = World.CreateTimeSpaceRunHost(new GameObject.Services.ScriptedInstanceService.ScriptedInstance
                {
                    ScriptedInstanceId = 1, MapId = 1, LevelMinimum = LevelMinimum, Logic = script, StoneVNum = stone
                });
            _watcher = new EndingWatcher(timeSpace, _session);
            _run = World.CreateInstanceRun(
                succeedsOnClear ? _watcher : timeSpace,
                script,
                new Dictionary<int, MapInstance> { [1] = _room },
                new NpcMonsterCatalog(
                [
                    new NpcMonsterDto { NpcMonsterVNum = Grunt, MaxHp = 10, IsHostile = true, Level = LevelMinimum + 1 },
                    new NpcMonsterDto { NpcMonsterVNum = Villager, MaxHp = 10 }
                ]));
            _outside = _session.Character.MapInstance;
            GameObject.Services.MapChangeService.MapChangeService.MovePlayer(_session, _outside, _room, null, null);
            World.SessionRegistry.UpdateCharacter(_session.Channel?.Id ?? string.Empty, _session.Character.CharacterId, _room.MapInstanceId);
            await _run.EnteredAsync(_session, _room.MapInstanceId);
        }

        private async Task _MonstersAreKilled(int count)
        {
            for (var i = 0; i < count; i++)
            {
                var fallen = _room.EnumerateMonsters().First(m => m.IsAlive);
                fallen.IsAlive = false;
                await _run.MonsterKilledAsync(_room.MapInstanceId, Grunt, killerLevel: LevelMinimum,
                    scorer: _session.Character.CharacterId);
            }

            World.Clock.AdvanceSeconds(2);
            await _run.TickAsync();
        }

        private Task AnNpcFalls()
        {
            var scriptedInstances = World.Freeze<Mock<IScriptedInstanceService>>();
            scriptedInstances.Setup(s => s.GetRun(_room.MapInstanceId)).Returns(_run);
            return World.Create<TimeSpaceProgressHandler>().Handle(new EntityDiedEvent(_room.EnumerateNpcs().First(), null));
        }

        private void ThePlayerDropsAsTheClearIsRecorded() => _gameEvents
            .Setup(g => g.RaiseAsync(It.IsAny<ScriptedInstanceSucceededEvent>()))
            .Returns((ScriptedInstanceSucceededEvent evt) =>
            {
                _departure = _session.Departure.StartAsync(TimeSpan.FromSeconds(5));
                _leftBeforeTheRecord = _departure.IsCompleted;
                return World.Create<TimeSpaceSucceededHandler>().Handle(evt);
            });

        private async Task ThePlayerShouldHaveLeftOnlyAfterwards()
        {
            Assert.IsFalse(_leftBeforeTheRecord);
            Assert.IsTrue(await _departure);
        }

        private Task ThePlayerIsLeaving() => _session.Departure.StartAsync(TimeSpan.FromSeconds(5));

        private Task TheExitIsReached() => _run.ExitReachedAsync(_room.MapInstanceId);

        // The room's executor is held until the score has gone out, so the experience is still waiting on the
        // room when the player is moved out of it.
        private async Task TheExitIsReachedWhileThePlayerChangesMap()
        {
            var exit = Task.CompletedTask;
            await _room.Executor.RunAsync(async () =>
            {
                using (System.Threading.ExecutionContext.SuppressFlow())
                {
                    exit = Task.Run(TheExitIsReached);
                }

                for (var i = 0; i < 100 && !_session.LastPackets.OfType<ScorePacket>().Any(); i++)
                {
                    await Task.Delay(50);
                }

                await Task.Delay(300);
                GameObject.Services.MapChangeService.MapChangeService.MovePlayer(_session, _room, _outside, null, null);
                World.SessionRegistry.UpdateCharacter(_session.Channel?.Id ?? string.Empty, _session.Character.CharacterId,
                    _outside.MapInstanceId);
            });
            await exit.WaitAsync(TimeSpan.FromSeconds(5));
        }

        private void TheEndShouldGoWindowsClosedScoreActProgressClearedMap()
        {
            var packets = _session.LastPackets.ToList();
            var closed = packets.FindIndex(p => p is EventPacket { Type: EventPacketType.ClearTimeSpaceUI });
            var score = packets.FindIndex(p => p is ScorePacket);
            var progress = packets.FindIndex(p => p is RsfiPacket);
            var map = packets.FindIndex(p => p is RsfmPacket { Type: RsfmPacketType.Cleared });
            Assert.IsTrue(closed >= 0 && closed < score && score < progress && progress < map,
                $"closed {closed}, score {score}, progress {progress}, map {map}");
            PacketAssert.AreEqual(new RsfmPacket { TimeSpaceId = TimeSpaceId, Type = RsfmPacketType.Cleared, Width = 0, Height = 0 },
                (RsfmPacket?)packets[map]);
        }

        private void TheScoreShouldBe(ScorePacket expected) =>
            PacketAssert.AreEqual(expected, _session.LastPackets.OfType<ScorePacket>().Single());

        private void TheScorePointsShouldBe(int points) =>
            Assert.AreEqual(points, _session.LastPackets.OfType<ScorePacket>().Single().Points);

        private void TheRunningScoreShownWhenTheRunEndedShouldBe(int score) =>
            Assert.AreEqual(score, _watcher.ScoreShownAtTheEnd?.Score);

        private void TheScoreShouldShow_Experience_AndJobExperience(int experience, int jobExperience)
        {
            var score = _session.LastPackets.OfType<ScorePacket>().Single();
            Assert.AreEqual((experience, jobExperience), (score.Experience, score.JobExperience));
        }

        private void TheCharacterShouldGain_Experience_AndJobExperienceAfterTheScore(long experience, long jobExperience)
        {
            var packets = _session.LastPackets.ToList();
            var lev = packets.OfType<LevPacket>().Single();
            var character = _session.Character;
            PacketAssert.AreEqual(new LevPacket
            {
                Level = LevelMinimum,
                LevelXp = experience,
                JobLevel = JobLevel,
                JobLevelXp = jobExperience,
                XpLoad = World.Create<IExperienceService>().GetExperience(LevelMinimum),
                JobXpLoad = World.Create<IJobExperienceService>().GetJobExperience(character.Class, JobLevel),
                Reputation = character.Reputation,
                SkillCp = character.RemainingSkillPoints(World.Create<ISkillPointService>()),
                HeroXpLoad = 1
            }, lev);
            Assert.IsTrue(packets.IndexOf(packets.OfType<ScorePacket>().Single()) < packets.IndexOf(lev));
        }

        private void NoExperienceShouldBeGained()
        {
            Assert.IsFalse(_session.LastPackets.OfType<LevPacket>().Any());
            Assert.AreEqual((0L, 0L), (_session.Character.LevelXp, _session.Character.JobLevelXp));
        }

        private void TheFailedScoreShouldBe(EndStateType state) =>
            PacketAssert.AreEqual(new ScoreFailedPacket { EndState = state },
                _session.LastPackets.OfType<ScoreFailedPacket>().Single());

        private void NoClearedScoreShouldBeSent() =>
            Assert.IsFalse(_room.LastPackets.OfType<ScorePacket>().Any() || _session.LastPackets.OfType<ScorePacket>().Any());

        private void TheClearShouldBeRecorded() =>
            Assert.IsTrue(_session.Character.CompletedTimeSpaces?.Contains(TimeSpaceId));

        // The time-space host, noting the last running score its player had been sent when the run's ending reached it.
        private sealed class EndingWatcher(TimeSpaceRunHost host, ClientSession player) : IInstanceRunHost
        {
            public RnscPacket? ScoreShownAtTheEnd { get; private set; }

            public string Name => host.Name;

            public int? MissionLives => host.MissionLives;

            public bool DrawsRoomMap => host.DrawsRoomMap;

            public bool AsksToStart => host.AsksToStart;

            public bool ShowsScore => host.ShowsScore;

            public int KillPoints(byte monsterLevel, byte killerLevel, int chain) =>
                host.KillPoints(monsterLevel, killerLevel, chain);

            public int RoomClearedPoints => host.RoomClearedPoints;

            public Task EndedAsync(ScriptedInstanceRun run, EndStateType state)
            {
                ScoreShownAtTheEnd = player.LastPackets.OfType<RnscPacket>().LastOrDefault();
                return host.EndedAsync(run, state);
            }

            public Task ReturnAsync(ClientSession session) => host.ReturnAsync(session);

            public Task PlayerDownAsync(ScriptedInstanceRun run, PlayerComponentBundle player) => host.PlayerDownAsync(run, player);

            public Task RevivalAnsweredAsync(ScriptedInstanceRun run, PlayerComponentBundle player, RevivalType answer) =>
                host.RevivalAnsweredAsync(run, player, answer);
        }
    }
}
