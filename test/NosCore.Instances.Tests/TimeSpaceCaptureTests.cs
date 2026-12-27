//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.I18N;
using NosCore.Instances.Abstractions;
using NosCore.Instances.Scripting;
using NosCore.Tests.Shared;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Instances.Tests
{
    // Each test holds a shipped time-space to what its packet captures show.
    [TestClass]
    public class TimeSpaceCaptureTests
    {
        private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "instances");

        private IInstanceScript _script = null!;
        private readonly RecordingRun _run = new() { Players = 1 };

        private async Task LoadAsync(string name)
        {
            _script = await new CsxInstanceScriptLoader(Folder).LoadAsync(name)
                ?? throw new AssertFailedException($"{name}.csx did not load.");
            _script.OnFirstEnter(_run);
        }

        private int Room(short vNum, byte x, byte y) =>
            _script.Definition.Rooms.Single(r => r.VNum == vNum && r.IndexX == x && r.IndexY == y).Key;

        private void RunTimers()
        {
            while (_run.Scheduled.Count > 0)
            {
                var next = _run.Scheduled.OrderBy(s => s.At).First();
                _run.Scheduled.Remove(next);
                _run.Elapsed = next.At;
                next.Step(_run);
            }
        }

        private List<string> CallsSince(int count) => _run.Calls.Skip(count).ToList();

        private void Fall(short vNum, short x, short y)
        {
            _run.Fall(_script, _run.Summoned.FindIndex(m => m.VNum == vNum && m.At == new Spot(x, y)));
        }

        [TestMethod]
        public async Task TheMonsterHuntBringsAWaveEvery30SecondsForThreeMinutes()
        {
            await LoadAsync("timespace-27");
            var hunt = Room(2101, 2, 9);
            Assert.IsFalse(_run.Calls.Any(c => c.StartsWith($"summon({hunt},", StringComparison.Ordinal)));

            _script.OnRoomEntered(_run, hunt);
            RunTimers();

            CollectionAssert.Contains(_run.Calls, $"roomClock({hunt},180s)");
            Assert.AreEqual(6, _run.Calls.Count(c => c.StartsWith($"summon({hunt},", StringComparison.Ordinal)));
            Assert.AreEqual(46, _run.Calls.Where(c => c.StartsWith($"summon({hunt},", StringComparison.Ordinal))
                .Sum(c => c.Split(',').Length - 1));
            CollectionAssert.Contains(_run.Calls, $"message({hunt},QuickMissionComplete)");
            CollectionAssert.Contains(_run.Calls, "addClock(300s)");
        }

        [TestMethod]
        public async Task TheFourthMonsterHuntBringsFourMonstersEvery30SecondsThenOpensBothWays()
        {
            await LoadAsync("timespace-61");
            var path = Room(4800, 1, 6);
            var hunt = Room(2101, 2, 6);
            var next = Room(2101, 2, 7);

            _script.OnRoomEntered(_run, hunt);
            RunTimers();

            var waves = _run.Calls.Where(c => c.StartsWith($"summon({hunt},", StringComparison.Ordinal)).ToList();
            Assert.AreEqual(10, waves.Count);
            Assert.IsTrue(waves.All(w => w == $"summon({hunt},205,237,243,246)"));
            CollectionAssert.Contains(_run.Calls, $"roomClock({hunt},300s)");
            CollectionAssert.Contains(_run.Calls, $"unlock({hunt}->{path})");
            CollectionAssert.Contains(_run.Calls, $"unlock({hunt}->{next})");
            CollectionAssert.Contains(_run.Calls, "addClock(400s)");
        }

        [TestMethod]
        public async Task TheFourthMonsterHuntsLastRoomBringsNineWavesOfTenAndGivesNoTime()
        {
            await LoadAsync("timespace-61");
            var hunt = Room(2101, 2, 7);
            var way = Room(4800, 1, 7);

            _script.OnRoomEntered(_run, hunt);
            RunTimers();

            var waves = _run.Calls.Where(c => c.StartsWith($"summon({hunt},", StringComparison.Ordinal)).ToList();
            Assert.AreEqual(9, waves.Count);
            Assert.IsTrue(waves.All(w => w.Split(',').Length - 1 == 10));
            CollectionAssert.Contains(_run.Calls, $"unlock({hunt}->{way})");
            Assert.IsFalse(_run.Calls.Any(c => c.StartsWith("addClock(", StringComparison.Ordinal)));
        }

        [TestMethod]
        public async Task TheMonsterHuntGivesNoTimeWhenNobodyIsThereAsItEnds()
        {
            await LoadAsync("timespace-27");
            var hunt = Room(2101, 2, 9);
            _script.OnRoomEntered(_run, hunt);
            _run.Players = 0;

            RunTimers();

            CollectionAssert.DoesNotContain(_run.Calls, "addClock(300s)");
        }

        [TestMethod]
        [DataRow("timespace-32", 2100, 4, 9, 48)]
        [DataRow("timespace-32", 2101, 4, 8, 39)]
        [DataRow("timespace-32", 2101, 3, 8, 48)]
        [DataRow("timespace-56", 2100, 5, 4, 42)]
        [DataRow("timespace-630", 4406, 10, 6, 22)]
        [DataRow("timespace-631", 4408, 2, 5, 19)]
        public async Task TheMonstersOfAClockRoomStandOnRandomCells(string script, int map, int x, int y, int monsters)
        {
            await LoadAsync(script);
            var room = Room((short)map, (byte)x, (byte)y);

            _script.OnRoomEntered(_run, room);
            RunTimers();

            Assert.AreEqual(monsters, _run.RandomCellRooms.Count(r => r == room));
        }

        [TestMethod]
        [DataRow(477)]
        [DataRow(515)]
        public async Task TheFirstKillOfKupeisFightBringsAnotherGuardian(int fallen)
        {
            await LoadAsync("timespace-405");
            var fight = Room(4642, 5, 10);
            _script.OnRoomEntered(_run, fight);
            _script.OnDialogClosed(_run, fight, 7325);
            var before = _run.Calls.Count;

            KillInRoom(fight, (short)fallen);

            CollectionAssert.Contains(CallsSince(before), $"summon({fight},477)");
        }

        [TestMethod]
        public async Task TheKovoltHeroSculptureCallsMonstersAndTheDoorOpensOnceTheyFall()
        {
            await LoadAsync("timespace-23");
            var hall = Room(4003, 9, 3);
            var lastStand = Room(4003, 9, 4);
            var before = _run.Calls.Count;

            _script.OnButtonUsed(_run, hall, 1);

            CollectionAssert.AreEqual(new[]
            {
                "message(ObjectHasBeenMoved)",
                $"summon({hall},121,121,121,121,121,121,121,121,121)",
                $"objective({hall},TIMESPACE_GOAL_KILL_ALL_ENEMIES)"
            }, CallsSince(before));

            Fall(121, 8, 9);
            Fall(121, 7, 6);
            _script.OnRoomCleared(_run, hall);

            CollectionAssert.AreEqual(new[]
            {
                $"summon({hall},121,121)",
                $"summon({hall},121,121)",
                $"unlock({hall}->{lastStand})",
                "message(QuickMissionComplete)"
            }, CallsSince(before + 3));
        }

        [TestMethod]
        public async Task BecomingAWarriorYardEndsWithThreeThornwalkers()
        {
            await LoadAsync("timespace-17");
            var yard = Room(4211, 2, 9);
            var before = _run.Calls.Count;

            for (var kill = 0; kill < 5; kill++)
            {
                KillInRoom(yard, 58);
            }

            CollectionAssert.AreEqual(new[] { $"summon({yard},58)", $"summon({yard},58)", $"summon({yard},66)", $"summon({yard},66,66)" },
                CallsSince(before));
        }

        [TestMethod]
        public async Task BecomingAWarriorGivesTwoLives()
        {
            await LoadAsync("timespace-17");

            Assert.AreEqual(2, _script.Definition.Lives);
        }

        [TestMethod]
        public async Task TheDemonBattleCornerHoldsTwoSwordsmenThatEachCallASpearman()
        {
            await LoadAsync("timespace-26");
            var corner = Room(5207, 3, 9);
            CollectionAssert.Contains(_run.Calls, $"summon({corner},145,145)");
            var before = _run.Calls.Count;

            Fall(145, 8, 13);
            Fall(145, 10, 10);

            CollectionAssert.AreEqual(new[] { $"summon({corner},148)", $"summon({corner},148)" }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheStrangeButtonSummonsItsMonsters()
        {
            await LoadAsync("timespace-10");
            var buttonRoom = Room(4109, 4, 11);
            Assert.IsFalse(_run.Calls.Any(c => c.StartsWith($"summon({buttonRoom},", StringComparison.Ordinal)));
            var before = _run.Calls.Count;

            _script.OnButtonUsed(_run, buttonRoom, 1);

            CollectionAssert.AreEqual(new[]
            {
                $"summon({buttonRoom},136,136,19)",
                $"objective({buttonRoom},TIMESPACE_GOAL_BUTTON_SUMMONED_ENEMIES)",
                "message(NewGoal)"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheBlackKnightSecondStandStartsAsItIsEntered()
        {
            await LoadAsync("timespace-19");
            var secondStand = Room(4205, 2, 8);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, secondStand);

            CollectionAssert.AreEqual(new[]
            {
                $"objective({secondStand},TIMESPACE_GOAL_SURVIVE_ONE_MINUTE)",
                $"dialog({secondStand},6102)",
                $"summon({secondStand},140,13)",
                $"roomClock({secondStand},60s)",
                $"summon({secondStand},141,13,140,66,66)",
                "message(EnemiesReinforcements)"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task GuardsInDangerSecondPlaceKeepsItsDoorShutUntilTheFirstSealIsMoved()
        {
            await LoadAsync("timespace-20");
            var secondPlace = Room(4206, 2, 8);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, secondPlace);
            _script.OnRoomCleared(_run, secondPlace);

            CollectionAssert.AreEqual(new[] { "message(TIMESPACE_SECOND_PLACE_TO_VISIT)" }, CallsSince(before));
        }

        [TestMethod]
        public async Task GuardsInDangerLastRoomOpensOnlyOnceEverySealIsMoved()
        {
            await LoadAsync("timespace-20");
            var secondPlace = Room(4206, 2, 8);
            var thirdPlace = Room(4209, 5, 8);
            var fourthPlace = Room(4206, 3, 8);
            var hallway = Room(4212, 3, 10);
            var firstSeal = Room(4203, 4, 7);
            var secondSeal = Room(4203, 2, 7);
            var thirdSeal = Room(4201, 5, 9);
            var fourthSeal = Room(4203, 3, 7);
            var guards = Room(5100, 4, 10);

            foreach (var (seal, from, to) in new[]
                     {
                         (firstSeal, secondPlace, secondSeal),
                         (secondSeal, thirdPlace, thirdSeal),
                         (thirdSeal, fourthPlace, fourthSeal),
                         (fourthSeal, hallway, guards),
                     })
            {
                var way = $"unlock({from}->{to})";
                _script.OnRoomEntered(_run, seal);
                _script.OnRoomCleared(_run, seal);
                CollectionAssert.DoesNotContain(_run.Calls, way);

                _script.OnButtonUsed(_run, seal, 1);
                CollectionAssert.Contains(_run.Calls, way);
            }
        }

        [TestMethod]
        public async Task HiddenSchemesRoomsHoldTheirKnightsBeforeTheTalk()
        {
            await LoadAsync("timespace-18");

            CollectionAssert.Contains(_run.Calls, $"summon({Room(4102, 1, 10)},{string.Join(",", Enumerable.Repeat(338, 17))})");
            CollectionAssert.Contains(_run.Calls, $"summon({Room(4102, 1, 11)},{string.Join(",", Enumerable.Repeat(338, 15))})");
        }

        [TestMethod]
        public async Task TheKovoltRiotStaysShutUntilTheMazeIsCleared()
        {
            await LoadAsync("timespace-09");

            CollectionAssert.AreEqual(new short[] { 6 }, _script.Definition.RequiredTimeSpaces.ToArray());
        }

        [TestMethod]
        public async Task TheKovoltRiotGallerysFirstKillBringsAnotherMiner()
        {
            await LoadAsync("timespace-09");
            var gallery = Room(4005, 7, 5);
            var before = _run.Calls.Count;

            Fall(108, 1, 9);

            CollectionAssert.AreEqual(new[] { $"summon({gallery},108)" }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheTutorialSaysTheLobbyLineBeforeItsClockAndOnlyTalksOnEnteringTheLobby()
        {
            await LoadAsync("timespace-00");
            var lobby = Room(4100, 3, 11);

            CollectionAssert.AreEqual(new[] { "message(TIMESPACE_LOBBY)", "clock(5m)" }, _run.Calls.Take(2).ToList());
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, lobby);

            CollectionAssert.AreEqual(new[] { "message(MissionStartWhenEnterFirstRoom)", $"dialog({lobby},8004)" }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheTutorialTimedRoomClockStartsOnEntryAndStopsWhenCleared()
        {
            await LoadAsync("timespace-00");
            var timed = Room(4101, 3, 7);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, timed);
            _script.OnRoomCleared(_run, timed);

            var calls = CallsSince(before);
            CollectionAssert.AreEqual(new[] { $"dialog({timed},8010)", $"roomClock({timed},120s)" }, calls.Take(2).ToList());
            Assert.AreEqual($"stopRoomClock({timed})", calls[^1]);
        }

        [TestMethod]
        public async Task TheStrikeCentreFirstFloorHoldsItsMinersBeforeTheTalk()
        {
            await LoadAsync("timespace-15");
            var floor1 = Room(4012, 4, 11);
            CollectionAssert.Contains(_run.Calls, $"summon({floor1},109,111,109,108)");
            CollectionAssert.Contains(_run.Calls, $"summon({Room(4012, 4, 8)},108,105,111,105,111,111,108)");
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, floor1);
            _script.OnDialogClosed(_run, floor1, 6190);

            CollectionAssert.AreEqual(new[] { $"objective({floor1},TIMESPACE_GOAL_KILL_ALL_ENEMIES)", $"dialog({floor1},6190)", $"objective({floor1},TIMESPACE_GOAL_KILL_ALL_ENEMIES)" }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheStrikeCentreLeavesTheCalledMinersToTheChiefsThatCallThem()
        {
            await LoadAsync("timespace-15");
            var floor5 = Room(4012, 4, 7);
            var before = _run.Calls.Count;

            _script.OnDialogClosed(_run, floor5, 6190);

            CollectionAssert.AreEqual(new[] { $"summon({floor5},111,105,111,111,111,108)", $"objective({floor5},TIMESPACE_GOAL_KILL_ALL_ENEMIES)" }, CallsSince(before));
        }

        [TestMethod]
        [DataRow("timespace-15", (short)4012, (byte)4, (byte)11, (short)108, (short)8, (short)7, (short)6190)]
        [DataRow("timespace-15", (short)4012, (byte)4, (byte)8, (short)108, (short)2, (short)9, (short)6190)]
        [DataRow("timespace-16", (short)4212, (byte)3, (byte)10, (short)58, (short)9, (short)14, (short)6079)]
        [DataRow("timespace-18", (short)4102, (byte)1, (byte)10, (short)338, (short)14, (short)12, (short)6098)]
        [DataRow("timespace-18", (short)4102, (byte)1, (byte)11, (short)338, (short)17, (short)15, (short)6099)]
        public async Task ARoomThatTalksOnEntryHoldsAMonsterCarryingThatTalk(string name, short map, byte x, byte y,
            short vNum, short monsterX, short monsterY, short talk)
        {
            await LoadAsync(name);
            var room = Room(map, x, y);
            var before = _run.Summoned.Count;

            _script.OnRoomEntered(_run, room);

            CollectionAssert.Contains(_run.Calls, $"dialog({room},{talk})");
            Assert.AreEqual(talk, _run.Summoned.Take(before).Single(m => m.VNum == vNum && m.At == new Spot(monsterX, monsterY)).Dialog);
        }

        [TestMethod]
        public async Task TheBlackKnightSecondStandBringsInATalkingMonsterWithItsTalk()
        {
            await LoadAsync("timespace-19");
            var before = _run.Summoned.Count;

            _script.OnRoomEntered(_run, Room(4205, 2, 8));

            CollectionAssert.AreEqual(new short[] { 0, 6102 }, _run.Summoned.Skip(before).Take(2).Select(m => m.Dialog).ToArray());
        }

        [TestMethod]
        public async Task TheLabyrinthWayOpensItsTalkAsTheTeamWalksIn()
        {
            await LoadAsync("timespace-06");
            var way = Room(4105, 3, 10);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, way);

            CollectionAssert.AreEqual(new[] { $"dialog({way},6028)", "message(TIMESPACE_ROOM_WITH_A_WAY_OUT)" }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheLabyrinthWayLeverBringsInAMonsterCarryingItsTalk()
        {
            await LoadAsync("timespace-06");
            var before = _run.Summoned.Count;

            _script.OnButtonUsed(_run, Room(4105, 3, 10), 1);

            var monster = _run.Summoned.Skip(before).Single();
            Assert.AreEqual(((short)33, new Spot(16, 10), (short)6028), (monster.VNum, monster.At, monster.Dialog));
        }

        [TestMethod]
        public async Task TheMonsterArmyFifthLeverRoomHoldsItsMonstersBeforeTheTalk()
        {
            await LoadAsync("timespace-16");
            var fifthLever = Room(4212, 3, 10);
            CollectionAssert.Contains(_run.Calls, $"summon({fifthLever},58,58,271)");
            var before = _run.Calls.Count;

            _script.OnDialogClosed(_run, fifthLever, 6079);

            CollectionAssert.AreEqual(new[] { "message(TIMESPACE_USE_LEVER_TO_ESCAPE)", "message(NewGoal)" }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheMonsterArmyTalksBringTheirMonstersWithANewGoal()
        {
            await LoadAsync("timespace-16");
            var firstLever = Room(4205, 3, 8);
            var before = _run.Calls.Count;

            _script.OnDialogClosed(_run, firstLever, 6079);

            CollectionAssert.AreEqual(new[] { $"summon({firstLever},58,58,271)", "message(NewGoal)" }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheMonsterArmyButtonShutsItsDoorWhenSwitchedBack()
        {
            await LoadAsync("timespace-16");
            var firstLever = Room(4205, 3, 8);
            var secondLever = Room(4208, 2, 8);
            CollectionAssert.Contains(_run.Calls, $"button({firstLever},1,5,15,1051,1052,True)");
            var before = _run.Calls.Count;

            Switch(firstLever, 1);
            Switch(firstLever, 1);
            Switch(firstLever, 1);

            CollectionAssert.AreEqual(new[]
            {
                $"unlock({firstLever}->{secondLever})", "message(NewGoal)", "addClock(80s)",
                $"lock({firstLever}->{secondLever})", "message(DoorIsLocked)", "message(NewGoal)",
                $"unlock({firstLever}->{secondLever})", "message(NewGoal)"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheMonsterArmySideRoomHoldsTwoOldBoxes()
        {
            await LoadAsync("timespace-16");
            var sideRoom = Room(4202, 1, 9);

            CollectionAssert.IsSubsetOf(new[] { $"item({sideRoom},1001,4,14)", $"item({sideRoom},1001,4,12)" }, _run.Calls);
        }

        [TestMethod]
        [DataRow("timespace-14", (short)2103, (byte)2, (byte)7, LanguageKey.TIMESPACE_GOAL_FIND_LEVER_AND_FLEE)]
        [DataRow("timespace-20", (short)4203, (byte)2, (byte)7, null)]
        [DataRow("timespace-20", (short)4203, (byte)3, (byte)7, null)]
        [DataRow("timespace-20", (short)4201, (byte)5, (byte)9, null)]
        [DataRow("timespace-22", (short)5203, (byte)5, (byte)7, null)]
        [DataRow("timespace-23", (short)5207, (byte)2, (byte)0, null)]
        [DataRow("timespace-23", (short)5208, (byte)2, (byte)1, null)]
        [DataRow("timespace-23", (short)5207, (byte)3, (byte)1, null)]
        [DataRow("timespace-23", (short)5204, (byte)4, (byte)2, null)]
        [DataRow("timespace-36", (short)4207, (byte)4, (byte)6, null)]
        [DataRow("timespace-68", (short)4630, (byte)1, (byte)5, null)]
        [DataRow("timespace-68", (short)4630, (byte)5, (byte)2, null)]
        [DataRow("timespace-68", (short)4674, (byte)6, (byte)10, null)]
        [DataRow("timespace-69", (short)4642, (byte)5, (byte)2, null)]
        [DataRow("timespace-71", (short)2101, (byte)4, (byte)2, null)]
        [DataRow("timespace-71", (short)2101, (byte)6, (byte)4, null)]
        [DataRow("timespace-72", (short)4642, (byte)4, (byte)3, null)]
        [DataRow("timespace-74", (short)4663, (byte)3, (byte)1, null)]
        [DataRow("timespace-74", (short)4673, (byte)6, (byte)3, null)]
        [DataRow("timespace-405", (short)4647, (byte)4, (byte)7, null)]
        [DataRow("timespace-405", (short)4646, (byte)5, (byte)6, null)]
        [DataRow("timespace-405", (short)4642, (byte)5, (byte)7, null)]
        [DataRow("timespace-406", (short)4652, (byte)2, (byte)5, null)]
        [DataRow("timespace-406", (short)4657, (byte)4, (byte)4, null)]
        [DataRow("timespace-529", (short)4631, (byte)5, (byte)6, null)]
        [DataRow("timespace-529", (short)4630, (byte)7, (byte)9, null)]
        [DataRow("timespace-624", (short)4206, (byte)4, (byte)9, LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)]
        [DataRow("timespace-624", (short)4206, (byte)4, (byte)8, LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)]
        [DataRow("timespace-625", (short)4206, (byte)4, (byte)9, LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)]
        [DataRow("timespace-625", (short)4206, (byte)4, (byte)8, LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)]
        [DataRow("timespace-626", (short)4206, (byte)3, (byte)10, null)]
        [DataRow("timespace-626", (short)4203, (byte)3, (byte)9, LanguageKey.TIMESPACE_GOAL_FIGHT_JERICO)]
        [DataRow("timespace-628", (short)4414, (byte)1, (byte)10, null)]
        public async Task AFightStartsItsMissionAsTheTeamComesIn(string name, short vNum, byte x, byte y, LanguageKey? goal)
        {
            await LoadAsync(name);
            var room = Room(vNum, x, y);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, room);

            CollectionAssert.Contains(CallsSince(before), goal is null ? $"objective({room})" : $"objective({room},{goal})");
        }

        [TestMethod]
        [DataRow("timespace-15", (short)4012, (byte)4, (byte)8, 6190, LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)]
        [DataRow("timespace-15", (short)4012, (byte)4, (byte)11, 6190, LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)]
        [DataRow("timespace-18", (short)4100, (byte)2, (byte)7, 6090, null)]
        [DataRow("timespace-18", (short)4100, (byte)3, (byte)8, 6092, null)]
        [DataRow("timespace-18", (short)4100, (byte)1, (byte)8, 6094, null)]
        [DataRow("timespace-19", (short)4205, (byte)2, (byte)8, 6102, LanguageKey.TIMESPACE_GOAL_SURVIVE_ONE_MINUTE)]
        [DataRow("timespace-21", (short)5100, (byte)3, (byte)6, 6112, null)]
        [DataRow("timespace-22", (short)5203, (byte)5, (byte)9, 6114, null)]
        [DataRow("timespace-23", (short)4003, (byte)9, (byte)4, 6206, null)]
        [DataRow("timespace-31", (short)4205, (byte)5, (byte)9, 6143, LanguageKey.TIMESPACE_GOAL_SAVE_KORRKOAREN_AND_KENEL)]
        [DataRow("timespace-36", (short)4207, (byte)3, (byte)10, 6151, LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)]
        [DataRow("timespace-36", (short)4208, (byte)3, (byte)8, 6151, LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)]
        [DataRow("timespace-36", (short)4210, (byte)5, (byte)8, 6151, LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)]
        [DataRow("timespace-36", (short)4210, (byte)6, (byte)7, 6151, LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)]
        [DataRow("timespace-36", (short)4207, (byte)4, (byte)6, 6151, null)]
        [DataRow("timespace-36", (short)4206, (byte)4, (byte)4, 6154, null)]
        [DataRow("timespace-69", (short)4642, (byte)5, (byte)2, 7121, null)]
        public async Task AFightStartsItsMissionAsTheTalkCloses(string name, short vNum, byte x, byte y, int dialog, LanguageKey? goal)
        {
            await LoadAsync(name);
            var room = Room(vNum, x, y);
            var before = _run.Calls.Count;

            _script.OnDialogClosed(_run, room, dialog);

            CollectionAssert.Contains(CallsSince(before), goal is null ? $"objective({room})" : $"objective({room},{goal})");
        }

        [TestMethod]
        [DataRow("timespace-00", (short)4103, (byte)3, (byte)5, 8011)]
        [DataRow("timespace-08", (short)4113, (byte)3, (byte)11, 6048)]
        [DataRow("timespace-09", (short)4016, (byte)9, (byte)5, 6181)]
        [DataRow("timespace-10", (short)4110, (byte)1, (byte)11, 6060)]
        [DataRow("timespace-11", (short)5204, (byte)3, (byte)10, 6065)]
        [DataRow("timespace-26", (short)5201, (byte)1, (byte)8, 6125)]
        public async Task AFightWithNoLineStartsItsMissionAsTheTalkCloses(string name, short vNum, byte x, byte y, int dialog)
        {
            await LoadAsync(name);
            var room = Room(vNum, x, y);
            var before = _run.Calls.Count;

            _script.OnDialogClosed(_run, room, dialog);

            CollectionAssert.Contains(CallsSince(before), $"objective({room})");
        }

        [TestMethod]
        public async Task TheTrainingRoomLeverStartsItsMissionWithTheAmbush()
        {
            await LoadAsync("timespace-00");
            var leverRoom = Room(4100, 3, 8);
            var before = _run.Calls.Count;

            Switch(leverRoom, 1);

            CollectionAssert.AreEqual(new[] { $"summon({leverRoom},333,333)", $"objective({leverRoom})" }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheBoldWarriorHubStartsItsMissionOnEntry()
        {
            await LoadAsync("timespace-10");
            var hub = Room(4101, 3, 9);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, hub);

            CollectionAssert.Contains(CallsSince(before), $"objective({hub})");
        }

        private void Switch(int room, int button)
        {
            if (!_run.Used.Remove((room, button)))
            {
                _run.Used.Add((room, button));
                _run.SwitchedOn[(room, button)] = _run.SwitchedOn.GetValueOrDefault((room, button)) + 1;
            }

            _script.OnButtonUsed(_run, room, button);
        }

        [TestMethod]
        public async Task ANewCompanionNamesANewGoalAfterEachTalk()
        {
            await LoadAsync("timespace-22");
            var firstFight = Room(5203, 5, 9);
            var guardPost = Room(5203, 5, 7);
            var before = _run.Calls.Count;

            _script.OnDialogClosed(_run, firstFight, 6114);
            _script.OnRoomCleared(_run, guardPost);
            _script.OnDialogClosed(_run, guardPost, 6116);

            var calls = CallsSince(before);
            Assert.AreEqual("message(NewGoal)", calls[1]);
            Assert.AreEqual("message(NewGoal)", calls[^1]);
        }

        [TestMethod]
        public async Task ANewCompanionExitRoomOpensItsWayAndTalksOnEntry()
        {
            await LoadAsync("timespace-22");
            var way = Room(5203, 7, 9);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, way);

            CollectionAssert.AreEqual(new[]
            {
                $"unlockExit({way})", $"dialog({way},6118)", "message(NewGoal)"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task NastyImpsLeverRoomOpensItsWayBackOnEntry()
        {
            await LoadAsync("timespace-08");
            var leverRoom = Room(4106, 3, 10);
            var thirdNest = Room(4103, 2, 10);
            CollectionAssert.Contains(_run.Calls, $"portal({leverRoom}->{thirdNest},locked)");
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, leverRoom);

            CollectionAssert.AreEqual(new[]
            {
                $"unlock({leverRoom}->{thirdNest})", $"dialog({leverRoom},6044)"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheLabyrinthKeyLiesOnACellPickedForEachRun()
        {
            await LoadAsync("timespace-06");
            var keyRoom = Room(4100, 2, 9);

            CollectionAssert.AreEqual(new[] { keyRoom }, _run.RandomCellRooms);
            CollectionAssert.Contains(_run.Calls, $"button({keyRoom},1,10,5,1057,1057,False)");
        }

        [TestMethod]
        public async Task TheStruggleForFernonLeavesTheCalledMinersToTheChiefsThatCallThem()
        {
            await LoadAsync("timespace-24");
            var battlefield = Room(2100, 1, 8);
            _script.OnDialogClosed(_run, battlefield, 6119);
            var before = _run.Calls.Count;

            RunTimers();

            var waves = CallsSince(before).Where(c => c.StartsWith($"summon({battlefield},", StringComparison.Ordinal)).ToList();
            Assert.AreEqual(7, waves.Count);
            Assert.IsFalse(waves.Any(w => w.Contains(",106", StringComparison.Ordinal) || w.Contains(",107", StringComparison.Ordinal)
                || w.Contains(",109", StringComparison.Ordinal)));
            Assert.AreEqual(7, CallsSince(before).Count(c => c == $"message({battlefield},EnemiesReinforcements)"));
        }

        // The mission window's protect-an-NPC flag is set on these time-spaces and on no other.
        [TestMethod]
        [DataRow("timespace-00")]
        [DataRow("timespace-04")]
        [DataRow("timespace-08")]
        [DataRow("timespace-10")]
        [DataRow("timespace-12")]
        [DataRow("timespace-13")]
        [DataRow("timespace-14")]
        [DataRow("timespace-15")]
        [DataRow("timespace-22")]
        [DataRow("timespace-23")]
        [DataRow("timespace-30")]
        [DataRow("timespace-31")]
        [DataRow("timespace-33")]
        [DataRow("timespace-36")]
        [DataRow("timespace-46")]
        [DataRow("timespace-72")]
        [DataRow("timespace-73")]
        [DataRow("timespace-404")]
        [DataRow("timespace-75")]
        [DataRow("timespace-76")]
        [DataRow("timespace-77")]
        [DataRow("timespace-78")]
        [DataRow("timespace-628")]
        [DataRow("timespace-59")]
        [DataRow("timespace-57")]
        [DataRow("timespace-58")]
        [DataRow("timespace-60")]
        [DataRow("timespace-62")]
        [DataRow("timespace-39")]
        public async Task TheTracedTimeSpacesWithAnNpcToProtectSaySo(string name)
        {
            await LoadAsync(name);

            Assert.IsTrue(_script.Definition.ProtectsNpc);
        }

        [TestMethod]
        [DataRow("timespace-01")]
        [DataRow("timespace-09")]
        [DataRow("timespace-20")]
        [DataRow("timespace-29")]
        [DataRow("timespace-69")]
        [DataRow("timespace-70")]
        [DataRow("timespace-71")]
        [DataRow("timespace-74")]
        [DataRow("timespace-624")]
        [DataRow("timespace-48")]
        [DataRow("timespace-61")]
        [DataRow("timespace-50")]
        [DataRow("timespace-51")]
        [DataRow("timespace-52")]
        [DataRow("timespace-43")]
        [DataRow("timespace-54")]
        [DataRow("timespace-45")]
        [DataRow("timespace-53")]
        [DataRow("timespace-63")]
        [DataRow("timespace-47")]
        [DataRow("timespace-40")]
        [DataRow("timespace-41")]
        [DataRow("timespace-42")]
        public async Task TheTracedTimeSpacesWithoutAnNpcToProtectDoNotSaySo(string name)
        {
            await LoadAsync(name);

            Assert.IsFalse(_script.Definition.ProtectsNpc);
        }

        [TestMethod]
        [DataRow("timespace-13", (short)4110, (byte)2, (byte)6)]
        [DataRow("timespace-29", (short)2100, (byte)4, (byte)7)]
        [DataRow("timespace-624", (short)4206, (byte)4, (byte)8)]
        public async Task TheLastFightClearedMeetsTheKillOfEverythingBetweenTheTwoGoalLines(string name, short vNum, byte x, byte y)
        {
            await LoadAsync(name);
            var last = Room(vNum, x, y);
            Assert.IsTrue(_script.Definition.KillsAllMonsters);
            var before = _run.Calls.Count;

            _script.OnRoomCleared(_run, last);

            var goalLines = CallsSince(before).Select(Goal).Where(c => c != null).ToList();
            CollectionAssert.AreEqual(new[] { "QuickMissionComplete", "killedAll", "NewGoal" }, goalLines);

            static string? Goal(string call) => call == "killedAll" ? call
                : call.Contains("QuickMissionComplete", StringComparison.Ordinal) ? "QuickMissionComplete"
                : call.Contains("NewGoal", StringComparison.Ordinal) ? "NewGoal"
                : null;
        }

        [TestMethod]
        public async Task TheBoldWarriorsGuardBobIsTheNpcToProtect()
        {
            await LoadAsync("timespace-13");
            var hideout = Room(4110, 2, 6);

            var bob = _run.SummonedNpcs.Single(n => n.VNum == 317);
            Assert.IsTrue(bob.IsProtected);
            Assert.AreEqual(new Spot(14, 14), bob.At);
            Assert.IsTrue(_run.Calls.Contains($"npcs({hideout},317)"));
        }

        [TestMethod]
        public async Task TheDefenceOfNosVillesGuardFollowsThePlayer()
        {
            await LoadAsync("timespace-04");
            var meadow = Room(4101, 1, 11);

            var guard = _run.SummonedNpcs.Single(n => n.VNum == 320);
            Assert.IsTrue(guard.IsEscort);
            Assert.AreEqual(new Spot(22, 15), guard.At);
            Assert.IsTrue(_run.Calls.Contains($"npcs({meadow},320)"));
        }

        [TestMethod]
        public async Task GuardsInDangerCountsItsFourSeals()
        {
            await LoadAsync("timespace-20");

            CollectionAssert.Contains(_script.Definition.Objectives.ToList(), new InstanceObjective(ObjectiveKind.UseObject, 1048, 4));
            Assert.AreEqual(4, _run.Calls.Count(c => c.StartsWith("button(", StringComparison.Ordinal) && c.EndsWith(",1048,1049,False)", StringComparison.Ordinal)));
        }

        [TestMethod]
        [DataRow("timespace-10", (short)317, (short)14, (short)7)]
        [DataRow("timespace-12", (short)337, (short)10, (short)14)]
        [DataRow("timespace-14", (short)332, (short)15, (short)15)]
        [DataRow("timespace-15", (short)337, (short)3, (short)9)]
        [DataRow("timespace-36", (short)329, (short)14, (short)20)]
        [DataRow("timespace-46", (short)329, (short)12, (short)20)]
        [DataRow("timespace-76", (short)314, (short)26, (short)32)]
        public async Task TheNpcToKeepAliveFollowsThePlayer(string name, short vNum, short x, short y)
        {
            await LoadAsync(name);

            var npc = _run.SummonedNpcs.Single(n => n.VNum == vNum && n.At == new Spot(x, y));
            Assert.IsTrue(npc.IsEscort);
            Assert.IsTrue(npc.IsProtected);
        }

        [TestMethod]
        [DataRow((short)121, (byte)75)]
        [DataRow((short)314, (byte)78)]
        [DataRow((short)329, (byte)80)]
        [DataRow((short)445, (byte)82)]
        public async Task TheKoarensOfTheLastFightAreAboutAsStrongAsItsBoss(short vNum, byte level)
        {
            await LoadAsync("timespace-76");

            Assert.AreEqual(level, _script.Definition.MonsterLevels[vNum].Level);
        }

        [TestMethod]
        [DataRow("timespace-20", (short)320, 5)]
        [DataRow("timespace-26", (short)311, 3)]
        [DataRow("timespace-29", (short)310, 1)]
        [DataRow("timespace-29", (short)311, 2)]
        [DataRow("timespace-76", (short)329, 1)]
        public async Task HelpersFollowThePlayerButTheirFallLosesNothing(string name, short vNum, int followers)
        {
            await LoadAsync(name);

            var helpers = _run.SummonedNpcs.Where(n => n.VNum == vNum && n.IsEscort).ToList();
            Assert.AreEqual(followers, helpers.Count);
            Assert.IsFalse(helpers.Any(n => n.IsProtected));
        }

        [TestMethod]
        public async Task TheRescuersFollowThePlayerOutOfThePrisonOnceTheTalkIsClosed()
        {
            await LoadAsync("timespace-23");
            var guardRoom = Room(5204, 6, 3);
            var before = _run.Calls.Count;

            _script.OnDialogClosed(_run, guardRoom, 6204);

            CollectionAssert.IsSubsetOf(new[] { $"escort({guardRoom},310)", $"escort({guardRoom},312)", $"escort({guardRoom},337)" },
                CallsSince(before));
            Assert.AreEqual(337, _run.SummonedNpcs.Single(n => n.IsProtected).VNum);
        }

        [TestMethod]
        [DataRow("timespace-09", 6188)]
        [DataRow("timespace-13", 6074)]
        [DataRow("timespace-29", 6136)]
        public async Task TheLastTalkWinsTheTimeSpaceOnlyOnceItIsClosed(string name, int dialog)
        {
            await LoadAsync(name);
            var last = _script.Definition.Rooms.Select(r => r.Key).Single(room =>
            {
                var before = _run.Calls.Count;
                _script.OnRoomCleared(_run, room);
                return CallsSince(before).Any(c => c.Contains($"{dialog}", StringComparison.Ordinal));
            });
            var wonAtOnce = _run.Calls.Contains("succeed");

            _script.OnDialogClosed(_run, last, dialog);

            Assert.IsFalse(wonAtOnce);
            Assert.AreEqual("succeed", _run.Calls[^1]);
        }

        [TestMethod]
        public async Task TheBoldWarriorsLastEnemiesComeByTheNumberOfKills()
        {
            await LoadAsync("timespace-13");
            var hideout = Room(4110, 2, 6);
            _script.OnDialogClosed(_run, hideout, 6073);
            var before = _run.Summoned.Count;

            var arrivals = new List<Spot[]>();
            for (var kill = 0; kill < 5; kill++)
            {
                KillInRoom(hideout, 57);
                arrivals.Add(_run.Summoned.Skip(before).Select(m => m.At).ToArray());
                before = _run.Summoned.Count;
            }

            CollectionAssert.AreEqual(Array.Empty<Spot>(), arrivals[0]);
            CollectionAssert.AreEqual(new Spot[] { new(10, 19), new(14, 8) }, arrivals[1]);
            CollectionAssert.AreEqual(Array.Empty<Spot>(), arrivals[2]);
            CollectionAssert.AreEqual(new Spot[] { new(9, 16) }, arrivals[3]);
            CollectionAssert.AreEqual(new Spot[] { new(20, 15) }, arrivals[4]);
        }

        [TestMethod]
        public async Task TheStrikeCentresBossComesOnTheFourthKillAndItsFallEmptiesTheFloor()
        {
            await LoadAsync("timespace-15");
            var floor = Room(4012, 4, 3);
            CollectionAssert.Contains(_run.Calls, $"monsterLocker({floor},1,112)");
            var before = _run.Calls.Count;

            for (var kill = 0; kill < 3; kill++)
            {
                KillInRoom(floor, 105);
            }

            Assert.AreEqual(before, _run.Calls.Count);
            KillInRoom(floor, 108);
            CollectionAssert.AreEqual(new[] { $"summon({floor},112)" }, CallsSince(before));

            _script.OnRoomCleared(_run, floor);
            Assert.AreEqual($"dismiss({floor})", CallsSince(before)[1]);
        }

        [TestMethod]
        [DataRow("timespace-05", (short)4104, (byte)4, (byte)11, (short)270)]
        [DataRow("timespace-05", (short)4105, (byte)5, (byte)11, (short)270)]
        [DataRow("timespace-628", (short)4416, (byte)4, (byte)10, (short)153)]
        public async Task TheFallOfItsBossClearsTheRoomAndSendsTheOthersAway(string name, short map, byte x, byte y, short boss)
        {
            await LoadAsync(name);
            var room = Room(map, x, y);
            CollectionAssert.Contains(_run.Calls, $"monsterLocker({room},1,{boss})");
            var before = _run.Calls.Count;

            _script.OnRoomCleared(_run, room);

            Assert.AreEqual($"dismiss({room})", CallsSince(before)[0]);
        }

        [TestMethod]
        public async Task TheMonsterArmyCommandersFallSendsTheOthersAwayButOpensNoDoor()
        {
            await LoadAsync("timespace-16");
            var fifthLever = Room(4212, 3, 10);
            var before = _run.Calls.Count;

            Fall(271, 14, 22);
            Assert.AreEqual(before, _run.Calls.Count);
            RunTimers();

            CollectionAssert.AreEqual(new[] { $"dismiss({fifthLever})" }, CallsSince(before));
        }

        [TestMethod]
        [DataRow("timespace-14", (short)321)]
        [DataRow("timespace-26", (short)311)]
        [DataRow("timespace-29", (short)311)]
        [DataRow("timespace-33", (short)307)]
        [DataRow("timespace-33", (short)315)]
        public async Task ItsSoldiersAttackOnTheirOwn(string name, short soldier)
        {
            await LoadAsync(name);

            var soldiers = _run.SummonedNpcs.Where(n => n.VNum == soldier).ToList();
            Assert.AreNotEqual(0, soldiers.Count);
            Assert.IsTrue(soldiers.All(n => n.IsAlly));
        }

        [TestMethod]
        public async Task TheMineIsAttackedNineTimes()
        {
            await LoadAsync("timespace-14");
            var mine = Room(2103, 2, 7);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, mine);
            RunTimers();

            CollectionAssert.AreEqual(
                new[] { "105,105,108,108", "105,105,108,108", "105,105,105,108,108,109", "105,105,105,108,109",
                    "105,105,105,105,108,109,109", "105,105,108,109", "105,105,106,108,109", "106", "106" },
                CallsSince(before).Where(c => c.StartsWith($"summon({mine},", StringComparison.Ordinal))
                    .Select(c => c[$"summon({mine},".Length..^1]).ToList());
        }

        // The next kill of the room, whichever of its monsters falls.
        private void KillInRoom(int room, short vNum)
        {
            _run.Kills[room] = _run.Kills.GetValueOrDefault(room) + 1;
            _script.OnMonsterKilled(_run, room, vNum);
        }

        [TestMethod]
        public async Task TreekunsWavesComeOnTheRoomsKillCountAndItsFallEndsTheFight()
        {
            await LoadAsync("timespace-69");
            var treekun = Room(4642, 5, 2);
            CollectionAssert.Contains(_run.Calls, $"monsterLocker({treekun},1,466)");
            _script.OnRoomEntered(_run, treekun);
            _script.OnDialogClosed(_run, treekun, 7121);
            var before = _run.Calls.Count;

            KillInRoom(treekun, 179);
            KillInRoom(treekun, 446);
            KillInRoom(treekun, 447);
            _script.OnRoomCleared(_run, treekun);

            CollectionAssert.AreEqual(new[]
            {
                $"summon({treekun},446)",
                $"summon({treekun},447)",
                $"summon({treekun},466,447,446)",
                $"dismiss({treekun})",
                $"unlock({treekun}->{Room(4642, 5, 1)})",
                $"unlock({treekun}->{Room(4642, 5, 3)})",
                $"dialog({treekun},7122)",
                "message(NewGoal)"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheTreekunFightAsksForTreekunAndTheYaksTalk()
        {
            await LoadAsync("timespace-69");

            CollectionAssert.AreEquivalent(new[]
            {
                new InstanceObjective(ObjectiveKind.KillMonster, 466, 1),
                new InstanceObjective(ObjectiveKind.Conversation, 7120, 1)
            }, _script.Definition.Objectives.ToList());
            Assert.AreEqual(2, _script.Definition.Lives);
        }

        [TestMethod]
        [DataRow("timespace-69", 66, 15932, 710)]
        [DataRow("timespace-69", 69, 16656, 710)]
        [DataRow("timespace-70", 69, 16891, 1080)]
        [DataRow("timespace-72", 61, 15347, 740)]
        [DataRow("timespace-73", 34, 8670, 1125)]
        public async Task TheLevel71To75TimeSpacesPayTheGoldAndReputationOfTheirClears(string name, int kills, int gold, int reputation)
        {
            await LoadAsync(name);

            Assert.AreEqual(gold, _script.Definition.GoldFor(kills));
            Assert.AreEqual(reputation, _script.Definition.Reputation);
        }

        [TestMethod]
        public async Task TheStrangeWormDenFightsAfterItsTalkAndTalksAgainAsItIsCleared()
        {
            await LoadAsync("timespace-70");
            var den = Room(4674, 8, 7);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, den);
            _script.OnDialogClosed(_run, den, 7124);
            KillInRoom(den, 476);
            _script.OnRoomCleared(_run, den);

            CollectionAssert.AreEqual(new[]
            {
                $"dialog({den},7124)",
                $"summon({den},484,476)",
                $"objective({den},TIMESPACE_GOAL_KILL_ALL_OPPONENTS)",
                $"summon({den},484)",
                $"unlock({den}->{Room(4631, 8, 6)})",
                $"unlock({den}->{Room(4636, 8, 8)})",
                $"dialog({den},7125)"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheStrangeWormExitWinsOnlyOnceItsLastTalkIsClosed()
        {
            await LoadAsync("timespace-70");
            var lastBattle = Room(4631, 7, 2);
            CollectionAssert.Contains(_run.Calls, $"exit({lastBattle},locked)");
            _script.OnRoomCleared(_run, lastBattle);
            CollectionAssert.Contains(_run.Calls, $"unlockExit({lastBattle})");

            _script.OnExitReached(_run, lastBattle);
            var wonAtOnce = _run.Calls.Contains("succeed");
            _script.OnDialogClosed(_run, lastBattle, 7127);

            Assert.IsFalse(wonAtOnce);
            Assert.AreEqual("succeed", _run.Calls[^1]);
        }

        [TestMethod]
        public async Task TheBlackDogNorthHoldoutSendsFiveWavesThenOpensTheWayToTheSouthHoldout()
        {
            await LoadAsync("timespace-71");
            var holdout = Room(2101, 4, 2);
            var eastCrossing = Room(2101, 6, 3);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, holdout);
            RunTimers();

            var calls = CallsSince(before);
            CollectionAssert.AreEqual(new[] { $"objective({holdout})", $"roomClock({holdout},150s)" }, calls.Take(2).ToList());
            var waves = calls.Where(c => c.StartsWith($"summon({holdout},", StringComparison.Ordinal)).ToList();
            CollectionAssert.AreEqual(new[] { 8, 8, 16, 16, 16 }, waves.Select(w => w.Split(',').Length - 1).ToList());
            Assert.AreEqual(5, calls.Count(c => c == "message(EnemiesReinforcements)"));
            CollectionAssert.Contains(calls, $"dismiss({holdout})");
            CollectionAssert.Contains(calls, $"unlock({holdout}->{Room(2101, 4, 3)})");
            CollectionAssert.Contains(calls, $"unlock({eastCrossing}->{Room(2101, 6, 4)})");
        }

        [TestMethod]
        public async Task TheBlackDogSouthHoldoutFillsTheSouthDenWhoseClearOpensTheLair()
        {
            await LoadAsync("timespace-71");
            var holdout = Room(2101, 6, 4);
            var southDen = Room(2101, 4, 4);
            var eastCrossing = Room(2101, 6, 3);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, holdout);
            RunTimers();
            var waves = CallsSince(before).Where(c => c.StartsWith($"summon({holdout},", StringComparison.Ordinal)).ToList();
            _script.OnRoomCleared(_run, southDen);

            CollectionAssert.AreEqual(new[] { 8, 8, 8, 8, 16, 16, 16 }, waves.Select(w => w.Split(',').Length - 1).ToList());
            CollectionAssert.Contains(_run.Calls, $"objective({southDen},TIMESPACE_GOAL_KILL_ALL_ENEMIES)");
            Assert.AreEqual(13, _run.Calls.Single(c => c.StartsWith($"summon({southDen},", StringComparison.Ordinal)).Split(',').Length - 1);
            CollectionAssert.Contains(_run.Calls, $"unlock({eastCrossing}->{Room(2101, 7, 3)})");
            CollectionAssert.Contains(_run.Calls, $"unlock({eastCrossing}->{Room(2101, 6, 2)})");
        }

        [TestMethod]
        public async Task TheBlackDogRunIsWonAsTheGreatHellhoundFalls()
        {
            await LoadAsync("timespace-71");
            var lair = Room(2101, 7, 3);
            Assert.IsFalse(_run.Calls.Any(c => c.StartsWith("exit(", StringComparison.Ordinal)));
            CollectionAssert.Contains(_script.Definition.Objectives.ToList(), new InstanceObjective(ObjectiveKind.KillMonster, 482, 1));

            _script.OnRoomEntered(_run, lair);
            _run.Summoned.Single(m => m.VNum == 482).OnDeath.NotNull().Invoke(_run);

            Assert.AreEqual("succeed", _run.Calls[^1]);
        }

        [TestMethod]
        public async Task TheErikielTroupeFollowsThePartyAndItsLastStandOpensTheExitAfterFiveWaves()
        {
            await LoadAsync("timespace-72");
            var troupe = Room(4644, 3, 7);
            var lastStand = Room(4642, 4, 3);
            Assert.IsTrue(_run.SummonedNpcs.Single(n => n.VNum == 460).IsEscort);
            Assert.AreEqual(1, _script.Definition.Lives);
            CollectionAssert.Contains(_run.Calls, $"npcs({troupe},460)");
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, lastStand);
            RunTimers();

            var calls = CallsSince(before);
            CollectionAssert.AreEqual(new[]
            {
                $"summon({lastStand},188,188,447)",
                $"summon({lastStand},188,188,447)",
                $"summon({lastStand},188,188,446,447)",
                $"summon({lastStand},188,188)",
                $"summon({lastStand},188,188)"
            }, calls.Where(c => c.StartsWith($"summon({lastStand},", StringComparison.Ordinal)).ToList());
            CollectionAssert.IsSubsetOf(new[] { $"unlockExit({lastStand})", $"dialog({lastStand},7138)" }, calls);
        }

        [TestMethod]
        public async Task TheErikielSealedKeyOpensItsDoorAndTheWayToTheLastStand()
        {
            await LoadAsync("timespace-72");
            var keyRoom = Room(4647, 5, 5);
            var westHall = Room(4648, 4, 4);
            CollectionAssert.Contains(_run.RandomCellRooms, keyRoom);
            var before = _run.Calls.Count;

            _script.OnButtonUsed(_run, keyRoom, 1);

            CollectionAssert.AreEqual(new[]
            {
                $"unlock({keyRoom}->{Room(4643, 5, 4)})",
                "message(DoorOpenedSomewhere)",
                "message(FindKey)",
                $"unlock({westHall}->{Room(4642, 4, 3)})"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task RecturusFollowsThePartyThatMustKillTenEnkidus()
        {
            await LoadAsync("timespace-73");

            Assert.IsTrue(_run.SummonedNpcs.Single(n => n.VNum == 464).IsEscort);
            Assert.IsFalse(_run.SummonedNpcs.Single(n => n.VNum == 463).IsEscort);
            CollectionAssert.AreEqual(new[] { new InstanceObjective(ObjectiveKind.KillMonster, 483, 10) },
                _script.Definition.Objectives.ToList());
        }

        [TestMethod]
        public async Task RecturusLastBattleBringsItsWavesOnItsKillCountAndOpensBothWays()
        {
            await LoadAsync("timespace-73");
            var lastBattle = Room(4652, 4, 10);
            var before = _run.Calls.Count;

            for (var kill = 0; kill < 6; kill++)
            {
                KillInRoom(lastBattle, 192);
            }

            _script.OnRoomCleared(_run, lastBattle);

            CollectionAssert.AreEqual(new[]
            {
                $"summon({lastBattle},193,193)",
                $"summon({lastBattle},483,483,469)",
                $"summon({lastBattle},192)",
                $"unlockExit({lastBattle})",
                $"unlock({lastBattle}->{Room(4659, 3, 10)})",
                "message(QuickMissionComplete)"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheSuspiciousIncidentsFirstHoldoutSendsSevenWavesBeforeItsDoorOpens()
        {
            await LoadAsync("timespace-68");
            var holdout = Room(4630, 1, 5);
            var northHall = Room(4639, 2, 5);
            CollectionAssert.Contains(_run.Calls, $"portal({holdout}->{northHall},locked)");
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, holdout);
            RunTimers();

            var calls = CallsSince(before);
            CollectionAssert.AreEqual(new[] { $"objective({holdout})", $"roomClock({holdout},200s)" }, calls.Take(2).ToList());
            Assert.AreEqual(7, calls.Count(c => c == $"summon({holdout},175,175)"));
            Assert.AreEqual(3, calls.Count(c => c == $"summon({holdout},177,177)"));
            Assert.AreEqual(3, calls.Count(c => c == $"summon({holdout},476)"));
            Assert.AreEqual(7, calls.Count(c => c == "message(EnemiesReinforcements)"));
            CollectionAssert.AreEqual(new[]
            {
                $"unlock({holdout}->{northHall})",
                "message(QuickMissionComplete)",
                $"dismiss({holdout})",
                "message(NewGoal)"
            }, calls.Where(c => !c.StartsWith("stopRoomClock", StringComparison.Ordinal)).TakeLast(4).ToList());
        }

        [TestMethod]
        public async Task TheSuspiciousIncidentsThirdBattleEndsWithItsCaptain()
        {
            await LoadAsync("timespace-68");
            var battle = Room(4630, 6, 3);
            var west = Room(4630, 5, 3);
            var east = Room(4640, 7, 3);
            CollectionAssert.Contains(_run.Calls, $"monsterLocker({battle},1,467)");
            var before = _run.Calls.Count;

            _script.OnRoomCleared(_run, battle);

            CollectionAssert.AreEqual(new[]
            {
                $"unlock({battle}->{west})",
                $"unlock({battle}->{east})",
                "message(QuickMissionComplete)",
                $"dismiss({battle})"
            }, CallsSince(before));
        }

        [TestMethod]
        [DataRow("timespace-22", (short)6114)]
        [DataRow("timespace-28", (short)6130)]
        [DataRow("timespace-30", (short)6138)]
        [DataRow("timespace-78", (short)7166)]
        public async Task TheMissionWindowTalkGoalIsTheTalkThatFillsIt(string script, short dialog)
        {
            await LoadAsync(script);

            CollectionAssert.Contains(_script.Definition.Objectives.ToList(), new InstanceObjective(ObjectiveKind.Conversation, dialog, 1));
        }

        [TestMethod]
        public async Task TheKenkoSecretCountsTheHallTalksAndTheSanctumTalkTowardOneGoal()
        {
            await LoadAsync("timespace-38");

            var goal = _script.Definition.Objectives.Single(o => o.Kind == ObjectiveKind.Conversation);
            Assert.AreEqual(6, goal.Count);
            Assert.IsTrue(goal.Counts(ObjectiveKind.Conversation, 6163));
            Assert.IsTrue(goal.Counts(ObjectiveKind.Conversation, 6164));
            Assert.IsFalse(goal.Counts(ObjectiveKind.Conversation, 6161));
            Assert.IsFalse(goal.Counts(ObjectiveKind.Conversation, 6162));
        }

        [TestMethod]
        public async Task TheKenkoMysterysCellOpensOnlyWhenItsLeverIsPulled()
        {
            await LoadAsync("timespace-37");
            var crossroads = Room(4200, 2, 9);
            var westCell = Room(4201, 2, 10);
            _script.OnRoomEntered(_run, westCell);
            _script.OnRoomCleared(_run, westCell);
            Assert.IsFalse(_run.Calls.Contains($"unlock({westCell}->{crossroads})"));

            _script.OnButtonUsed(_run, westCell, 1);

            CollectionAssert.Contains(_run.Calls, $"unlock({westCell}->{crossroads})");
        }

        [TestMethod]
        public async Task TheKenkoMysterysTrapRoomLetsThePlayerOutAfterFortySeconds()
        {
            await LoadAsync("timespace-37");
            var hall = Room(4213, 5, 9);
            var trap = Room(4201, 5, 10);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, trap);
            RunTimers();

            var calls = CallsSince(before);
            CollectionAssert.Contains(calls, $"roomClock({trap},40s)");
            CollectionAssert.Contains(calls, $"unlock({trap}->{hall})");
            Assert.AreEqual(TimeSpan.FromSeconds(40), _run.Elapsed);
        }

        [TestMethod]
        public async Task TheFirstPathsGoalIsMovingItsTwoSculptures()
        {
            await LoadAsync("timespace-629");

            CollectionAssert.Contains(_script.Definition.Objectives.ToList(), new InstanceObjective(ObjectiveKind.UseObject, 1182, 2));
        }

        [TestMethod]
        public async Task TheFirstPathsLeverRoomIsEmptyUntilItsLeverBringsTheMonsters()
        {
            await LoadAsync("timespace-629");
            var leverRoom = Room(4415, 5, 3);
            Assert.IsFalse(_run.Calls.Any(c => c.StartsWith($"summon({leverRoom},", StringComparison.Ordinal)));

            _script.OnButtonUsed(_run, leverRoom, 1);

            CollectionAssert.Contains(_run.Calls, $"summon({leverRoom},61,61,61,61,61,61,61)");
        }

        [TestMethod]
        public async Task TheSecondPathsHoldoutSendsFiveWavesAndOpensAfterTwoAndAHalfMinutes()
        {
            await LoadAsync("timespace-630");
            var crossing = Room(4401, 9, 6);
            var holdout = Room(4406, 10, 6);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, holdout);
            RunTimers();

            var calls = CallsSince(before);
            Assert.AreEqual(5, calls.Count(c => c == "message(EnemiesReinforcements)"));
            CollectionAssert.Contains(calls, $"unlock({holdout}->{crossing})");
            Assert.AreEqual(TimeSpan.FromSeconds(150), _run.Elapsed);
        }

        [TestMethod]
        public async Task TheSecondPathsWestRoomOpensWhenItsSculptureIsMoved()
        {
            await LoadAsync("timespace-630");
            var crossing = Room(4403, 9, 8);
            var west = Room(4409, 8, 8);
            _script.OnRoomCleared(_run, west);
            Assert.IsFalse(_run.Calls.Contains($"unlock({west}->{crossing})"));

            _script.OnButtonUsed(_run, west, 1);

            CollectionAssert.Contains(_run.Calls, $"unlock({west}->{crossing})");
            CollectionAssert.Contains(_script.Definition.Objectives.ToList(), new InstanceObjective(ObjectiveKind.UseObject, 1182, 3));
        }

        [TestMethod]
        public async Task TheThirdPathsLeverRoomHasALeverForEachDoor()
        {
            await LoadAsync("timespace-631");
            var southCrossing = Room(4401, 3, 7);
            var leverRoom = Room(4407, 2, 7);
            var westCrossing = Room(4404, 2, 6);
            _script.OnRoomCleared(_run, leverRoom);

            _script.OnButtonUsed(_run, leverRoom, 2);
            var afterOne = _run.Calls.ToList();
            _script.OnButtonUsed(_run, leverRoom, 1);

            CollectionAssert.Contains(afterOne, $"unlock({leverRoom}->{westCrossing})");
            CollectionAssert.DoesNotContain(afterOne, $"unlock({leverRoom}->{southCrossing})");
            CollectionAssert.Contains(_run.Calls, $"unlock({leverRoom}->{southCrossing})");
        }

        [TestMethod]
        public async Task TheThirdPathsHoldoutOpensBothDoorsAfterOneHundredAndFortySeconds()
        {
            await LoadAsync("timespace-631");
            var westCrossing = Room(4404, 2, 6);
            var holdout = Room(4408, 2, 5);
            var northCrossing = Room(4403, 3, 5);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, holdout);
            RunTimers();

            var calls = CallsSince(before);
            Assert.AreEqual(5, calls.Count(c => c == "message(EnemiesReinforcements)"));
            CollectionAssert.Contains(calls, $"unlock({holdout}->{westCrossing})");
            CollectionAssert.Contains(calls, $"unlock({holdout}->{northCrossing})");
            Assert.AreEqual(TimeSpan.FromSeconds(140), _run.Elapsed);
        }

        [TestMethod]
        public async Task TheSuspiciousIncidentsLastRoomTalksThreeSecondsInAndTheTalkIsTheGoal()
        {
            await LoadAsync("timespace-68");
            var office = Room(4674, 6, 10);
            CollectionAssert.Contains(_script.Definition.Objectives.ToList(), new InstanceObjective(ObjectiveKind.Conversation, 7119, 1));
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, office);
            RunTimers();
            _script.OnDialogClosed(_run, office, 7119);

            CollectionAssert.AreEqual(new[]
            {
                $"objective({office})", $"roomClock({office},3s)", $"dialog({office},7119)", "message(NewGoal)", "message(NewGoal)"
            }, CallsSince(before).Where(c => !c.StartsWith("stopRoomClock", StringComparison.Ordinal)).ToList());
        }

        [TestMethod]
        public async Task WhoIsTheEnemyHoldoutSendsSevenPairsBeforeItsDoorOpens()
        {
            await LoadAsync("timespace-74");
            var holdout = Room(4673, 6, 3);
            var bend = Room(4670, 6, 4);
            CollectionAssert.Contains(_run.Calls, $"portal({holdout}->{bend},locked)");
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, holdout);
            RunTimers();

            var calls = CallsSince(before);
            CollectionAssert.AreEqual(new[] { $"objective({holdout})", $"roomClock({holdout},200s)" }, calls.Take(2).ToList());
            Assert.AreEqual(7, calls.Count(c => c == $"summon({holdout},473,473)"));
            Assert.AreEqual(3, calls.Count(c => c == $"summon({holdout},473)"));
            Assert.AreEqual(1, calls.Count(c => c == $"summon({holdout},472)"));
            Assert.AreEqual(7, calls.Count(c => c == "message(EnemiesReinforcements)"));
            CollectionAssert.AreEqual(new[]
            {
                $"unlock({holdout}->{bend})",
                "message(QuickMissionComplete)",
                $"dismiss({holdout})"
            }, calls.Where(c => !c.StartsWith("stopRoomClock", StringComparison.Ordinal)).TakeLast(3).ToList());
        }

        [TestMethod]
        public async Task WhoIsTheEnemyLeverRoomFightOpensTheWayToTheLastRoom()
        {
            await LoadAsync("timespace-74");
            var leverRoom = Room(4663, 7, 1);
            var leverHall = Room(4663, 6, 1);
            var lastHall = Room(4663, 4, 1);
            var lastRoom = Room(4663, 3, 1);
            CollectionAssert.Contains(_run.Calls, $"portal({lastHall}->{lastRoom},locked)");
            CollectionAssert.Contains(_run.Calls, $"button({leverRoom},1,20,15,1000,1045,False)");
            var before = _run.Calls.Count;

            _script.OnButtonUsed(_run, leverRoom, 1);
            _script.OnRoomCleared(_run, leverRoom);

            CollectionAssert.AreEqual(new[]
            {
                $"summon({leverRoom},480,480,480)",
                $"objective({leverRoom},TIMESPACE_GOAL_KILL_ALL_ENEMIES)",
                $"unlock({leverRoom}->{leverHall})",
                $"unlock({lastHall}->{lastRoom})",
                "message(QuickMissionComplete)"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheExplosionLastRoomOpensTheExitAndTalksAsItIsReached()
        {
            await LoadAsync("timespace-75");
            var lastRoom = Room(4676, 5, 2);
            var crossing = Room(4675, 5, 3);
            CollectionAssert.Contains(_run.Calls, $"exit({lastRoom},locked)");
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, lastRoom);
            _script.OnDialogClosed(_run, lastRoom, 7156);
            _script.OnRoomCleared(_run, lastRoom);
            _script.OnExitReached(_run, lastRoom);

            CollectionAssert.AreEqual(new[]
            {
                $"dialog({lastRoom},7156)",
                $"summon({lastRoom},477,477,477)",
                $"objective({lastRoom},TIMESPACE_GOAL_KILL_ALL_OPPONENTS)",
                $"unlock({lastRoom}->{crossing})",
                $"unlockExit({lastRoom})",
                $"dialog({lastRoom},7157)",
                "message(PleaseWait)",
                $"dialog({lastRoom},7158)",
                "succeed"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheDestructionOfChrysosEndsAsItsBossFalls()
        {
            await LoadAsync("timespace-76");
            var lastRoom = Room(2105, 4, 1);
            CollectionAssert.Contains(_script.Definition.Objectives.ToList(), new InstanceObjective(ObjectiveKind.KillMonster, 445, 1));
            Assert.IsFalse(_run.Exits.Any());
            _script.OnRoomEntered(_run, lastRoom);
            _script.OnDialogClosed(_run, lastRoom, 7159);
            CollectionAssert.Contains(_run.Calls, $"countNpcFalls({lastRoom})");
            var before = _run.Calls.Count;

            for (var fall = 0; fall < 7; fall++)
            {
                KillInRoom(lastRoom, 484);
            }

            CollectionAssert.AreEqual(new[]
            {
                $"summon({lastRoom},480,481,480)",
                $"summon({lastRoom},445)",
                $"summon({lastRoom},472)",
                $"summon({lastRoom},472)"
            }, CallsSince(before));
            before = _run.Calls.Count;

            Fall(445, 23, 17);

            CollectionAssert.AreEqual(new[] { "message(QuickMissionComplete)", "message(NewGoal)", "succeed" }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheDestructionOfChrysosHallsCallTheirFollowersAsTheirMonstersFall()
        {
            await LoadAsync("timespace-76");
            var farHall = Room(4606, 7, 6);
            var northHall = Room(4609, 6, 3);
            var before = _run.Calls.Count;

            Fall(480, 2, 7);
            Fall(479, 10, 8);
            Fall(470, 10, 15);
            Fall(484, 8, 11);

            CollectionAssert.AreEqual(new[]
            {
                $"summon({farHall},480)",
                $"summon({farHall},479,480)",
                $"summon({northHall},484)",
                $"summon({northHall},470)"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheDestructionOfChrysosProtectsOnlyItsKoaren314()
        {
            await LoadAsync("timespace-76");

            var npcs = _run.SummonedNpcs.Where(n => n.At.Y > 30).ToList();
            CollectionAssert.AreEqual(new short[] { 121, 314, 329, 121 }, npcs.Select(n => n.VNum).ToArray());
            Assert.IsTrue(npcs.All(n => n.IsAlly));
            CollectionAssert.AreEqual(new short[] { 314 }, npcs.Where(n => n.IsProtected).Select(n => n.VNum).ToArray());
        }

        [TestMethod]
        public async Task SeliLushaLastFightOpensTheExitAndTalks()
        {
            await LoadAsync("timespace-77");
            var lastRoom = Room(4675, 5, 5);
            var thirdFight = Room(4653, 5, 6);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, lastRoom);
            _script.OnDialogClosed(_run, lastRoom, 7163);
            _script.OnRoomCleared(_run, lastRoom);

            CollectionAssert.AreEqual(new[]
            {
                $"dialog({lastRoom},7163)",
                $"summon({lastRoom},477,485,485)",
                $"objective({lastRoom},TIMESPACE_GOAL_KILL_ALL_OPPONENTS)",
                $"unlock({lastRoom}->{thirdFight})",
                $"unlockExit({lastRoom})",
                $"dialog({lastRoom},7164)"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheResurrectionOfTheKingBattlesTalkOnceCleared()
        {
            await LoadAsync("timespace-78");
            var camp = Room(4676, 5, 10);
            var battle = Room(4676, 6, 8);
            var secondFight = Room(4676, 5, 8);
            var crossing = Room(4676, 7, 8);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, camp);
            _script.OnRoomEntered(_run, battle);
            _script.OnRoomCleared(_run, battle);

            CollectionAssert.AreEqual(new[]
            {
                $"dialog({camp},7165)",
                "message(NewGoal)",
                $"objective({battle},TIMESPACE_GOAL_KILL_ALL_OPPONENTS)",
                $"unlock({battle}->{crossing})",
                $"unlock({battle}->{secondFight})",
                $"dialog({battle},7168)"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheThirdMonsterHuntBringsNewKindsOfMonstersEveryMinuteThenOpensBothWays()
        {
            await LoadAsync("timespace-50");
            var path = Room(4805, 1, 8);
            var hunt = Room(2101, 2, 8);
            var way = Room(4805, 3, 8);

            _script.OnRoomEntered(_run, hunt);
            RunTimers();

            var summoned = _run.Calls.Where(c => c.StartsWith($"summon({hunt},", StringComparison.Ordinal))
                .SelectMany(c => c[(c.IndexOf(',', StringComparison.Ordinal) + 1)..^1].Split(','))
                .GroupBy(v => v).ToDictionary(g => g.Key, g => g.Count());
            CollectionAssert.AreEquivalent(new Dictionary<string, int>
            {
                ["134"] = 10, ["88"] = 10, ["154"] = 10, ["232"] = 10, ["200"] = 5,
                ["235"] = 5, ["204"] = 6, ["206"] = 9, ["218"] = 3, ["202"] = 9,
            }, summoned);
            CollectionAssert.Contains(_run.Calls, $"roomClock({hunt},720s)");
            CollectionAssert.Contains(_run.Calls, $"unlock({hunt}->{path})");
            CollectionAssert.Contains(_run.Calls, $"unlock({hunt}->{way})");
            CollectionAssert.Contains(_run.Calls, $"dismiss({hunt})");
            CollectionAssert.Contains(_run.Calls, "addClock(700s)");
        }

        [TestMethod]
        public async Task TheThirdMonsterHuntsSpiderRoomOpensTheExitWithoutAddingTime()
        {
            await LoadAsync("timespace-50");
            var spiders = Room(2101, 4, 8);

            _script.OnRoomEntered(_run, spiders);
            RunTimers();

            var waves = _run.Calls.Where(c => c.StartsWith($"summon({spiders},", StringComparison.Ordinal)).ToList();
            Assert.AreEqual(15, waves.Count(w => w == $"summon({spiders},217,217,217,217)"));
            Assert.AreEqual(7, waves.Count(w => w == $"summon({spiders},214,214)"));
            CollectionAssert.Contains(_run.Calls, $"roomClock({spiders},600s)");
            CollectionAssert.Contains(_run.Calls, $"unlockExit({spiders})");
            CollectionAssert.Contains(_run.Calls, $"dismiss({spiders})");
            Assert.IsFalse(_run.Calls.Any(c => c.StartsWith("addClock(", StringComparison.Ordinal)));
        }

        [TestMethod]
        public async Task TheThirdShaneraDungeonsCellBlockOpensBothWaysAndAddsTwoMinutes()
        {
            await LoadAsync("timespace-59");
            var entrance = Room(4800, 0, 4);
            var cells = Room(2100, 0, 5);
            var corridor = Room(4807, 0, 6);
            var before = _run.Calls.Count;

            _script.OnRoomCleared(_run, cells);

            CollectionAssert.AreEqual(new[]
            {
                $"unlock({cells}->{entrance})",
                $"unlock({cells}->{corridor})",
                "addClock(120s)",
                $"dialog({cells},6297)"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheThirdShaneraDungeonsFightsEachAddLessTime()
        {
            await LoadAsync("timespace-59");
            var fights = new[] { Room(4807, 0, 7), Room(4811, 0, 9), Room(4805, 3, 9), Room(4805, 5, 9),
                Room(4805, 6, 9), Room(4810, 9, 9), Room(4807, 9, 7) };

            foreach (var fight in fights)
            {
                _script.OnRoomCleared(_run, fight);
            }

            CollectionAssert.AreEqual(new[] { "addClock(100s)", "addClock(100s)", "addClock(90s)", "addClock(90s)",
                "addClock(80s)", "addClock(80s)", "addClock(70s)" },
                _run.Calls.Where(c => c.StartsWith("addClock(", StringComparison.Ordinal)).ToList());
            CollectionAssert.Contains(_run.Calls, $"exit({Room(4807, 9, 6)},open)");
        }

        [TestMethod]
        public async Task TheCatsyPrincessFirstGuardRoomOpensBothWaysThenTalks()
        {
            await LoadAsync("timespace-48");
            var behind = Room(4310, 1, 10);
            var guards = Room(4306, 1, 9);
            var ahead = Room(4308, 1, 8);
            var before = _run.Calls.Count;

            _script.OnRoomCleared(_run, guards);

            CollectionAssert.AreEqual(new[]
            {
                $"unlock({guards}->{ahead})",
                $"unlock({guards}->{behind})",
                "addClock(180s)",
                $"dialog({guards},6239)"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheCatsyPrincessLeverRoomCallsItsMonstersAndGivesNoTime()
        {
            await LoadAsync("timespace-48");
            var leverRoom = Room(4306, 5, 9);
            var before = _run.Calls.Count;

            _script.OnButtonUsed(_run, leverRoom, 1);
            _script.OnRoomCleared(_run, leverRoom);

            var calls = CallsSince(before);
            Assert.AreEqual($"summon({leverRoom},76,76,76,76,76,76,76,76)", calls.First(c => c.StartsWith("summon(", StringComparison.Ordinal)));
            CollectionAssert.Contains(calls, $"dialog({leverRoom},6245)");
            Assert.IsFalse(calls.Any(c => c.StartsWith("addClock(", StringComparison.Ordinal)));
            CollectionAssert.Contains(_run.Calls, $"exit({Room(4306, 6, 9)},open)");
        }

        [TestMethod]
        public async Task KenelAgainstCatlotteRescueRoomOpensBothWaysAddsFiveMinutesThenTalks()
        {
            await LoadAsync("timespace-51");
            var behind = Room(4802, 1, 7);
            var rescue = Room(4807, 1, 8);
            var ahead = Room(4811, 1, 9);
            var before = _run.Calls.Count;

            _script.OnRoomCleared(_run, rescue);

            CollectionAssert.AreEqual(new[]
            {
                $"unlock({rescue}->{behind})",
                $"unlock({rescue}->{ahead})",
                "addClock(300s)",
                $"dialog({rescue},6255)"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task KenelAgainstCatlotteDuelStartsOnceItsTalkIsClosedAndOpensTheExit()
        {
            await LoadAsync("timespace-51");
            var duel = Room(4811, 2, 6);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, duel);
            Assert.IsFalse(CallsSince(before).Any(c => c.StartsWith($"summon({duel},", StringComparison.Ordinal)));

            _script.OnDialogClosed(_run, duel, 6259);
            CollectionAssert.Contains(CallsSince(before), $"summon({duel},329)");

            _script.OnRoomCleared(_run, duel);
            var calls = CallsSince(before);
            CollectionAssert.Contains(calls, $"unlockExit({duel})");
            CollectionAssert.Contains(calls, $"dialog({duel},6260)");
            Assert.IsFalse(calls.Any(c => c.StartsWith("addClock(", StringComparison.Ordinal)));
        }

        [TestMethod]
        public async Task KenelAgainstCatlotteBattlesCallTheirReinforcementsOnTheRoomsKillCount()
        {
            await LoadAsync("timespace-51");
            var battle = Room(4816, 3, 7);
            var before = _run.Calls.Count;

            for (var kill = 0; kill < 5; kill++)
            {
                KillInRoom(battle, 241);
            }

            CollectionAssert.AreEqual(new[]
            {
                $"summon({battle},244)",
                $"summon({battle},241)",
                $"summon({battle},218,218)",
                $"summon({battle},218)"
            }, CallsSince(before).Where(c => c.StartsWith("summon(", StringComparison.Ordinal)).ToList());
        }

        [TestMethod]
        public async Task ThePrincessRescueFirstHoldoutSendsSixWavesThenOpensItsDoor()
        {
            await LoadAsync("timespace-52");
            var way = Room(4611, 1, 9);
            var holdout = Room(4616, 2, 9);

            _script.OnRoomEntered(_run, holdout);
            RunTimers();

            var waves = _run.Calls.Where(c => c.StartsWith($"summon({holdout},", StringComparison.Ordinal)).ToList();
            Assert.AreEqual(6, waves.Count);
            Assert.IsTrue(waves.All(w => w == $"summon({holdout},122,122,122,122)"));
            CollectionAssert.Contains(_run.Calls, $"roomClock({holdout},180s)");
            CollectionAssert.Contains(_run.Calls, $"unlock({holdout}->{way})");
            CollectionAssert.Contains(_run.Calls, "message(QuickMissionComplete)");
            Assert.IsFalse(_run.Calls.Any(c => c.StartsWith("addClock(", StringComparison.Ordinal)));
        }

        [TestMethod]
        public async Task ThePrincessRescueAmbushesCallTheirReinforcementsOnTheRoomsKillCount()
        {
            await LoadAsync("timespace-52");
            var ambush = Room(4605, 7, 9);
            var before = _run.Calls.Count;

            for (var kill = 0; kill < 9; kill++)
            {
                KillInRoom(ambush, 116);
            }

            _script.OnRoomCleared(_run, ambush);

            var calls = CallsSince(before);
            CollectionAssert.AreEqual(new[]
            {
                $"summon({ambush},116,119)",
                $"summon({ambush},119)",
                $"summon({ambush},122)",
                $"summon({ambush},122)"
            }, calls.Where(c => c.StartsWith("summon(", StringComparison.Ordinal)).ToList());
            CollectionAssert.Contains(calls, "addClock(200s)");
            CollectionAssert.Contains(calls, "message(QuickMissionComplete)");
        }

        [TestMethod]
        public async Task ThePrincessRescueLeverResetsTheClockToFiveMinutesAndOpensTwoDoors()
        {
            await LoadAsync("timespace-52");
            var crossing = Room(4603, 8, 9);
            var leverRoom = Room(4616, 9, 9);
            var north = Room(4608, 8, 8);
            var before = _run.Calls.Count;

            _script.OnButtonUsed(_run, leverRoom, 1);

            var calls = CallsSince(before);
            CollectionAssert.Contains(calls, "clock(8.333333333333334m)");
            CollectionAssert.Contains(calls, $"unlock({leverRoom}->{crossing})");
            CollectionAssert.Contains(calls, $"unlock({crossing}->{north})");
        }

        [TestMethod]
        public async Task ThePrincessRescueLastHoldoutOpensTheExitAfterSixWaves()
        {
            await LoadAsync("timespace-52");
            var last = Room(4622, 10, 8);

            _script.OnRoomEntered(_run, last);
            RunTimers();

            var waves = _run.Calls.Where(c => c.StartsWith($"summon({last},", StringComparison.Ordinal)).ToList();
            Assert.AreEqual(6, waves.Count);
            Assert.IsTrue(waves.All(w => w == $"summon({last},116,116,119,119,122)"));
            CollectionAssert.Contains(_run.Calls, $"unlockExit({last})");
            CollectionAssert.Contains(_run.Calls, $"dialog({last},6269)");
        }
    

        [TestMethod]
        public async Task TheRashidCatacombsRunWithoutAClock()
        {
            await LoadAsync("timespace-80");

            Assert.IsFalse(_run.Calls.Any(c => c.StartsWith("clock(", StringComparison.Ordinal)));
        }

        [TestMethod]
        public async Task TheRashidCatacombsTravellerRoomOpensTheWayToTheExitRoom()
        {
            await LoadAsync("timespace-80");
            var westHall = Room(5005, 4, 0);
            var travellerRoom = Room(5005, 3, 0);
            var exitRoom = Room(5005, 2, 0);
            var before = _run.Calls.Count;

            _script.OnRoomCleared(_run, travellerRoom);

            CollectionAssert.AreEqual(new[]
            {
                $"dismiss({travellerRoom})",
                $"unlock({travellerRoom}->{westHall})",
                $"unlock({travellerRoom}->{exitRoom})",
                $"dialog({travellerRoom},9480)"
            }, CallsSince(before));
        }

        [TestMethod]
        [DataRow(5007, 5, 6, 9473, 9474, 4)]
        [DataRow(5009, 5, 0, 9477, 9478, 5)]
        [DataRow(5005, 3, 0, 9479, 9480, 6)]
        [DataRow(5005, 2, 0, 9481, 9482, 7)]
        public async Task TheRashidCatacombsMonstersWaitForTheTalkOfTheirRoomAndAnotherTalkFollowsTheFight(int map, int x, int y,
            int before, int after, int monsters)
        {
            await LoadAsync("timespace-80");
            var room = Room((short)map, (byte)x, (byte)y);
            Assert.IsFalse(_run.Calls.Any(c => c.StartsWith($"summon({room},", StringComparison.Ordinal)));

            _script.OnRoomEntered(_run, room);
            CollectionAssert.Contains(_run.Calls, $"dialog({room},{before})");
            _script.OnDialogClosed(_run, room, (short)before);
            Assert.HasCount(monsters, _run.Calls.Single(c => c.StartsWith($"summon({room},", StringComparison.Ordinal)).Split(',')[1..]);

            _script.OnRoomCleared(_run, room);
            CollectionAssert.Contains(_run.Calls, $"dialog({room},{after})");
        }

        [TestMethod]
        public async Task TheTravellerGivesUpAtSeventyPercentAndTheRoomIsClearedWithThem()
        {
            await LoadAsync("timespace-80");
            var room = Room(5005, 3, 0);
            CollectionAssert.Contains(_run.Calls, $"monsterLocker({room},1,1908)");

            _script.OnDialogClosed(_run, room, 9479);

            Assert.AreEqual(70, (int?)_run.Summoned.Single(m => m.VNum == 1908).FallsAtPercent);
        }

        [TestMethod]
        public async Task TheRashidCatacombsExitOpensOnlyWhenTheLastRoomIsCleared()
        {
            await LoadAsync("timespace-80");
            var exitRoom = Room(5005, 2, 0);
            Assert.IsFalse(_run.Calls.Contains($"unlockExit({exitRoom})"));

            _script.OnRoomCleared(_run, exitRoom);

            CollectionAssert.Contains(_run.Calls, $"unlockExit({exitRoom})");
        }

        [TestMethod]
        public async Task TheTurnedProtectorsAppearOnceTheirTalkIsClosed()
        {
            await LoadAsync("timespace-81");
            var turned = Room(217, 5, 8);

            _script.OnRoomEntered(_run, turned);
            Assert.IsFalse(_run.Calls.Any(c => c.StartsWith($"summon({turned},", StringComparison.Ordinal)));

            _script.OnDialogClosed(_run, turned, 9486);
            CollectionAssert.Contains(_run.Calls, $"summon({turned},1045,2010,2010,2010)");
        }

        [TestMethod]
        public async Task TheBrokenLeverOpensNothingAndTheTrapLeverRoomOpensTheWayNorth()
        {
            await LoadAsync("timespace-81");
            var brokenLever = Room(218, 5, 6);
            var trapLever = Room(217, 2, 4);
            var before = _run.Calls.Count;

            _script.OnButtonUsed(_run, brokenLever, 1);
            Assert.AreEqual(0, CallsSince(before).Count);

            _script.OnRoomCleared(_run, trapLever);
            CollectionAssert.Contains(CallsSince(before), $"unlock({brokenLever}->{Room(214, 5, 5)})");
        }

        [TestMethod]
        public async Task TheSealRoomOpensOnlyWhenTheLastLeverRoomIsCleared()
        {
            await LoadAsync("timespace-81");
            var eastPath = Room(215, 6, 3);
            var sealRoom = Room(217, 7, 3);
            var before = _run.Calls.Count;

            _script.OnRoomCleared(_run, eastPath);
            Assert.AreEqual(0, CallsSince(before).Count);

            _script.OnRoomCleared(_run, Room(217, 5, 1));
            CollectionAssert.Contains(CallsSince(before), $"unlock({eastPath}->{sealRoom})");
        }

        [TestMethod]
        public async Task TheMonstersTheLastLeverBringsCallForHelpWhenOneOfThemFellsSomeone()
        {
            await LoadAsync("timespace-81");
            var lastLever = Room(217, 5, 1);
            _script.OnButtonUsed(_run, lastLever, 1);
            var before = _run.Calls.Count;

            _run.Summoned.Single(m => m.OnKill != null && m.At == new Spot(11, 19)).OnKill!(_run);

            CollectionAssert.AreEqual(new[] { $"summon({lastLever},1042,1043)" }, CallsSince(before));
        }

        [TestMethod]
        public async Task FernonsSealKeyOpensBothDoorsOfItsRoomAndAddsTwoMinutes()
        {
            await LoadAsync("timespace-39");
            var keyRoom = Room(4410, 4, 5);
            var north = Room(4400, 4, 4);
            var south = Room(4403, 4, 6);
            CollectionAssert.Contains(_run.Calls, $"button({keyRoom},1,13,9,1057,1057,False)");
            var before = _run.Calls.Count;

            _script.OnButtonUsed(_run, keyRoom, 1);

            CollectionAssert.AreEqual(new[]
            {
                "message(DoorOpenedSomewhere)",
                $"unlock({keyRoom}->{north})",
                $"unlock({keyRoom}->{south})",
                "addClock(120s)"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task FernonsSealTrapRoomOpensItsDoorWhenItsMinuteRunsOut()
        {
            await LoadAsync("timespace-39");
            var trap = Room(4418, 4, 7);
            var back = Room(4406, 5, 7);

            _script.OnRoomEntered(_run, trap);
            CollectionAssert.Contains(_run.Calls, $"roomClock({trap},60s)");
            var before = _run.Calls.Count;
            RunTimers();

            var calls = CallsSince(before);
            CollectionAssert.Contains(calls, $"unlock({trap}->{back})");
            CollectionAssert.Contains(calls, "message(TIMESPACE_TRAPPED_FOREVER)");
            CollectionAssert.Contains(calls, "message(TIMESPACE_THE_DOOR_OPENED)");
        }

        [TestMethod]
        public async Task FernonsSealLastLeverRefillsTheClockAndOpensTheWayToTheLastRoom()
        {
            await LoadAsync("timespace-39");
            var leverRoom = Room(4420, 10, 7);
            var hallway = Room(4411, 2, 3);
            var last = Room(4411, 1, 3);
            Assert.IsTrue(_script.Definition.ProtectsNpc);
            CollectionAssert.Contains(_run.Calls, $"portal({hallway}->{last},locked)");
            var before = _run.Calls.Count;

            _script.OnButtonUsed(_run, leverRoom, 1);

            CollectionAssert.AreEqual(new[] { "clock(10m)", $"unlock({hallway}->{last})" }, CallsSince(before));
        }

        [TestMethod]
        public async Task FernonsFirstEnergyOpensTheWayToTheLastFightOnceEveryFightIsWon()
        {
            await LoadAsync("timespace-40");
            var hub = Room(4308, 2, 5);
            var next = Room(4306, 2, 6);
            var fights = new[]
            {
                Room(4310, 5, 2),
                Room(4310, 4, 3),
                Room(4306, 3, 4),
                Room(4309, 4, 5),
                Room(4301, 4, 6),
                Room(4301, 3, 6),
            };
            CollectionAssert.Contains(_run.Calls, $"portal({hub}->{next},locked)");

            foreach (var fight in fights[..^1])
            {
                _script.OnRoomCleared(_run, fight);
                _run.Cleared.Add(fight);
            }

            CollectionAssert.DoesNotContain(_run.Calls, $"unlock({hub}->{next})");
            var before = _run.Calls.Count;
            _script.OnRoomCleared(_run, fights[^1]);

            var calls = CallsSince(before);
            CollectionAssert.Contains(calls, $"unlock({hub}->{next})");
            CollectionAssert.Contains(calls, "message(NewGoal)");
        }

        [TestMethod]
        public async Task FernonsSecondEnergyOpensTheWestWayOnceTheEastFightsAreWon()
        {
            await LoadAsync("timespace-41");
            var hub = Room(4311, 5, 4);
            var next = Room(4308, 4, 4);
            var fights = new[]
            {
                Room(4306, 5, 2),
                Room(4306, 5, 3),
                Room(4309, 7, 4),
                Room(4301, 7, 5),
                Room(4306, 6, 5),
                Room(4301, 6, 6),
            };
            CollectionAssert.Contains(_run.Calls, $"portal({hub}->{next},locked)");

            foreach (var fight in fights[..^1])
            {
                _script.OnRoomCleared(_run, fight);
                _run.Cleared.Add(fight);
            }

            CollectionAssert.DoesNotContain(_run.Calls, $"unlock({hub}->{next})");
            var before = _run.Calls.Count;
            _script.OnRoomCleared(_run, fights[^1]);

            var calls = CallsSince(before);
            CollectionAssert.Contains(calls, $"unlock({hub}->{next})");
            CollectionAssert.Contains(calls, "message(NewGoal)");
        }

        [TestMethod]
        public async Task FernonsThirdEnergyOpensTheWayToTheLastRoomOnceTheThreeFirstFightsAreWon()
        {
            await LoadAsync("timespace-42");
            var hub = Room(4312, 6, 5);
            var next = Room(4301, 6, 6);
            var fights = new[]
            {
                Room(4307, 4, 2),
                Room(4306, 5, 3),
                Room(4309, 6, 4),
            };
            CollectionAssert.Contains(_run.Calls, $"portal({hub}->{next},locked)");

            foreach (var fight in fights[..^1])
            {
                _script.OnRoomCleared(_run, fight);
                _run.Cleared.Add(fight);
            }

            CollectionAssert.DoesNotContain(_run.Calls, $"unlock({hub}->{next})");
            var before = _run.Calls.Count;
            _script.OnRoomCleared(_run, fights[^1]);

            var calls = CallsSince(before);
            CollectionAssert.Contains(calls, $"unlock({hub}->{next})");
            CollectionAssert.Contains(calls, "message(NewGoal)");
        }

        [TestMethod]
        public async Task FernonsFourthEnergyFirstBattleCallsItsMonstersOnTheKillCountAndAddsTwoMinutes()
        {
            await LoadAsync("timespace-43");
            var hall = Room(4306, 5, 1);
            var battle = Room(4310, 5, 2);
            var west = Room(4308, 4, 2);
            var before = _run.Calls.Count;

            for (var kill = 0; kill < 9; kill++)
            {
                KillInRoom(battle, 134);
            }

            _script.OnRoomCleared(_run, battle);

            var calls = CallsSince(before);
            CollectionAssert.AreEqual(new[]
            {
                $"summon({battle},134,88)",
                $"summon({battle},134)",
                $"summon({battle},92,134)",
                $"summon({battle},88)",
                $"summon({battle},71)"
            }, calls.Where(c => c.StartsWith("summon(", StringComparison.Ordinal)).ToList());
            CollectionAssert.AreEqual(new[]
            {
                $"unlock({battle}->{hall})",
                $"unlock({battle}->{west})",
                "addClock(120s)",
                "message(QuickMissionComplete)"
            }, calls.Where(c => !c.StartsWith("summon(", StringComparison.Ordinal)).ToList());
        }

        [TestMethod]
        public async Task FernonsFourthEnergyEndsWhenItsLastRoomsObjectIsMoved()
        {
            await LoadAsync("timespace-43");
            var last = Room(4306, 7, 6);

            CollectionAssert.Contains(_script.Definition.Objectives.ToList(), new InstanceObjective(ObjectiveKind.UseObject, 1048, 1));
            CollectionAssert.Contains(_run.Calls, $"button({last},1,33,25,1048,1049,False)");
            var before = _run.Calls.Count;

            _script.OnButtonUsed(_run, last, 1);

            CollectionAssert.AreEqual(new[] { "message(ObjectHasBeenMoved)", $"dialog({last},6170)", "succeed" }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheKoarenPlanAmbushesStartAfterTheirTalkAndKenelDisappearsWithTheLast()
        {
            await LoadAsync("timespace-54");
            var hall = Room(4802, 1, 8);
            var ambush = Room(4808, 1, 9);
            var south = Room(4811, 1, 10);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, ambush);
            Assert.IsFalse(CallsSince(before).Any(c => c.StartsWith($"summon({ambush},", StringComparison.Ordinal)));

            _script.OnDialogClosed(_run, ambush, 6271);
            for (var kill = 0; kill < 5; kill++)
            {
                KillInRoom(ambush, 119);
            }

            _script.OnRoomCleared(_run, ambush);

            var calls = CallsSince(before);
            CollectionAssert.AreEqual(new[]
            {
                $"summon({ambush},119,119,116,119,116,315)",
                $"summon({ambush},122)",
                $"summon({ambush},122)",
                $"summon({ambush},122)"
            }, calls.Where(c => c.StartsWith("summon(", StringComparison.Ordinal)).ToList());
            CollectionAssert.Contains(calls, $"unlock({ambush}->{hall})");
            CollectionAssert.Contains(calls, $"unlock({ambush}->{south})");
            CollectionAssert.Contains(calls, "addClock(200s)");
            CollectionAssert.Contains(calls, "message(TIMESPACE_KENEL_DISAPPEARED)");
        }

        [TestMethod]
        public async Task TheKoarenPlanLastFightOpensTheExitAndTalks()
        {
            await LoadAsync("timespace-54");
            var last = Room(4811, 2, 7);
            var before = _run.Calls.Count;

            _script.OnDialogClosed(_run, last, 6274);
            _script.OnRoomCleared(_run, last);

            var calls = CallsSince(before);
            CollectionAssert.Contains(calls, $"summon({last},116,116,119,315)");
            CollectionAssert.Contains(calls, $"unlockExit({last})");
            CollectionAssert.Contains(calls, $"dialog({last},6275)");
        }

        [TestMethod]
        public async Task TheFirstShaneraDungeonsTrapCallsItsWavesOnTheKillCountAndAddsTime()
        {
            await LoadAsync("timespace-57");
            var hub = Room(4800, 2, 6);
            var trap = Room(4815, 2, 5);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, trap);
            for (var kill = 0; kill < 10; kill++)
            {
                KillInRoom(trap, 242);
            }

            _script.OnRoomCleared(_run, trap);

            var calls = CallsSince(before);
            CollectionAssert.AreEqual(new[]
            {
                $"summon({trap},242,242,242,225)",
                $"summon({trap},225)",
                $"summon({trap},225)",
                $"summon({trap},225,246)"
            }, calls.Where(c => c.StartsWith("summon(", StringComparison.Ordinal)).ToList());
            CollectionAssert.Contains(calls, $"roomClock({trap},150s)");
            CollectionAssert.Contains(calls, $"unlock({trap}->{hub})");
            CollectionAssert.Contains(calls, "addClock(200s)");
            CollectionAssert.Contains(calls, "message(TIMESPACE_EVERY_MONSTER_ELIMINATED)");
        }

        [TestMethod]
        public async Task TheFirstShaneraDungeonsLastFightOpensTheWayOnAndTheExitIsOpen()
        {
            await LoadAsync("timespace-57");
            var crossing = Room(4803, 9, 5);
            var fight = Room(4814, 8, 5);
            var north = Room(4809, 9, 4);
            var before = _run.Calls.Count;

            _script.OnRoomCleared(_run, fight);

            var calls = CallsSince(before);
            CollectionAssert.Contains(calls, $"unlock({fight}->{crossing})");
            CollectionAssert.Contains(calls, $"unlock({crossing}->{north})");
            CollectionAssert.Contains(calls, "message(QuickMissionComplete)");
            CollectionAssert.Contains(_run.Calls, $"exit({Room(4805, 9, 3)},open)");
        }

        [TestMethod]
        public async Task TheSecondShaneraDungeonsHoldOutRoomStartsItsClockWhenTheTalkCloses()
        {
            await LoadAsync("timespace-58");
            var hold = Room(4803, 9, 9);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, hold);
            Assert.IsFalse(CallsSince(before).Any(c => c.StartsWith($"roomClock({hold},", StringComparison.Ordinal)));

            _script.OnDialogClosed(_run, hold, 6293);

            var calls = CallsSince(before);
            CollectionAssert.Contains(calls, $"dialog({hold},6293)");
            CollectionAssert.Contains(calls, $"roomClock({hold},300s)");
        }

        [TestMethod]
        public async Task TheSecondShaneraDungeonsArenaCallsItsWavesOnTheKillCountAndAddsTime()
        {
            await LoadAsync("timespace-58");
            var arena = Room(4815, 2, 5);
            var before = _run.Calls.Count;

            for (var kill = 0; kill < 11; kill++)
            {
                KillInRoom(arena, 225);
            }

            _script.OnRoomCleared(_run, arena);

            var calls = CallsSince(before);
            CollectionAssert.AreEqual(new[]
            {
                $"summon({arena},245)",
                $"summon({arena},234,234)",
                $"summon({arena},245)",
                $"summon({arena},243,243)"
            }, calls.Where(c => c.StartsWith("summon(", StringComparison.Ordinal)).ToList());
            CollectionAssert.Contains(calls, "addClock(200s)");
            CollectionAssert.Contains(calls, "message(TIMESPACE_EVERY_MONSTER_ELIMINATED)");
        }

        [TestMethod]
        public async Task TheMazeOfPainsKeyCallsTheDestinyRoomsMonsters()
        {
            await LoadAsync("timespace-60");
            var destiny = Room(4705, 1, 5);
            var discipline = Room(4704, 2, 5);
            var before = _run.Calls.Count;

            Switch(destiny, 1);
            _script.OnRoomCleared(_run, destiny);

            var calls = CallsSince(before);
            CollectionAssert.Contains(calls, "message(DoorOpenedSomewhere)");
            CollectionAssert.Contains(calls, $"summon({destiny},246,246,246,246,246,246,246,246,246,246,246,246)");
            CollectionAssert.Contains(calls, $"unlock({destiny}->{discipline})");
            CollectionAssert.Contains(calls, "message(QuickMissionComplete)");
        }

        [TestMethod]
        public async Task TheMazeOfPainOpensTheRoomOfPatienceOnceEveryObjectIsMoved()
        {
            await LoadAsync("timespace-60");
            var rooms = new[] { Room(4705, 3, 5), Room(4709, 4, 5), Room(4707, 4, 6), Room(4702, 4, 7),
                Room(4702, 3, 7), Room(4711, 2, 7), Room(4707, 2, 6), Room(4716, 3, 6) };
            var junction = Room(4702, 4, 7);
            var patience = Room(2105, 5, 7);

            foreach (var room in rooms.SkipLast(1))
            {
                Switch(room, 1);
            }

            Assert.IsFalse(_run.Calls.Contains($"unlock({junction}->{patience})"));

            Switch(rooms[^1], 1);

            CollectionAssert.Contains(_run.Calls, $"unlock({junction}->{patience})");
            CollectionAssert.Contains(_run.Calls, "message(TIMESPACE_DISCIPLINE_ROOM_DONE)");
            Assert.AreEqual(8, _run.Calls.Count(c => c == "message(ObjectHasBeenMoved)"));
        }

        [TestMethod]
        public async Task TheFinalTrialsArenasFillWhenTheirTalkClosesAndOpenBothWaysOnceCleared()
        {
            await LoadAsync("timespace-45");
            var arena = Room(4501, 4, 4);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, arena);
            Assert.IsFalse(CallsSince(before).Any(c => c.StartsWith($"summon({arena},", StringComparison.Ordinal)));

            _script.OnDialogClosed(_run, arena, 6224);
            for (var kill = 0; kill < 8; kill++)
            {
                KillInRoom(arena, 154);
            }

            _script.OnRoomCleared(_run, arena);

            var calls = CallsSince(before);
            Assert.AreEqual(15, calls.Where(c => c.StartsWith($"summon({arena},", StringComparison.Ordinal))
                .Sum(c => c.Split(',').Length - 1));
            CollectionAssert.Contains(calls, $"unlock({arena}->{Room(4500, 4, 3)})");
            CollectionAssert.Contains(calls, $"unlock({arena}->{Room(4501, 4, 5)})");
            CollectionAssert.Contains(calls, $"dialog({arena},6227)");
        }

        [TestMethod]
        [DataRow((short)4500, (byte)2, 1)]
        [DataRow((short)4500, (byte)3, 1)]
        [DataRow((short)4501, (byte)4, 1)]
        [DataRow((short)4501, (byte)5, 2)]
        [DataRow((short)4502, (byte)6, 2)]
        public async Task TheFinalTrialsArenasAreWonByTheirStrongOnesAndTheRestLeave(short map, byte y, int strongOnes)
        {
            await LoadAsync("timespace-45");
            var arena = Room(map, 4, y);

            CollectionAssert.Contains(_run.Calls, $"monsterLocker({arena},{strongOnes},155)");

            var before = _run.Calls.Count;
            _script.OnRoomCleared(_run, arena);

            CollectionAssert.Contains(CallsSince(before), $"dismiss({arena})");
        }

        [TestMethod]
        public async Task TheFinalTrialEndsWithTwoTalksOnceTheLastArenasTenStrongOnesFall()
        {
            await LoadAsync("timespace-45");
            var last = Room(4503, 4, 7);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, last);
            _script.OnDialogClosed(_run, last, 6230);
            _script.OnRoomCleared(_run, last);

            CollectionAssert.AreEqual(new[] { $"dialog({last},6231)", $"dialog({last},6232)", "succeed" }, CallsSince(before).TakeLast(3).ToList());
        }

        [TestMethod]
        public async Task TheFinalTrialKeepsCallingItsMonstersUntilTheThirtyFirstKill()
        {
            await LoadAsync("timespace-45");
            var last = Room(4503, 4, 7);
            _script.OnRoomEntered(_run, last);
            _script.OnDialogClosed(_run, last, 6230);
            var waves = new List<string>();

            for (var kill = 1; kill <= 32; kill++)
            {
                var before = _run.Calls.Count;
                KillInRoom(last, 154);
                waves.AddRange(CallsSince(before).Where(c => c.StartsWith($"summon({last},", StringComparison.Ordinal)));
            }

            CollectionAssert.AreEqual(new[]
            {
                $"summon({last},154)", $"summon({last},154)", $"summon({last},154,154,154)", $"summon({last},154,154)"
            }, waves.TakeLast(4).ToList());
            Assert.HasCount(29, waves);
        }

        [TestMethod]
        public async Task SomeoneWaitsInTheLastRoomBehindTheSeal()
        {
            await LoadAsync("timespace-81");

            CollectionAssert.Contains(_run.Calls, $"npcs({Room(217, 8, 3)},2006)");
        }

        [TestMethod]
        public async Task TheMysteriousTreasuresKeyOpensTwoOfItsRoomsDoors()
        {
            await LoadAsync("timespace-53");
            var keys = Room(4800, 2, 7);
            CollectionAssert.Contains(_run.Calls, $"button({keys},1,9,16,1057,1057,False)");
            var before = _run.Calls.Count;

            _script.OnButtonUsed(_run, keys, 1);

            CollectionAssert.AreEqual(new[]
            {
                "message(DoorOpenedSomewhere)",
                $"unlock({keys}->{Room(4802, 1, 7)})",
                $"unlock({keys}->{Room(4803, 2, 8)})",
                "message(FindKey)",
                "message(NewGoal)"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheMysteriousTreasureEndsWhenItsArtifactIsPickedUp()
        {
            await LoadAsync("timespace-53");
            var artifact = Room(4801, 4, 5);
            CollectionAssert.Contains(_script.Definition.Objectives.ToList(), new InstanceObjective(ObjectiveKind.CollectItem, 1059, 1));
            var before = _run.Calls.Count;

            _script.OnItemCollected(_run, artifact, 1059);

            CollectionAssert.AreEqual(new[] { "succeed" }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheKingOfHorrorComesWithHisCourtOnceTheTalkClosesAndItsWavesFollowTheKillCount()
        {
            await LoadAsync("timespace-63");
            var throne = Room(34, 2, 8);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, throne);
            Assert.IsFalse(CallsSince(before).Any(c => c.StartsWith($"summon({throne},", StringComparison.Ordinal)));

            _script.OnDialogClosed(_run, throne, 6312);
            for (var kill = 0; kill < 10; kill++)
            {
                KillInRoom(throne, 265);
            }

            CollectionAssert.AreEqual(new[]
            {
                $"summon({throne},950,243,243,950,243,243,254,266)",
                $"summon({throne},265)",
                $"summon({throne},265)",
                $"summon({throne},265)",
                $"summon({throne},265)",
                $"summon({throne},254,262,254,254,254)",
                $"summon({throne},263)",
                $"summon({throne},263)",
                $"summon({throne},263)",
                $"summon({throne},262)"
            }, CallsSince(before).Where(c => c.StartsWith("summon(", StringComparison.Ordinal)).ToList());
        }

        [TestMethod]
        public async Task TheKingOfHorrorsFallSendsHisGuardsAwayAndEndsTheRun()
        {
            await LoadAsync("timespace-63");
            var throne = Room(34, 2, 8);
            _script.OnDialogClosed(_run, throne, 6312);
            // Past the last kill that brings him guards.
            _run.Kills[throne] = 20;
            var before = _run.Calls.Count;

            Fall(266, 21, 22);

            CollectionAssert.AreEqual(new[]
            {
                $"dismiss({throne},950)",
                "message(QuickMissionComplete)",
                $"dialog({throne},6313)",
                "succeed"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task ThePreciousTreasuresSealedKeyOpensTwoOfItsRoomsDoors()
        {
            await LoadAsync("timespace-47");
            var keys = Room(4800, 3, 7);
            var west = Room(4800, 2, 7);
            var south = Room(4803, 3, 8);
            CollectionAssert.Contains(_run.Calls, $"button({keys},1,15,11,1057,1057,False)");
            var before = _run.Calls.Count;

            _script.OnButtonUsed(_run, keys, 1);

            CollectionAssert.AreEqual(new[]
            {
                "message(DoorOpenedSomewhere)",
                $"unlock({keys}->{west})",
                $"unlock({keys}->{south})",
                "message(FindKey)",
                "message(NewGoal)"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task ThePreciousTreasuresLastRoomOpensWhenItsClockRunsOutAndAddsTime()
        {
            await LoadAsync("timespace-47");
            var last = Room(4810, 5, 8);
            var north = Room(4804, 5, 7);
            var west = Room(4803, 4, 8);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, last);
            RunTimers();

            var calls = CallsSince(before);
            CollectionAssert.Contains(calls, $"roomClock({last},120s)");
            CollectionAssert.Contains(calls, $"unlock({last}->{north})");
            CollectionAssert.Contains(calls, $"unlock({last}->{west})");
            CollectionAssert.Contains(calls, "addClock(150s)");
            CollectionAssert.Contains(calls, "message(TIMESPACE_VICTORY_BONUS_TIME,150)");
        }

        [TestMethod]
        public async Task HellsHoldOutRoomCallsThreeEnemiesEvery30SecondsAndOpensWhenItsClockRunsOut()
        {
            await LoadAsync("timespace-62");
            var holdOut = Room(4708, 4, 7);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, holdOut);
            RunTimers();

            var calls = CallsSince(before);
            CollectionAssert.Contains(calls, $"roomClock({holdOut},180s)");
            Assert.AreEqual(6, calls.Count(c => c == "message(EnemiesReinforcements)"));
            CollectionAssert.Contains(calls, $"unlock({holdOut}->{Room(4712, 4, 6)})");
            CollectionAssert.Contains(calls, $"unlock({holdOut}->{Room(4710, 4, 8)})");
            CollectionAssert.Contains(calls, "addClock(420s)");
            CollectionAssert.Contains(calls, $"dialog({holdOut},6306)");
        }

        [TestMethod]
        public async Task HellsLastRoomCallsItsDemonsOnTheKillCountAndEndsTheRun()
        {
            await LoadAsync("timespace-62");
            var last = Room(4717, 8, 7);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, last);
            _script.OnDialogClosed(_run, last, 6310);
            for (var kill = 0; kill < 25; kill++)
            {
                KillInRoom(last, 254);
            }

            _script.OnRoomCleared(_run, last);

            var calls = CallsSince(before);
            Assert.AreEqual(28, calls.Where(c => c.StartsWith($"summon({last},", StringComparison.Ordinal))
                .Sum(c => c.Split(',').Length - 1));
            CollectionAssert.Contains(calls, $"unlock({last}->{Room(4710, 8, 8)})");
            CollectionAssert.Contains(calls, $"dialog({last},6311)");
            Assert.AreEqual("succeed", calls[^1]);
        }

        [TestMethod]
        [DataRow((short)4805, (byte)2, (byte)3)]
        [DataRow((short)4811, (byte)3, (byte)4)]
        [DataRow((short)4805, (byte)4, (byte)4)]
        [DataRow((short)4810, (byte)5, (byte)5)]
        [DataRow((short)4806, (byte)4, (byte)7)]
        [DataRow((short)4809, (byte)5, (byte)7)]
        public async Task TheCounterAttacksPatrolsCallAKenkoForEachOfTheirFirstFourFalls(short vNum, byte x, byte y)
        {
            await LoadAsync("timespace-56");
            var patrol = Room(vNum, x, y);
            CollectionAssert.Contains(_run.Calls, $"summon({patrol},236,236)");
            var before = _run.Calls.Count;

            for (var i = 0; i < 6; i++)
            {
                KillInRoom(patrol, 236);
            }

            CollectionAssert.AreEqual(new[]
            {
                $"summon({patrol},245)",
                $"summon({patrol},236)",
                $"summon({patrol},245)",
                $"summon({patrol},205)"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheCounterAttacksCellBlockFightsAfterItsTalkAndAddsAHundredSeconds()
        {
            await LoadAsync("timespace-56");
            var cellBlock = Room(2100, 3, 3);
            _script.OnRoomEntered(_run, cellBlock);
            Assert.IsFalse(_run.Calls.Any(c => c.StartsWith($"summon({cellBlock},", StringComparison.Ordinal)));
            _script.OnDialogClosed(_run, cellBlock, 6282);
            var before = _run.Calls.Count;

            for (var i = 0; i < 8; i++)
            {
                KillInRoom(cellBlock, 122);
            }

            _script.OnRoomCleared(_run, cellBlock);

            CollectionAssert.AreEqual(new[]
            {
                $"summon({cellBlock},122,122)",
                $"summon({cellBlock},325)",
                $"summon({cellBlock},122,122)",
                $"summon({cellBlock},122)",
                $"summon({cellBlock},325)",
                $"summon({cellBlock},122)",
                $"unlock({cellBlock}->{Room(4805, 2, 3)})",
                $"unlock({cellBlock}->{Room(4811, 3, 4)})",
                "addClock(100s)",
                $"dialog({cellBlock},6283)"
            }, CallsSince(before));
            CollectionAssert.Contains(_run.Calls, $"summon({cellBlock},325,325,122,122,122,122,326,315)");
        }

        [TestMethod]
        public async Task TheCounterAttacksSiegeHoldsSixWavesForThreeMinutes()
        {
            await LoadAsync("timespace-56");
            var siege = Room(2100, 5, 4);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, siege);
            RunTimers();

            var calls = CallsSince(before);
            Assert.AreEqual($"roomClock({siege},180s)", calls[0]);
            var waves = calls.Where(c => c.StartsWith($"summon({siege},", StringComparison.Ordinal)).ToList();
            Assert.AreEqual(6, waves.Count);
            Assert.IsTrue(waves.All(w => w == $"summon({siege},147,147,147,150,150,153,153)"));
            Assert.AreEqual(6, calls.Count(c => c == "message(EnemiesReinforcements)"));
        }

        [TestMethod]
        public async Task TheCounterAttacksRaidsShareTheirReinforcementsAndOnlyTheFirstAddsTime()
        {
            await LoadAsync("timespace-56");
            var firstRaid = Room(2100, 3, 5);
            var secondRaid = Room(2100, 3, 7);
            var before = _run.Calls.Count;

            for (var i = 0; i < 17; i++)
            {
                KillInRoom(secondRaid, 150);
            }

            CollectionAssert.AreEqual(new[]
            {
                $"summon({secondRaid},150)",
                $"summon({secondRaid},150)",
                $"summon({secondRaid},147)",
                $"summon({secondRaid},153)",
                $"summon({secondRaid},147)",
                $"summon({secondRaid},153)",
                $"summon({secondRaid},147,147)",
                $"summon({secondRaid},153)",
                $"summon({secondRaid},147,147)",
                $"summon({secondRaid},147)",
                $"summon({secondRaid},147)"
            }, CallsSince(before));

            _script.OnRoomCleared(_run, firstRaid);
            _script.OnRoomCleared(_run, secondRaid);

            Assert.AreEqual(1, _run.Calls.Count(c => c.StartsWith("addClock(", StringComparison.Ordinal)));
            Assert.AreEqual(2, _run.Calls.Count(c => c == "message(QuickMissionComplete)"));
        }

        [TestMethod]
        public async Task TheCounterAttackEndsInKorrkoarensHideoutWithAnOpenExit()
        {
            await LoadAsync("timespace-56");
            var hideout = Room(4807, 5, 8);

            _script.OnRoomEntered(_run, hideout);

            CollectionAssert.Contains(_run.Calls, $"exit({hideout},open)");
            CollectionAssert.Contains(_run.Calls, $"dialog({hideout},6288)");
        }

        [TestMethod]
        public async Task TheBasiliskTimeSpacePaysItsGoldPerKill()
        {
            await LoadAsync("timespace-529");

            Assert.AreEqual(9360, _script.Definition.GoldFor(45));
            Assert.AreEqual(3, _script.Definition.Lives);
        }

        [TestMethod]
        public async Task TheBasiliskDenEndsWithTheBasilisksFall()
        {
            await LoadAsync("timespace-529");
            var den = Room(4630, 3, 9);

            CollectionAssert.Contains(_run.Calls, $"monsterLocker({den},1,494)");
        }

        [TestMethod]
        public async Task TheBasiliskWestPassageCallsItsReinforcementsByTheNumberOfKills()
        {
            await LoadAsync("timespace-529");
            var passage = Room(4631, 4, 8);
            var before = _run.Calls.Count;

            KillInRoom(passage, 484);
            KillInRoom(passage, 484);
            KillInRoom(passage, 484);

            CollectionAssert.AreEqual(new[]
            {
                $"summon({passage},484,470)",
                $"summon({passage},470)"
            }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheBasiliskCrossingHoldsItsFightOnceTheKillFightsAreWonAfterTheSiege()
        {
            await LoadAsync("timespace-529");
            var crossing = Room(4637, 5, 7);
            var siege = Room(4630, 7, 9);
            _script.OnRoomEntered(_run, siege);
            RunTimers();
            var fights = KillFightsOfTheBasilisk();
            foreach (var fight in fights[..^1])
            {
                _script.OnRoomCleared(_run, fight);
                _run.Cleared.Add(fight);
            }

            CollectionAssert.DoesNotContain(_run.Calls, $"summon({crossing},484,470)");
            var before = _run.Calls.Count;
            _script.OnRoomCleared(_run, fights[^1]);
            _run.Cleared.Add(fights[^1]);

            TheCrossingFightShouldBeHeldSince(before);
        }

        [TestMethod]
        [DataRow((short)484)]
        [DataRow((short)470)]
        public async Task TheBasiliskCrossingBringsTheSameMonstersWhicheverFallsFirst(short first)
        {
            await LoadAsync("timespace-529");
            var crossing = Room(4637, 5, 7);
            var before = _run.Calls.Count;

            KillInRoom(crossing, first);
            KillInRoom(crossing, 470);

            CollectionAssert.AreEqual(new[] { $"summon({crossing},470)", $"summon({crossing},484,484)" }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheBasiliskCrossingHoldsItsFightWhenTheSiegeClockRunsOutLast()
        {
            await LoadAsync("timespace-529");
            var crossing = Room(4637, 5, 7);
            var siege = Room(4630, 7, 9);
            foreach (var fight in KillFightsOfTheBasilisk())
            {
                _script.OnRoomCleared(_run, fight);
                _run.Cleared.Add(fight);
            }

            CollectionAssert.DoesNotContain(_run.Calls, $"summon({crossing},484,470)");
            var before = _run.Calls.Count;
            _script.OnRoomEntered(_run, siege);
            RunTimers();

            TheCrossingFightShouldBeHeldSince(before);
        }

        private int[] KillFightsOfTheBasilisk() =>
            [Room(4630, 3, 9), Room(4631, 4, 8), Room(4634, 4, 7), Room(4635, 6, 7), Room(4631, 6, 8)];

        private void TheCrossingFightShouldBeHeldSince(int before)
        {
            var crossing = Room(4637, 5, 7);
            var lair = Room(4631, 5, 6);
            _script.OnRoomCleared(_run, crossing);
            var calls = CallsSince(before);
            CollectionAssert.Contains(calls, $"summon({crossing},484,470)");
            CollectionAssert.Contains(calls, $"objective({crossing},TIMESPACE_GOAL_KILL_ALL_ENEMIES)");
            CollectionAssert.Contains(calls, $"unlock({crossing}->{lair})");
        }

        [TestMethod]
        public async Task TheBasiliskSiegeSendsAMonsterEveryHalfMinuteWithAMinuteOffBeforeTheMummies()
        {
            await LoadAsync("timespace-529");
            var siege = Room(4630, 7, 9);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, siege);
            RunTimers();

            var summons = CallsSince(before).Where(c => c.StartsWith($"summon({siege},", StringComparison.Ordinal)).ToList();
            CollectionAssert.AreEqual(new[]
            {
                $"summon({siege},476)", $"summon({siege},476)", $"summon({siege},476)", $"summon({siege},476)",
                $"summon({siege},476)", $"summon({siege},467)", $"summon({siege},467)", $"summon({siege},467)",
                $"summon({siege},467)", $"summon({siege},467,484)"
            }, summons);
            CollectionAssert.Contains(_run.Calls, $"dismiss({siege})");
        }
    
        [TestMethod]
        public async Task TheIceSealGuardPostCallsThreeMoreGuardsOnItsFifthKill()
        {
            await LoadAsync("timespace-670");
            var guardPost = Room(4680, 3, 5);
            _script.OnRoomEntered(_run, guardPost);
            _script.OnDialogClosed(_run, guardPost, 9611);

            for (var kill = 1; kill <= 4; kill++)
            {
                KillInRoom(guardPost, 2055);
            }

            var before = _run.Calls.Count;
            KillInRoom(guardPost, 2055);

            CollectionAssert.AreEqual(new[] { $"summon({guardPost},2055,2055,2055)" }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheIceSealFallsWithItsCommanderAndTheLastTalkWinsTheRun()
        {
            await LoadAsync("timespace-670");
            var sealChamber = Room(4683, 2, 8);
            CollectionAssert.Contains(_run.Calls, $"monsterLocker({sealChamber},1,2060)");

            _script.OnRoomCleared(_run, sealChamber);
            var before = _run.Calls.Count;
            _script.OnDialogClosed(_run, sealChamber, 9615);

            CollectionAssert.Contains(_run.Calls, $"dismiss({sealChamber})");
            CollectionAssert.Contains(_run.Calls, $"dialog({sealChamber},9615)");
            Assert.AreEqual("succeed", CallsSince(before)[^1]);
        }

        [TestMethod]
        public async Task TheIceSealCampsAnnounceTheirGoalOnceTheirTalkIsClosed()
        {
            await LoadAsync("timespace-670");
            foreach (var (room, talk) in new[] { (Room(4680, 4, 6), 9612), (Room(4682, 4, 8), 9613), (Room(4683, 2, 8), 9614) })
            {
                var before = _run.Calls.Count;
                _script.OnRoomEntered(_run, room);
                CollectionAssert.AreEqual(new[] { $"dialog({room},{talk})" }, CallsSince(before));

                _script.OnDialogClosed(_run, room, talk);
                Assert.AreEqual("message(NewGoal)", _run.Calls[^1]);
            }
        }

        [TestMethod]
        public async Task EachOfTheSevenWavesOfTimeSpace626IsAnnounced()
        {
            await LoadAsync("timespace-626");
            var holdout = Room(4206, 3, 10);
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, holdout);
            RunTimers();

            Assert.AreEqual(7, CallsSince(before).Count(c => c == "message(EnemiesReinforcements)"));
        }

        [TestMethod]
        [DataRow("timespace-519", 35, 91, 70)]
        [DataRow("timespace-520", 45, 126, 90)]
        [DataRow("timespace-521", 45, 126, 90)]
        [DataRow("timespace-624", 30, 78, 900)]
        [DataRow("timespace-625", 30, 78, 900)]
        [DataRow("timespace-626", 30, 78, 900)]
        [DataRow("timespace-628", 44, 0, 440)]
        [DataRow("timespace-668", 70, 238, 2100)]
        public async Task ASideTimeSpacePaysByItsLevelGoldForEachKillAndItsReputation(string name, int level, int goldPerKill,
            int reputation)
        {
            await LoadAsync(name);

            Assert.AreEqual(level, _script.Definition.LevelMinimum);
            Assert.AreEqual(goldPerKill * 3L, _script.Definition.GoldFor(3));
            Assert.AreEqual(reputation, _script.Definition.Reputation);
        }

        [TestMethod]
        [DataRow("timespace-519", 300)]
        [DataRow("timespace-520", 420)]
        [DataRow("timespace-521", 450)]
        [DataRow("timespace-624", 200)]
        [DataRow("timespace-625", 250)]
        [DataRow("timespace-626", 300)]
        public async Task TheClockIsAlreadyShownInTheFirstRoom(string name, int seconds)
        {
            await LoadAsync(name);
            var second = _script.Definition.Rooms[1].Key;
            var before = _run.Calls.Count;

            _script.OnRoomEntered(_run, second);

            CollectionAssert.Contains(_run.Calls.Take(before).ToList(), $"clock({TimeSpan.FromSeconds(seconds).TotalMinutes}m)");
            Assert.IsFalse(CallsSince(before).Any(c => c.StartsWith("clock(", StringComparison.Ordinal)));
        }

        [TestMethod]
        public async Task TimeSpace521IsWonOnlyOnceItsLastTalkIsClosed()
        {
            await LoadAsync("timespace-521");
            var lastFight = _script.Definition.Rooms[^1].Key;
            var before = _run.Calls.Count;

            _script.OnRoomCleared(_run, lastFight);
            var onClear = CallsSince(before);
            _script.OnDialogClosed(_run, lastFight, 6331);

            CollectionAssert.AreEqual(
                new[] { "message(QuickMissionComplete)", "message(NewGoal)", $"dialog({lastFight},6331)" }, onClear);
            Assert.AreEqual("succeed", _run.Calls[^1]);
        }

        [TestMethod]
        public async Task TimeSpace520AnnouncesTheNextGoalInTheRoomWhoseWayOpened()
        {
            await LoadAsync("timespace-520");
            var crossroads = Room(4102, 3, 7);
            var before = _run.Calls.Count;

            _script.OnButtonUsed(_run, _run.Buttons[^1].Room, _run.Buttons[^1].Button);

            CollectionAssert.AreEqual(
                new[] { $"announce({crossroads},QuickMissionComplete)", $"announce({crossroads},NewGoal)" },
                CallsSince(before).TakeLast(2).ToList());
        }

        [TestMethod]
        public async Task TheHeroesOfFireLastAttackRoomCallsFourMoreOnItsFifthKill()
        {
            await LoadAsync("timespace-668");
            var secondAttack = Room(218, 5, 4);
            _script.OnRoomEntered(_run, secondAttack);

            for (var kill = 1; kill <= 4; kill++)
            {
                KillInRoom(secondAttack, 2037);
            }

            var before = _run.Calls.Count;
            KillInRoom(secondAttack, 2037);

            CollectionAssert.AreEqual(new[] { $"summon({secondAttack},2037,2038,2039,2039)" }, CallsSince(before));
        }

        [TestMethod]
        public async Task TheHeroesOfFireRoomSpawnsOnlyOnceItsTalkIsClosed()
        {
            await LoadAsync("timespace-668");
            var heroes = Room(218, 5, 2);
            Assert.IsTrue(_run.Calls.Contains($"npcs({heroes},2042,2040)"));

            _script.OnRoomEntered(_run, heroes);
            Assert.IsFalse(_run.Calls.Any(c => c.StartsWith($"summon({heroes},", StringComparison.Ordinal)));
            CollectionAssert.Contains(_run.Calls, $"dialog({heroes},9564)");

            _script.OnDialogClosed(_run, heroes, 9564);
            Assert.AreEqual(1, _run.Calls.Count(c => c.StartsWith($"summon({heroes},", StringComparison.Ordinal)));
        }

        [TestMethod]
        public async Task FieryAchillesFallingEndsTheLairAndItsTalkWinsTheRun()
        {
            await LoadAsync("timespace-668");
            var lair = Room(218, 4, 0);
            CollectionAssert.Contains(_run.Calls, $"monsterLocker({lair},1,2035)");

            _script.OnRoomCleared(_run, lair);
            CollectionAssert.Contains(_run.Calls, $"dismiss({lair})");
            CollectionAssert.Contains(_run.Calls, $"dialog({lair},9568)");
            var before = _run.Calls.Count;
            _script.OnDialogClosed(_run, lair, 9568);

            Assert.AreEqual("succeed", CallsSince(before)[^1]);
        }

        [TestMethod]
        public async Task AchillesFallingAmongTheFirstThreeKillsBringsNoReinforcements()
        {
            await LoadAsync("timespace-668");
            var lair = Room(218, 4, 0);
            _script.OnRoomEntered(_run, lair);
            _script.OnDialogClosed(_run, lair, 9567);
            KillInRoom(lair, 2035);
            _script.OnRoomCleared(_run, lair);
            _run.Cleared.Add(lair);
            KillInRoom(lair, 2037);

            var before = _run.Calls.Count;
            KillInRoom(lair, 2037);

            Assert.IsFalse(CallsSince(before).Any(c => c.StartsWith($"summon({lair},", StringComparison.Ordinal)));
        }

        [TestMethod]
        public async Task AchillesFallingAsTheThirdKillBringsNoReinforcements()
        {
            await LoadAsync("timespace-668");
            var lair = Room(218, 4, 0);
            _script.OnRoomEntered(_run, lair);
            _script.OnDialogClosed(_run, lair, 9567);
            KillInRoom(lair, 2037);
            KillInRoom(lair, 2037);

            var before = _run.Calls.Count;
            KillInRoom(lair, 2035);

            Assert.IsFalse(CallsSince(before).Any(c => c.StartsWith($"summon({lair},", StringComparison.Ordinal)));
        }
    }
}
