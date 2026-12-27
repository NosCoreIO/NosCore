//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Resource;
using NosCore.Instances.Abstractions;
using NosCore.Instances.Scripting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Instances.Tests
{
    [TestClass]
    public class TimeSpaceScriptsTests
    {
        private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "instances");

        public static IEnumerable<object[]> TimeSpaces() =>
            Directory.GetFiles(Folder, "timespace-*.csx")
                .Select(Path.GetFileNameWithoutExtension)
                .Where(name => name != "timespace-sample")
                .Select(name => new object[] { name! });

        private static async Task<IInstanceScript> LoadAsync(string name) =>
            await new CsxInstanceScriptLoader(Folder).LoadAsync(name)
            ?? throw new AssertFailedException($"{name}.csx did not load.");

        [TestMethod]
        [DynamicData(nameof(TimeSpaces))]
        public async Task ATimeSpaceScriptCarriesTheIdItIsNamedAfter(string name)
        {
            var script = await LoadAsync(name);

            Assert.AreEqual($"timespace-{script.Definition.Id:00}", name);
            Assert.IsTrue(script.Definition.LevelMinimum > 0);
            Assert.AreEqual($"TIMESPACE_{script.Definition.Id}_TITLE", script.Definition.TitleKey?.ToString());
            Assert.IsTrue(script.Definition.Lives > 0);
        }

        // A replacement character means the script was saved in the wrong encoding; the client draws it as a broken glyph.
        [TestMethod]
        [DynamicData(nameof(TimeSpaces))]
        public async Task ATimeSpaceTitleHasNoBrokenCharacter(string name)
        {
            var script = await LoadAsync(name);

            var key = script.Definition.TitleKey?.ToString() ?? string.Empty;

            Assert.IsTrue(LocalizedResources.Languages[LocalizedResources.English].ContainsKey(key), key);
            foreach (var texts in LocalizedResources.Languages.Values)
            {
                Assert.IsFalse(texts.TryGetValue(key, out var title) && title.Contains('\uFFFD'), title);
            }
        }

        // Kills of a kept map's own monsters count, but the Perfect stamp's total holds only the monsters a
        // script places, so such a room would let a run be stamped Perfect with a monster still alive.
        [TestMethod]
        [DynamicData(nameof(TimeSpaces))]
        public async Task NoTimeSpaceRoomKeepsItsMapsMonsters(string name)
        {
            var script = await LoadAsync(name);

            Assert.IsFalse(script.Definition.Rooms.Any(room => room.KeepsMapMonsters));
        }

        [TestMethod]
        [DataRow((short)519)]
        [DataRow((short)520)]
        [DataRow((short)521)]
        public async Task ASoulstoneQuestsTimeSpaceLoadsUnderTheNameItsChallengeButtonUses(short timeSpaceId)
        {
            var script = await LoadAsync($"timespace-{timeSpaceId}");

            Assert.AreEqual(timeSpaceId, script.Definition.Id);
        }

        private static readonly string[] UntimedTimeSpaces = ["timespace-80", "timespace-81", "timespace-60"];

        [TestMethod]
        [DynamicData(nameof(TimeSpaces))]
        public async Task EveryTriggerOfATimeSpaceScriptRuns(string name)
        {
            var script = await LoadAsync(name);
            var run = new RecordingRun();

            script.OnFirstEnter(run);
            foreach (var room in script.Definition.Rooms)
            {
                script.OnRoomEntered(run, room.Key);
                script.OnRoomCleared(run, room.Key);
                for (var button = 1; button <= 9; button++)
                {
                    script.OnButtonUsed(run, room.Key, button);
                }
            }

            foreach (var (room, vNum) in run.Items.ToList())
            {
                script.OnItemCollected(run, room, vNum);
            }

            foreach (var npc in run.SummonedNpcs.ToList())
            {
                npc.OnDeath?.Invoke(run);
            }

            for (var fallen = 0; fallen < run.Summoned.Count; fallen++)
            {
                run.Fall(script, fallen);
            }

            Assert.AreEqual(!UntimedTimeSpaces.Contains(name), run.Calls.Any(call => call.StartsWith("clock(", StringComparison.Ordinal)));
        }

        [TestMethod]
        public async Task ALeverPulledBackStillCountsForTheDoorItSharesWithTheSideRooms()
        {
            var script = await LoadAsync("timespace-519");
            var run = new RecordingRun();
            script.OnFirstEnter(run);
            run.SwitchedOn[(10, 1)] = 1;
            script.OnButtonUsed(run, 10, 1);

            foreach (var room in new[] { 11, 13 })
            {
                script.OnRoomCleared(run, room);
                run.Cleared.Add(room);
            }

            Assert.IsFalse(run.IsButtonOn(10, 1));
            Assert.IsTrue(run.IsPortalOpen(12, 14));
        }

        [TestMethod]
        [DataRow("timespace-33", 6, 7, "unlock(5->8)")]
        [DataRow("timespace-33", 10, 9, "unlock(8->11)")]
        [DataRow("timespace-35", 6, 5, "unlock(4->7)")]
        public async Task ACrossingOpensOnceBothItsSideRoomsAreCleared(string name, int first, int second, string unlock)
        {
            var script = await LoadAsync(name);
            var run = new RecordingRun();
            script.OnFirstEnter(run);

            script.OnRoomCleared(run, first);
            run.Cleared.Add(first);
            var afterFirst = run.Calls.Contains(unlock);
            script.OnRoomCleared(run, second);

            Assert.IsFalse(afterFirst);
            Assert.IsTrue(run.Calls.Contains(unlock));
        }

        [TestMethod]
        [DataRow("timespace-33")]
        [DataRow("timespace-34")]
        [DataRow("timespace-35")]
        [DataRow("timespace-36")]
        [DataRow("timespace-37")]
        [DataRow("timespace-38")]
        [DataRow("timespace-44")]
        [DataRow("timespace-46")]
        [DataRow("timespace-69")]
        [DataRow("timespace-70")]
        [DataRow("timespace-71")]
        [DataRow("timespace-72")]
        [DataRow("timespace-73")]
        [DataRow("timespace-404")]
        [DataRow("timespace-405")]
        [DataRow("timespace-406")]
        [DataRow("timespace-407")]
        [DataRow("timespace-74")]
        [DataRow("timespace-75")]
        [DataRow("timespace-76")]
        [DataRow("timespace-77")]
        [DataRow("timespace-78")]
        [DataRow("timespace-518")]
        [DataRow("timespace-628")]
        [DataRow("timespace-629")]
        [DataRow("timespace-630")]
        [DataRow("timespace-631")]
        [DataRow("timespace-80")]
        [DataRow("timespace-81")]
        [DataRow("timespace-68")]
        [DataRow("timespace-48")]
        [DataRow("timespace-43")]
        [DataRow("timespace-51")]
        [DataRow("timespace-52")]
        [DataRow("timespace-61")]
        [DataRow("timespace-50")]
        [DataRow("timespace-59")]
        [DataRow("timespace-54")]
        [DataRow("timespace-57")]
        [DataRow("timespace-58")]
        [DataRow("timespace-60")]
        [DataRow("timespace-45")]
        [DataRow("timespace-53")]
        [DataRow("timespace-63")]
        [DataRow("timespace-47")]
        [DataRow("timespace-62")]
        [DataRow("timespace-56")]
        [DataRow("timespace-39")]
        [DataRow("timespace-40")]
        [DataRow("timespace-41")]
        [DataRow("timespace-42")]
        public async Task EnteringTheFirstRoomStartsTheMission(string name)
        {
            var script = await LoadAsync(name);
            var run = new RecordingRun();
            script.OnFirstEnter(run);
            var first = script.Definition.Rooms[0].Key;

            script.OnRoomEntered(run, first);

            Assert.AreEqual("message(MissionStartWhenEnterFirstRoom)", run.Calls[^1]);
            Assert.IsTrue(run.Portals.Any(p => p.From == first && !p.Locked));
        }

        [TestMethod]
        public async Task PickingUpTheArtifactInTheDarkTrapWinsTheTreasureRoom()
        {
            var script = await LoadAsync("timespace-34");
            var run = new RecordingRun();
            script.OnFirstEnter(run);
            const int trap = 16;

            script.OnItemCollected(run, 4, 1001);
            var boxWins = run.Calls.Contains("succeed");
            script.OnItemCollected(run, trap, 1059);

            Assert.IsFalse(boxWins);
            Assert.AreEqual("succeed", run.Calls[^1]);
            CollectionAssert.Contains(run.Items, (trap, (short)1059));
            CollectionAssert.AreEqual(new[] { trap }, run.RandomCellRooms);
            Assert.AreEqual(new InstanceObjective(ObjectiveKind.CollectItem, 1059, 1), script.Definition.Objectives.Single());
        }

        [TestMethod]
        public async Task TheDarkTrapHoldsItsDoorsUntilItsClockRunsOut()
        {
            var script = await LoadAsync("timespace-34");
            var run = new RecordingRun { Players = 1 };
            script.OnFirstEnter(run);
            const int trap = 16;

            script.OnRoomEntered(run, trap);
            script.OnRoomCleared(run, trap);
            var openedOnClearing = run.Unlocked.Any(p => p.From == trap);
            RunTimers(run);

            Assert.IsFalse(openedOnClearing);
            CollectionAssert.IsSubsetOf(new[] { (trap, 11), (trap, 17), (trap, 15) }, run.Unlocked.ToList());
            CollectionAssert.Contains(run.Calls, "message(TIMESPACE_PORTAL_HAS_OPENED)");
        }

        [TestMethod]
        [DataRow(119, true)]
        [DataRow(121, false)]
        public async Task TheMimicRoomGivesItsBonusOnlyWithinItsTwoMinutes(int clearedAfter, bool bonus)
        {
            var script = await LoadAsync("timespace-34");
            var run = new RecordingRun { Players = 1 };
            script.OnFirstEnter(run);
            const int bonusRoom = 9;

            script.OnRoomEntered(run, bonusRoom);
            foreach (var (at, step) in run.Scheduled.Where(s => s.At <= TimeSpan.FromSeconds(clearedAfter)).OrderBy(s => s.At).ToList())
            {
                run.Scheduled.Remove((at, step));
                run.Elapsed = at;
                step(run);
            }

            run.Elapsed = TimeSpan.FromSeconds(clearedAfter);
            script.OnRoomCleared(run, bonusRoom);

            Assert.AreEqual(bonus, run.Calls.Contains("addClock(180s)"));
            Assert.IsTrue(run.Unlocked.Any(p => p.From == bonusRoom));
        }

        [TestMethod]
        public async Task ThePyjamaHuntRoomOpensOnlyItsWayBackAndAddsTwoMinutes()
        {
            var script = await LoadAsync("timespace-518");
            var run = new RecordingRun();
            script.OnFirstEnter(run);
            const int eastWing = 16;
            const int huntRoom = 17;
            const int exitRoom = 18;

            script.OnRoomEntered(run, huntRoom);
            script.OnRoomCleared(run, huntRoom);

            Assert.IsTrue(run.Unlocked.Contains((huntRoom, eastWing)));
            Assert.IsFalse(run.Unlocked.Contains((huntRoom, exitRoom)));
            CollectionAssert.AreEqual(
                new[] { $"unlock({huntRoom}->{eastWing})", "addClock(120s)", "message(QuickMissionComplete)" },
                run.Calls.TakeLast(3).ToList());
        }

        [TestMethod]
        public async Task ThePyjamaExitIsOpenFromTheStart()
        {
            var script = await LoadAsync("timespace-518");
            var run = new RecordingRun();
            script.OnFirstEnter(run);

            Assert.AreEqual((18, false), run.Exits.Single());
            Assert.IsEmpty(script.Definition.Objectives);
        }

        [TestMethod]
        public async Task ThePyjamaTimeSpacePaysSixtyGoldAKillAndFiftyReputation()
        {
            var script = await LoadAsync("timespace-518");

            Assert.AreEqual(4620, script.Definition.GoldFor(77));
            Assert.AreEqual(2400, script.Definition.GoldFor(40));
            Assert.AreEqual(50, script.Definition.Reputation);
            Assert.AreEqual(25, script.Definition.LevelMinimum);
        }

        // A hidden time-space pays half as much again as an ordinary one of its level.
        [TestMethod]
        [DataRow("timespace-01", 50)]
        [DataRow("timespace-05", 140)]
        [DataRow("timespace-08", 170)]
        [DataRow("timespace-09", 270)]
        [DataRow("timespace-23", 495)]
        public async Task ATimeSpacePaysReputationByItsLevel(string name, int reputation) =>
            Assert.AreEqual(reputation, (await LoadAsync(name)).Definition.Reputation);

        [TestMethod]
        public async Task TheKovoltsFightBesideThePlayer()
        {
            var script = await LoadAsync("timespace-36");
            var run = new RecordingRun();

            script.OnFirstEnter(run);

            Assert.IsTrue(run.SummonedNpcs.Where(n => n.VNum is 116 or 122 or 329).All(n => n.IsAlly));
            Assert.IsFalse(run.SummonedNpcs.Where(n => n.VNum == 319).Any(n => n.IsAlly));
        }

        [TestMethod]
        [DataRow("timespace-08", (short)320)]
        [DataRow("timespace-10", (short)317)]
        [DataRow("timespace-12", (short)337)]
        [DataRow("timespace-13", (short)317)]
        [DataRow("timespace-14", (short)332)]
        public async Task ATimeSpaceThatProtectsAnNpcNamesTheOneTheMonstersGoFor(string name, short vnum)
        {
            var script = await LoadAsync(name);
            var run = new RecordingRun();

            script.OnFirstEnter(run);
            foreach (var room in script.Definition.Rooms)
            {
                script.OnRoomEntered(run, room.Key);
            }

            Assert.IsTrue(script.Definition.ProtectsNpc);
            Assert.AreEqual(vnum, run.SummonedNpcs.Where(n => n.IsProtected).Select(n => n.VNum).Distinct().Single());
            Assert.AreEqual(1, run.SummonedNpcs.Count(n => n.IsProtected));
        }

        // Their windows ask to protect an NPC, but neither their talks nor a trace tells which of several it is.
        private static readonly string[] ProtectedNpcUnknown = ["timespace-33", "timespace-75", "timespace-77", "timespace-78"];

        [TestMethod]
        [DynamicData(nameof(TimeSpaces))]
        public async Task AMissionThatAsksToProtectAnNpcIsLostByItsFall(string name)
        {
            var script = await LoadAsync(name);
            var run = new RecordingRun();

            script.OnFirstEnter(run);
            foreach (var room in script.Definition.Rooms)
            {
                script.OnRoomEntered(run, room.Key);
            }

            foreach (var (room, dialog) in run.Dialogs.ToList())
            {
                script.OnDialogClosed(run, room, dialog);
            }

            Assert.AreEqual(script.Definition.ProtectsNpc && !ProtectedNpcUnknown.Contains(name),
                run.SummonedNpcs.Any(n => n.IsProtected));
        }

        [TestMethod]
        public async Task AFallenKovoltBringsAKenkoRaider()
        {
            var script = await LoadAsync("timespace-36");
            var run = new RecordingRun();
            script.OnFirstEnter(run);

            run.SummonedNpcs.Select(n => n.OnDeath).OfType<Action<IInstanceRun>>().Single()(run);

            Assert.AreEqual("summon(7,152)", run.Calls[^1]);
        }

        [TestMethod]
        [DataRow(12, 13, 5)]
        [DataRow(14, 15, 6)]
        public async Task AHoldoutTakesItsLeftoverMonstersAwayWhenItsClockEnds(int holdout, int next, int perWave)
        {
            var script = await LoadAsync("timespace-44");
            var run = new RecordingRun { Players = 1 };
            script.OnFirstEnter(run);

            script.OnRoomEntered(run, holdout);
            RunTimers(run);

            var wave = $"summon({holdout},{string.Join(",", Enumerable.Repeat(154, perWave))})";
            Assert.AreEqual(4, run.Calls.Count(c => c == wave));
            var unlock = run.Calls.IndexOf($"unlock({holdout}->{next})");
            Assert.IsTrue(unlock >= 0 && run.Calls.IndexOf($"dismiss({holdout})") > unlock);
        }

        [TestMethod]
        public async Task TheHeartSendsSpearmenThreeTimesAndRaidersUntilItsClockEnds()
        {
            var script = await LoadAsync("timespace-44");
            var run = new RecordingRun { Players = 1 };
            script.OnFirstEnter(run);
            const int heart = 16;

            script.OnRoomEntered(run, heart);
            script.OnDialogClosed(run, heart, 6173);
            RunTimers(run);

            Assert.AreEqual(3, run.Calls.Count(c => c == $"summon({heart},154,154,154,154)"));
            Assert.AreEqual(4, run.Calls.Count(c => c == $"summon({heart},155,155)"));
            Assert.IsTrue(run.UnlockedExits.Contains(heart));
            CollectionAssert.AreEqual(new[] { $"dismiss({heart})", $"stopRoomClock({heart})" }, run.Calls.TakeLast(2).ToList());
        }

        [TestMethod]
        [DataRow("timespace-404", 57, 11856)]
        [DataRow("timespace-405", 72, 14976)]
        [DataRow("timespace-406", 90, 18720)]
        [DataRow("timespace-407", 74, 15392)]
        public async Task TheDarkAvengerTimeSpacesPayTheirCapturedGoldAndReputation(string name, int kills, int gold)
        {
            var script = await LoadAsync(name);

            Assert.AreEqual(gold, script.Definition.GoldFor(kills));
            Assert.AreEqual(1950, script.Definition.Reputation);
            Assert.AreEqual(65, script.Definition.LevelMinimum);
        }

        [TestMethod]
        [DataRow("timespace-404", 7324)]
        [DataRow("timespace-405", 7329)]
        [DataRow("timespace-406", 7334)]
        [DataRow("timespace-407", 7338)]
        public async Task TheDarkAvengerExitsWinOnlyOnceTheirLastTalkIsClosed(string name, int dialog)
        {
            var script = await LoadAsync(name);
            var run = new RecordingRun();
            script.OnFirstEnter(run);
            var exitRoom = script.Definition.Rooms[^1].Key;

            script.OnExitReached(run, exitRoom);
            var wonAtOnce = run.Calls.Contains("succeed");
            script.OnDialogClosed(run, exitRoom, dialog);

            Assert.IsFalse(wonAtOnce);
            CollectionAssert.Contains(run.Calls, "message(PleaseWait)");
            CollectionAssert.Contains(run.Calls, $"dialog({exitRoom},{dialog})");
            Assert.AreEqual("succeed", run.Calls[^1]);
        }

        [TestMethod]
        public async Task TheHermitsFirstHoldoutSendsSixWavesThenLetsThePartyThrough()
        {
            var script = await LoadAsync("timespace-405");
            var run = new RecordingRun { Players = 1 };
            script.OnFirstEnter(run);
            const int holdout = 2;
            var before = run.Summoned.Count;

            script.OnRoomEntered(run, holdout);
            RunTimers(run);

            Assert.AreEqual(6, run.Calls.Count(c => c == "message(EnemiesReinforcements)"));
            Assert.AreEqual(16, run.Summoned.Count - before);
            CollectionAssert.IsSubsetOf(new[] { (holdout, 1), (holdout, 3) }, run.Unlocked.ToList());
            Assert.IsTrue(run.Calls.IndexOf($"dismiss({holdout})") > run.Calls.IndexOf($"unlock({holdout}->3)"));
        }

        [TestMethod]
        public async Task AGateOfEchekaruelBringsFollowersOnItsThirdAndFifthKills()
        {
            var script = await LoadAsync("timespace-407");
            var run = new RecordingRun();
            script.OnFirstEnter(run);
            const int gate = 3;
            var waves = new List<int>();

            for (var kill = 1; kill <= 13; kill++)
            {
                var before = run.Summoned.Count;
                run.Kills[gate] = kill;
                script.OnMonsterKilled(run, gate, 520);
                if (run.Summoned.Count > before)
                {
                    waves.Add(kill);
                }
            }

            CollectionAssert.AreEqual(new[] { 3, 5 }, waves);
            CollectionAssert.Contains(run.Calls, $"summon({gate},520,477,520,477)");
        }

        private static void RunTimers(RecordingRun run)
        {
            while (run.Scheduled.Count > 0)
            {
                var next = run.Scheduled.OrderBy(s => s.At).First();
                run.Scheduled.Remove(next);
                run.Elapsed = next.At;
                next.Step(run);
            }
        }

        // The run announces a time-space's doors itself, so a script that says it too shows the line twice.
        [TestMethod]
        [DynamicData(nameof(TimeSpaces))]
        public async Task NoTimeSpaceAnnouncesItsOwnDoors(string name)
        {
            var text = await File.ReadAllTextAsync(Path.Combine(Folder, $"{name}.csx"));

            Assert.IsFalse(text.Contains(".OpenDoor(", StringComparison.Ordinal)
                || text.Contains("(Game18NConstString.ADoorHasOpened)", StringComparison.Ordinal));
        }

        [TestMethod]
        [DynamicData(nameof(TimeSpaces))]
        public async Task ReachingTheExitWinsTheTimeSpace(string name)
        {
            var script = await LoadAsync(name);
            var run = new RecordingRun();

            script.OnFirstEnter(run);
            var exitRoom = script.Definition.Rooms[^1].Key;
            script.OnExitReached(run, exitRoom);
            foreach (var (room, dialog) in run.Dialogs.Where(d => d.Room == exitRoom).ToList())
            {
                script.OnDialogClosed(run, room, dialog);
            }

            Assert.AreEqual("succeed", run.Calls[^1]);
        }

        [TestMethod]
        [DynamicData(nameof(TimeSpaces))]
        public async Task TheWayOutCanBeReachedFromTheFirstRoom(string name)
        {
            var script = await LoadAsync(name);
            var run = new RecordingRun();
            script.OnFirstEnter(run);
            var portals = run.Portals.ToList();
            var exits = run.Exits.ToList();

            var reached = new HashSet<int> { script.Definition.Rooms[0].Key };
            var triggered = new HashSet<int>();
            var won = false;
            while (reached.Except(triggered).Select(r => (int?)r).FirstOrDefault() is { } room)
            {
                triggered.Add(room);
                var before = run.Calls.Count;
                var summoned = run.Summoned.Count;
                var dialogs = run.Dialogs.Count;
                script.OnRoomEntered(run, room);
                foreach (var (_, dialog) in run.Dialogs.Skip(dialogs).Where(d => d.Room == room).ToList())
                {
                    script.OnDialogClosed(run, room, dialog);
                }

                var dialogsBeforeClear = run.Dialogs.Count;
                script.OnRoomCleared(run, room);
                run.Cleared.Add(room);
                foreach (var (_, dialog) in run.Dialogs.Skip(dialogsBeforeClear).Where(d => d.Room == room).ToList())
                {
                    script.OnDialogClosed(run, room, dialog);
                }

                foreach (var (_, button) in run.Buttons.Where(b => b.Room == room).ToList())
                {
                    run.Used.Add((room, button));
                    script.OnButtonUsed(run, room, button);
                }

                foreach (var (_, vNum) in run.Items.Where(i => i.Room == room).ToList())
                {
                    script.OnItemCollected(run, room, vNum);
                }

                for (var step = 0; step < run.Scheduled.Count; step++)
                {
                    run.Scheduled[step].Step(run);
                }

                run.Scheduled.Clear();
                for (var fallen = summoned; fallen < run.Summoned.Count; fallen++)
                {
                    run.Fall(script, fallen);
                }

                won |= run.Calls.Skip(before).Contains("succeed");
                foreach (var (from, to, _) in portals.Where(p => !p.Locked || run.Unlocked.Contains((p.From, p.To))))
                {
                    if (reached.Contains(from))
                    {
                        reached.Add(to);
                    }
                }
            }

            won |= exits.Any(e => reached.Contains(e.Room) && (!e.Locked || run.UnlockedExits.Contains(e.Room)));
            Assert.IsTrue(won, $"{name}: no open exit and no win from rooms {string.Join(",", reached)}");
        }
    }
}
