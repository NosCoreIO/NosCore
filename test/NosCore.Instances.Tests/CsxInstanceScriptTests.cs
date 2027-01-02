//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.I18N;
using NosCore.Instances.Abstractions;
using NosCore.Instances.Scripting;
using NosCore.Packets.Enumerations;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Instances.Tests
{
    // A script is only as good as what it can be held to. This drives the shipped file
    // against a recording run, so instance content is testable the way the rest is.
    public class RecordingRun : IInstanceRun
    {
        public List<string> Calls { get; } = [];

        public TimeSpan Elapsed { get; set; }

        public List<(TimeSpan At, Action<IInstanceRun> Step)> Scheduled { get; } = [];

        public int Alive { get; set; }

        public void At(TimeSpan elapsed, Action<IInstanceRun> step) => Scheduled.Add((elapsed, step));

        public void SummonWave(int room, byte wave) => Calls.Add($"wave({room},{wave})");

        public void DropWave(int room, byte wave) => Calls.Add($"drop({room},{wave})");

        public void Throw(int room, Spot around, int spread, params ItemPile[] piles) => Calls.Add($"throw({room},{piles.Length})");

        public int MonstersAlive(int room) => Alive;

        public HashSet<int> Cleared { get; } = [];

        public bool WasCleared(int room) => Cleared.Contains(room);

        public int Players { get; set; }

        public bool Decided { get; set; }

        public int PlayersIn(int room) => Players;

        public Dictionary<int, int> Kills { get; } = [];

        public int KillsIn(int room) => Kills.GetValueOrDefault(room);

        public bool OneSideStanding(int room) => Decided;

        public void SetPvp(int room, bool isPvp) => Calls.Add($"pvp({room},{isPvp})");

        public List<MonsterSpawn> Summoned { get; } = [];

        private readonly List<int> _summonedIn = [];

        // The monster falls the way a run reports it: the room's count goes up, then its own step runs.
        public void Fall(IInstanceScript script, int summoned)
        {
            var room = _summonedIn[summoned];
            Kills[room] = Kills.GetValueOrDefault(room) + 1;
            script.OnMonsterKilled(this, room, Summoned[summoned].VNum);
            Summoned[summoned].OnDeath?.Invoke(this);
        }

        public void Summon(int room, params MonsterSpawn[] monsters)
        {
            _summonedIn.AddRange(monsters.Select(_ => room));
            Summoned.AddRange(monsters);
            Calls.Add($"summon({room},{string.Join(",", monsters.Select(m => m.VNum))})");
        }

        public void Hunt(int room, short vNum) => Calls.Add($"hunt({room},{vNum})");

        public void Dismiss(int room, short vNum) => Calls.Add($"dismiss({room},{vNum})");

        public void Dismiss(int room) => Calls.Add($"dismiss({room})");

        public void EscortNpcs(int room, short vNum) => Calls.Add($"escort({room},{vNum})");

        public void SetRates(int room, int experience, int drops) => Calls.Add($"rates({room},{experience},{drops})");

        public List<(int From, int To, bool Locked)> Portals { get; } = [];

        public HashSet<(int From, int To)> Unlocked { get; } = [];

        public List<(int Room, bool Locked)> Exits { get; } = [];

        public HashSet<int> UnlockedExits { get; } = [];

        public void SpawnPortal(int fromRoom, Spot at, int toRoom, Spot arrival, bool locked = true)
        {
            Portals.Add((fromRoom, toRoom, locked));
            Calls.Add($"portal({fromRoom}->{toRoom},{(locked ? "locked" : "open")})");
        }

        public void SpawnTeamPortal(int room, Spot at, Spot arrival) =>
            Calls.Add($"teamPortal({room},{at.X},{at.Y}->{arrival.X},{arrival.Y})");

        public void UnlockPortal(int fromRoom, int toRoom)
        {
            Unlocked.Add((fromRoom, toRoom));
            Relocked.Remove((fromRoom, toRoom));
            Calls.Add($"unlock({fromRoom}->{toRoom})");
        }

        public HashSet<(int From, int To)> Relocked { get; } = [];

        public void LockPortal(int fromRoom, int toRoom)
        {
            Unlocked.Remove((fromRoom, toRoom));
            Relocked.Add((fromRoom, toRoom));
            Calls.Add($"lock({fromRoom}->{toRoom})");
        }

        public void SpawnExit(int room, Spot at, bool locked = true)
        {
            Exits.Add((room, locked));
            Calls.Add($"exit({room},{(locked ? "locked" : "open")})");
        }

        public void SpawnWayOut(int room, Spot at) => Calls.Add($"wayout({room},{at.X},{at.Y})");

        public void UnlockExit(int room)
        {
            UnlockedExits.Add(room);
            Calls.Add($"unlockExit({room})");
        }

        public List<NpcSpawn> SummonedNpcs { get; } = [];

        public void SummonNpcs(int room, params NpcSpawn[] npcs)
        {
            SummonedNpcs.AddRange(npcs);
            Calls.Add($"npcs({room},{string.Join(",", npcs.Select(m => m.VNum))})");
        }

        public void AddClockTime(TimeSpan extra) => Calls.Add($"addClock({extra.TotalSeconds}s)");

        private readonly Dictionary<int, RoomClock> _roomClocks = [];
        private int _roomClockStarts;

        public void StartRoomClock(int room, TimeSpan length)
        {
            _roomClocks[room] = new RoomClock(++_roomClockStarts, Elapsed + length);
            Calls.Add($"roomClock({room},{length.TotalSeconds}s)");
        }

        public void StopRoomClock(int room)
        {
            _roomClocks.Remove(room);
            Calls.Add($"stopRoomClock({room})");
        }

        public RoomClock? RoomClockOf(int room) => _roomClocks.TryGetValue(room, out var clock) ? clock : null;

        public List<(int Room, int Dialog)> Dialogs { get; } = [];

        public void Dialog(int room, int dialog, bool standStill = false)
        {
            Dialogs.Add((room, dialog));
            Calls.Add($"dialog({room},{dialog})");
        }

        public void SetMonsterLocker(int room, short count) => Calls.Add($"monsterLocker({room},{count})");

        public void SetMonsterLocker(int room, short count, short countedVNum) =>
            Calls.Add($"monsterLocker({room},{count},{countedVNum})");

        public void CountNpcFalls(int room) => Calls.Add($"countNpcFalls({room})");

        public void SetTargetLocker(int room, short count) => Calls.Add($"targetLocker({room},{count})");

        public int LockerLeft { get; set; }

        int IInstanceRun.LockerLeft(int room) => LockerLeft;

        public int ClockScale { get; set; } = 1;

        private short _randomCells;

        public List<int> RandomCellRooms { get; } = [];

        public Spot RandomCell(int room)
        {
            RandomCellRooms.Add(room);
            return new(10, (short)(5 + _randomCells++));
        }

        private int _cellsAround;

        // Walks the cells of the square's east edge, so each one stays within the radius.
        public Spot RandomCell(int room, Spot around, short radius) =>
            new((short)(around.X + radius), (short)(around.Y - radius + _cellsAround++ % (2 * radius + 1)));

        public HashSet<int> ButtonsOn { get; } = [];

        public HashSet<(int Room, int Button)> Used { get; } = [];

        public bool IsButtonOn(int room, int button) => ButtonsOn.Contains(button) || Used.Contains((room, button));

        public Dictionary<(int Room, int Button), int> SwitchedOn { get; } = [];

        public int TimesSwitchedOn(int room, int button) =>
            SwitchedOn.TryGetValue((room, button), out var times) ? times : IsButtonOn(room, button) ? 1 : 0;

        public bool IsPortalOpen(int fromRoom, int toRoom) =>
            !Relocked.Contains((fromRoom, toRoom))
            && (Unlocked.Contains((fromRoom, toRoom)) || Portals.Any(p => p.From == fromRoom && p.To == toRoom && !p.Locked));

        public List<(int Room, int Button)> Buttons { get; } = [];

        public List<(int Room, int Button)> Decoys { get; } = [];

        public void PlaceButton(int room, int button, Spot at, short offVNum, short onVNum, bool toggles = false, ButtonKind kind = ButtonKind.Lever)
        {
            Buttons.Add((room, button));
            if (kind == ButtonKind.Decoy)
            {
                Decoys.Add((room, button));
            }

            Calls.Add($"button({room},{button},{at.X},{at.Y},{offVNum},{onVNum},{toggles})");
        }

        public void RemoveButton(int room, int button) => Calls.Add($"removebutton({room},{button})");

        public void PlaceNpc(int room, short vNum, Spot at) => Calls.Add($"npc({room},{vNum},{at.X},{at.Y})");

        public List<(int Room, short VNum)> Items { get; } = [];

        public void PlaceItem(int room, short vNum, Spot at)
        {
            Items.Add((room, vNum));
            Calls.Add($"item({room},{vNum},{at.X},{at.Y})");
        }

        public void Teleport(int room, Spot from, short radius, Spot to) =>
            Calls.Add($"teleport({room},{from.X},{from.Y},{radius}->{to.X},{to.Y})");

        public void TeleportRandomPlayers(int room, short count, Spot to, Game18NConstString? says = null) =>
            Calls.Add(says is { } line
                ? $"teleportRandom({room},{count}->{to.X},{to.Y},{line})"
                : $"teleportRandom({room},{count}->{to.X},{to.Y})");

        public void BringEveryone(int fromRoom, int toRoom, Spot to) => Calls.Add($"bringEveryone({fromRoom}->{toRoom},{to.X},{to.Y})");

        public void Say(int room, short vNum, Game18NConstString line) => Calls.Add($"say({room},{vNum},{line})");

        public void Cast(int room, short vNum, short skill) => Calls.Add($"cast({room},{vNum},{skill})");

        public void Leap(int room, short vNum, short skill) => Calls.Add($"leap({room},{vNum},{skill})");

        public void MarkLanding(int room, short vNum, short effect) => Calls.Add($"mark({room},{vNum},{effect})");

        public void Land(int room, short vNum) => Calls.Add($"land({room},{vNum})");

        public Dictionary<short, Spot> Positions { get; } = [];

        public Spot? WhereIs(int room, short vNum) => Positions.TryGetValue(vNum, out var at) ? at : null;

        public Spot? PlayerCell { get; set; }

        public Spot? RandomPlayerCell(int room) => PlayerCell;

        public List<ItemPile> Thrown { get; } = [];

        public void ThrowWhereFell(int room, short vNum, int spread, params ItemPile[] piles)
        {
            Thrown.AddRange(piles);
            Calls.Add($"throwWhereFell({room},{vNum})");
        }

        public List<(double Seconds, Action<IInstanceRun> Step)> AfterTheWin { get; } = [];

        public void AfterWin(TimeSpan delay, Action<IInstanceRun> step) => AfterTheWin.Add((delay.TotalSeconds, step));

        public void StartClock(TimeSpan limit) => Calls.Add($"clock({limit.TotalMinutes}m)");

        public void ShowCountdown(int room, TimeSpan length) => Calls.Add($"countdown({room},{length.TotalSeconds}s)");

        public Queue<bool> Fighters { get; } = new();

        public int Standing { get; set; } = 2;

        public bool CallFighters(int room)
        {
            var called = Fighters.Count > 0 && Fighters.Dequeue();
            Calls.Add($"call({room},{called})");
            return called;
        }

        public void OpenBout(int room) => Calls.Add($"open({room})");

        public int FightersStanding(int room) => Standing;

        public void EndBout(int room) => Calls.Add($"endBout({room})");

        public void Message(Game18NConstString message) => Calls.Add($"message({message})");

        public void Message(Game18NConstString message, long value) => Calls.Add($"message({message},{value})");

        public void Message(LanguageKey message, params object[] arguments) =>
            Calls.Add($"message({message}{string.Concat(arguments.Select(a => $",{a}"))})");

        public void Message(int room, Game18NConstString message) => Calls.Add($"message({room},{message})");

        public void Announce(int room, Game18NConstString message) => Calls.Add($"announce({room},{message})");

        public void Message(int room, LanguageKey message, params object[] arguments) =>
            Calls.Add($"message({room},{message}{string.Concat(arguments.Select(a => $",{a}"))})");

        public void Objective(int room, LanguageKey objective) => Calls.Add($"objective({room},{objective})");

        public void Objective(int room) => Calls.Add($"objective({room})");

        public void CompleteKillAll() => Calls.Add("killedAll");

        public void Succeed() => Calls.Add("succeed");

        public void Fail() => Calls.Add("fail");
        public void Fail(Game18NConstString reason) => Calls.Add($"fail({reason})");
    }

    [TestClass]
    public class CsxInstanceScriptTests
    {
        private static CsxInstanceScriptLoader Loader() =>
            new(Path.Combine(AppContext.BaseDirectory, "instances"));

        private static async Task<IInstanceScript> LoadAsync(string name) =>
            await Loader().LoadAsync(name) ?? throw new AssertFailedException($"{name}.csx did not load.");

        // Runs the step scheduled last and returns the monsters it brought in.
        private static MonsterSpawn[] NextWave(RecordingRun run)
        {
            var before = run.Summoned.Count;
            var (at, step) = run.Scheduled.Last();
            run.Elapsed = at;
            step(run);
            return run.Summoned.Skip(before).ToArray();
        }

        [TestMethod]
        public async Task AScriptThatDoesNotExistLoadsAsNothing()
        {
            Assert.IsNull(await Loader().LoadAsync("no-such-script"));
        }

        [TestMethod]
        public async Task CompilingAScriptDoesNotKeepTheCallerAsync()
        {
            var loading = Loader().LoadAsync("timespace-sample");

            Assert.IsFalse(loading.IsCompleted);
            Assert.IsNotNull(await loading);
        }

        [TestMethod]
        public async Task TheScriptDescribesItsRooms()
        {
            var script = await LoadAsync("timespace-sample");

            Assert.AreEqual(2, script.Definition.Rooms.Count);
            Assert.AreEqual(20, script.Definition.StartX);
            Assert.AreEqual(33, script.Definition.StartY);
        }

        [TestMethod]
        public async Task EnteringOpensTheFirstRoom()
        {
            var script = await LoadAsync("timespace-sample");
            var run = new RecordingRun();

            script.OnFirstEnter(run);

            CollectionAssert.AreEqual(new[]
            {
                "clock(10m)",
                "message(EliminateAllMonsters)",
                "summon(1,58,58,59)",
                "monsterLocker(1,3)",
                "portal(1->2,locked)"
            }, run.Calls);
        }

        [TestMethod]
        public async Task ClearingTheFirstRoomOpensTheWay()
        {
            var script = await LoadAsync("timespace-sample");
            var run = new RecordingRun();

            script.OnRoomCleared(run, 1);

            CollectionAssert.AreEqual(new[] { "unlock(1->2)", "summon(2,60)", "monsterLocker(2,1)" }, run.Calls);
        }

        [TestMethod]
        public async Task ClearingTheLastRoomEndsTheInstance()
        {
            var script = await LoadAsync("timespace-sample");
            var run = new RecordingRun();

            script.OnRoomCleared(run, 2);

            CollectionAssert.AreEqual(new[] { "message(TimeSpaceCompleted,1)", "succeed" }, run.Calls);
        }

        [TestMethod]
        public async Task TheClockRunningOutIsLeftToEndTheRunAsATimeout()
        {
            var script = await LoadAsync("timespace-sample");
            var run = new RecordingRun();

            script.OnTimeout(run);

            CollectionAssert.AreEqual(Array.Empty<string>(), run.Calls);
        }

        [TestMethod]
        public async Task InstantCombatRunsItsFifteenMinutesFromTheFirstWave()
        {
            var script = await LoadAsync("instant-combat");
            var run = new RecordingRun { Players = 3 };

            script.OnFirstEnter(run);
            var timeline = new List<string>();
            foreach (var (at, step) in run.Scheduled.OrderBy(s => s.At))
            {
                var before = run.Calls.Count;
                step(run);
                timeline.AddRange(run.Calls.Skip(before).Select(call => $"{at.TotalSeconds} {call}"));
            }

            CollectionAssert.AreEqual(new[]
            {
                "14 message(MonstersAreApproaching)",
                "21 message(MonstersAreApproaching)",
                "24 message(MonsterHaveAppeared)",
                "24 wave(1,0)",
                "144 message(MonsterWillAppearsInSeconds,40)",
                "154 drop(1,0)",
                "169 message(MonstersAreApproaching)",
                "184 wave(1,1)",
                "204 message(BattleEndInMinutes,12)",
                "294 message(MonsterWillAppearsInSeconds,40)",
                "304 drop(1,1)",
                "319 message(MonstersAreApproaching)",
                "324 message(BattleEndInMinutes,10)",
                "334 wave(1,2)",
                "444 message(MonsterWillAppearsInSeconds,40)",
                "454 drop(1,2)",
                "469 message(MonstersAreApproaching)",
                "484 wave(1,3)",
                "594 message(MonsterWillAppearsInSeconds,40)",
                "604 drop(1,3)",
                "619 message(MonstersAreApproaching)",
                "624 message(BattleEndInMinutes,5)",
                "634 wave(1,4)",
                "684 message(BattleEndInMinutes,4)",
                "744 message(BattleEndInMinutes,3)",
                "804 message(BattleEndInMinutes,2)",
                "864 message(BattleEndInMinutes,1)",
                "894 message(InstantCombatThirtySecondsRemaining)",
                "924 fail",
            }, timeline);
        }

        [TestMethod]
        [DataRow(2, "fail(NotEnoughPlayerToPlay)")]
        [DataRow(3, "")]
        public async Task AnInstantCombatIsCalledOffAfterNineSecondsWithTooFewPlayers(int players, string expected)
        {
            var script = await LoadAsync("instant-combat");
            var run = new RecordingRun { Players = players };

            script.OnFirstEnter(run);
            foreach (var (_, step) in run.Scheduled.Where(s => s.At == TimeSpan.FromSeconds(9)).ToList())
            {
                step(run);
            }

            Assert.AreEqual(expected, string.Join(" ", run.Calls));
        }

        [TestMethod]
        public async Task InstantCombatIsWonOnceTheLastWaveIsOutAndEveryMonsterIsDead()
        {
            var script = await LoadAsync("instant-combat");
            var run = new RecordingRun { Elapsed = TimeSpan.FromSeconds(633) };

            script.OnMonsterKilled(run, 1, 333);
            Assert.AreEqual(0, run.Calls.Count);

            run.Elapsed = TimeSpan.FromSeconds(634);
            run.Alive = 1;
            script.OnMonsterKilled(run, 1, 333);
            Assert.AreEqual(0, run.Calls.Count);

            run.Alive = 0;
            script.OnMonsterKilled(run, 1, 333);
            CollectionAssert.AreEqual(new[]
            {
                "succeed",
                "wayout(1,47,33)",
                "message(InstantCombatSuccess)"
            }, run.Calls);
        }

        [TestMethod]
        public async Task AnIcebreakerWithOnePlayerIsWonAtOnce()
        {
            var script = await LoadAsync("ice-breaker");
            var run = new RecordingRun { Players = 1 };

            script.OnFirstEnter(run);

            CollectionAssert.AreEqual(new[] { "succeed" }, run.Calls);
            Assert.AreEqual(0, run.Scheduled.Count);
        }

        [TestMethod]
        public async Task AnIcebreakerOpensPvpAfterItsWarningsAndEndsAfterTenMinutes()
        {
            var script = await LoadAsync("ice-breaker");
            var run = new RecordingRun { Players = 2 };

            script.OnFirstEnter(run);
            foreach (var (_, step) in run.Scheduled.OrderBy(s => s.At).ToList())
            {
                step(run);
            }

            CollectionAssert.AreEqual(new[] { 0d, 6, 13, 14, 584, 614 },
                run.Scheduled.Take(6).Select(s => s.At.TotalSeconds).OrderBy(s => s).ToArray());
            CollectionAssert.AreEqual(new[]
            {
                "message(PvpWillBeAvailable)",
                "message(PvpWillBeAvailable)",
                "message(PvpWillBeAvailable)",
                "message(BeginAttack)",
                "pvp(1,True)",
                "message(IcebreakerWillEndInThirtySeconds)",
                "message(IcebreakerTimeElapsed)",
                "fail"
            }, run.Calls);
        }

        [TestMethod]
        public async Task AnIcebreakerIsWonOnceOneSideIsLeftStanding()
        {
            var script = await LoadAsync("ice-breaker");
            var run = new RecordingRun { Players = 2, Elapsed = TimeSpan.FromSeconds(14) };
            script.OnFirstEnter(run);
            var beginAttack = run.Scheduled.Single(s => s.At == TimeSpan.FromSeconds(14)).Step;

            beginAttack(run);
            var check = run.Scheduled.Single(s => s.At == TimeSpan.FromSeconds(15)).Step;
            Assert.IsFalse(run.Calls.Contains("succeed"));

            run.Decided = true;
            check(run);
            Assert.AreEqual("succeed", run.Calls[^1]);
        }

        [TestMethod]
        public async Task ARainbowBattlePlacesItsCrystalsAndEndsAfterSevenMinutes()
        {
            var script = await LoadAsync("rainbow-battle");
            var run = new RecordingRun { Players = 10 };

            script.OnFirstEnter(run);
            Assert.AreEqual(7, run.Calls.Count(c => c.StartsWith("npc(", StringComparison.Ordinal)));
            Assert.AreEqual("npc(1,922,59,40)", run.Calls[0]);
            CollectionAssert.AreEqual(new[] { "countdown(1,420s)", "message(BattleStarted)" }, run.Calls.Skip(7).ToArray());
            CollectionAssert.AreEqual(new[] { 390d, 420 }, run.Scheduled.Select(s => s.At.TotalSeconds).OrderBy(s => s).ToArray());

            while (run.Scheduled.Count > 0)
            {
                RunNextStep(run);
            }

            CollectionAssert.AreEqual(new[] { "message(TheBattleEndsShortly,30)", "succeed" }, run.Calls.Skip(9).ToArray());
            Assert.AreEqual(2, script.Definition.Bases.Count);
            Assert.AreEqual(10, script.Definition.TeamSizeMinimum);
            Assert.AreEqual(30, script.Definition.TeamSizeMaximum);
        }

        [TestMethod]
        public async Task ASheepFarmOpensAfterFortySecondsAndRanksFiveMinutesLater()
        {
            var script = await LoadAsync("sheep-farm");
            var run = new RecordingRun();

            script.OnFirstEnter(run);
            CollectionAssert.AreEqual(new[] { "countdown(1,40s)" }, run.Calls.ToArray());
            CollectionAssert.AreEqual(new[] { 7d, 14, 21, 28, 35, 44, 49 },
                run.Scheduled.Select(s => s.At.TotalSeconds).OrderBy(s => s).Take(7).ToArray());
            Assert.AreEqual(340, run.Scheduled.Max(s => s.At.TotalSeconds));

            while (run.Scheduled.Count > 0)
            {
                RunNextStep(run);
            }

            Assert.AreEqual("succeed", run.Calls[^1]);
            Assert.AreEqual(8 + 60 * 4, run.Summoned.Count);
            Assert.IsTrue(run.Summoned.All(sheep => sheep is
                { VNum: 9, IsHostile: false, IsTarget: false, Direction: 2, Effect: SpawnEffectType.NoEffect }));
            Assert.AreEqual(2009, script.Definition.Rooms.Single().VNum);
        }

        [TestMethod]
        public async Task ABushiKingDefenceWaitsThirtyFiveSecondsAndEndsFiveMinutesLater()
        {
            var script = await LoadAsync("bushi-king-defence");
            var run = new RecordingRun();

            script.OnFirstEnter(run);
            CollectionAssert.AreEqual(new[] { "countdown(1,35s)" }, run.Calls.ToArray());
            CollectionAssert.AreEqual(new[] { 335d }, run.Scheduled.Select(s => s.At.TotalSeconds).ToArray());

            RunNextStep(run);

            Assert.AreEqual("succeed", run.Calls[^1]);
            Assert.AreEqual(0, run.Summoned.Count);
            Assert.AreEqual(9307, script.Definition.Rooms.Single().VNum);
        }

        [TestMethod]
        public async Task ADodgeMeteorWaitsThirtyFiveSecondsAndLeavesItsEndToTheWorld()
        {
            var script = await LoadAsync("dodge-meteor");
            var run = new RecordingRun();

            script.OnFirstEnter(run);

            CollectionAssert.AreEqual(new[] { "countdown(1,35s)" }, run.Calls.ToArray());
            Assert.AreEqual(0, run.Scheduled.Count);
            Assert.AreEqual(0, run.Summoned.Count);
            Assert.AreEqual(2004, script.Definition.Rooms.Single().VNum);
        }

        [TestMethod]
        [DataRow(10, 8 + 60 * 4)]
        [DataRow(11, 8 + 60 * 8)]
        public async Task ASheepFarmOfMoreThanTenPlayersGetsTwiceTheFlocks(int players, int sheep)
        {
            var script = await LoadAsync("sheep-farm");
            var run = new RecordingRun { Players = players };

            script.OnFirstEnter(run);
            while (run.Scheduled.Count > 0)
            {
                RunNextStep(run);
            }

            Assert.AreEqual(sheep, run.Summoned.Count);
        }

        [TestMethod]
        public async Task ALandOfDeathAdmitsLevelFiftyFiveAtItsEntrance()
        {
            var script = await LoadAsync("land-of-death");

            Assert.AreEqual(55, script.Definition.LevelMinimum);
            Assert.AreEqual((153, 145), (script.Definition.StartX, script.Definition.StartY));
        }

        [TestMethod]
        public async Task ALandOfDeathHuntsEveryFourMinutesFromHalfTime()
        {
            var script = await LoadAsync("land-of-death");
            var run = new RecordingRun();

            script.OnFirstEnter(run);

            Assert.AreEqual("clock(60m)", run.Calls.Single());
            CollectionAssert.AreEqual(
                new[] { 30d, 31, 34, 35, 38, 39, 42, 43, 46, 47, 50, 51, 54, 55, 55, 58, 59 },
                run.Scheduled.Select(s => s.At.TotalMinutes).OrderBy(m => m).ToArray());
        }

        [TestMethod]
        public async Task ALandOfDeathDevilTriplesRatesUntilItLeaves()
        {
            var script = await LoadAsync("land-of-death");
            var run = new RecordingRun();
            script.OnFirstEnter(run);
            run.Calls.Clear();

            run.Scheduled.Single(s => s.At == TimeSpan.FromMinutes(30)).Step(run);
            run.Scheduled.Single(s => s.At == TimeSpan.FromMinutes(31)).Step(run);

            CollectionAssert.AreEqual(new[]
            {
                "rates(1,3,3)",
                "hunt(1,443)",
                "message(FlyingFireDevilAppears)",
                "rates(1,1,1)",
                "dismiss(1,443)",
                "message(FlyingFireDevilVanished)"
            }, run.Calls);
        }

        [TestMethod]
        public async Task ALandFirstReachedLateOnlyKeepsWhatIsLeft()
        {
            var script = await LoadAsync("land-of-death");
            var run = new RecordingRun { Elapsed = TimeSpan.FromMinutes(34.5) };

            script.OnFirstEnter(run);

            Assert.AreEqual("clock(25.5m)", run.Calls.Single());
            Assert.AreEqual(34d, run.Scheduled.Min(s => s.At.TotalMinutes));
        }

        [TestMethod]
        public async Task ALandOfDeathClosesWhenItsClockRunsOut()
        {
            var script = await LoadAsync("land-of-death");
            var run = new RecordingRun();

            script.OnTimeout(run);

            CollectionAssert.AreEqual(new[] { "fail" }, run.Calls);
        }

        [TestMethod]
        [DataRow("act4-ship", 28, 22, 7, 13)]
        [DataRow("act5-ship", 22, 34, 3, 1)]
        [DataRow("moritius-ship-mukrash", 6, 22, 1, 1)]
        [DataRow("moritius-ship-saint-maria", 6, 22, 1, 1)]
        public async Task AShipNamesTheDeckItsPassengersBoardOn(string ship, int x, int y, int width, int height)
        {
            Assert.AreEqual(new DeckArea((short)x, (short)y, (short)width, (short)height), (await LoadAsync(ship)).Definition.Deck);
        }

        [TestMethod]
        public async Task TheShipBringsTheCaptainAboardAndOnlyHim()
        {
            var room = (await LoadAsync("act4-ship")).Definition.Rooms.Single();

            Assert.AreEqual(148, room.VNum);
            Assert.AreEqual((short)149, room.ShownMapId);
            CollectionAssert.AreEquivalent(new short[] { 540, 613 }, room.MapNpcs.ToArray());
        }

        [TestMethod]
        public async Task TheShipWarnsItsPassengersThenSails()
        {
            var script = await LoadAsync("act4-ship");
            var run = new RecordingRun();
            script.OnFirstEnter(run);

            foreach (var (_, step) in run.Scheduled.OrderBy(s => s.At))
            {
                step(run);
            }

            CollectionAssert.AreEqual(new[] { 21d, 24, 24.5, 24 + 50 / 60d, 25 },
                run.Scheduled.Select(s => s.At.TotalMinutes).OrderBy(m => m).ToArray());
            CollectionAssert.AreEqual(new[]
            {
                "message(ShipLeaveInMinutes,4)",
                "message(ShipLeaveInOneMinute)",
                "message(ShipLeaveInThirtySeconds)",
                "message(ShipLeaveInTenSeconds)",
                "message(RaiseTheAnchor)",
                "succeed"
            }, run.Calls);
        }

        [TestMethod]
        public async Task BoardingLateOnlyKeepsTheWarningsStillAhead()
        {
            var script = await LoadAsync("act4-ship");
            var run = new RecordingRun { Elapsed = TimeSpan.FromMinutes(24.2) };

            script.OnFirstEnter(run);

            CollectionAssert.AreEqual(new[] { 24.5, 24 + 50 / 60d, 25 },
                run.Scheduled.Select(s => s.At.TotalMinutes).OrderBy(m => m).ToArray());
        }

        [TestMethod]
        public async Task TheMortazDesertShipCarriesItsSailorAboard()
        {
            var room = (await LoadAsync("act5-ship")).Definition.Rooms.Single();

            Assert.AreEqual(148, room.VNum);
            Assert.AreEqual((short)155, room.ShownMapId);
            CollectionAssert.AreEquivalent(new short[] { 1350 }, room.MapNpcs.ToArray());
        }

        [TestMethod]
        public async Task TheMortazDesertShipWarnsItsPassengersThenSails()
        {
            var script = await LoadAsync("act5-ship");
            var run = new RecordingRun();
            script.OnFirstEnter(run);

            foreach (var (_, step) in run.Scheduled.OrderBy(s => s.At))
            {
                step(run);
            }

            CollectionAssert.AreEqual(new[] { 60d, 90, 110, 120 },
                run.Scheduled.Select(s => s.At.TotalSeconds).OrderBy(m => m).ToArray());
            CollectionAssert.AreEqual(new[]
            {
                "message(ShipLeaveInOneMinute)",
                "message(ShipLeaveInThirtySeconds)",
                "message(ShipLeaveInTenSeconds)",
                "message(RaiseTheAnchor)",
                "succeed"
            }, run.Calls);
        }

        [TestMethod]
        [DataRow("moritius-ship-mukrash", 2629, 60)]
        [DataRow("moritius-ship-saint-maria", 2650, 90)]
        public async Task AShipToMoritiusCountsDownEveryTenSecondsThenLands(string name, int deck, int crossing)
        {
            var script = await LoadAsync(name);
            var run = new RecordingRun();
            script.OnFirstEnter(run);

            foreach (var (_, step) in run.Scheduled.OrderBy(s => s.At))
            {
                step(run);
            }

            Assert.AreEqual(deck, script.Definition.Rooms.Single().VNum);
            CollectionAssert.AreEqual(Enumerable.Range(0, crossing / 10 + 1).Select(i => i * 10d).ToArray(),
                run.Scheduled.Select(s => s.At.TotalSeconds).OrderBy(m => m).ToArray());
            CollectionAssert.AreEqual(Enumerable.Range(0, crossing / 10)
                .Select(i => $"message(TransportToMoritiusShortly,{crossing - i * 10})").Append("succeed").ToArray(), run.Calls);
        }

        [TestMethod]
        public async Task TheRaidIsOpenedByItsSealForATeamInItsLevelRange()
        {
            var definition = (await LoadAsync("raid-mother-cuby")).Definition;

            Assert.AreEqual(1127, definition.RequiredItems.Single().VNum);
            Assert.AreEqual(30, definition.LevelMinimum);
            Assert.AreEqual(49, definition.LevelMaximum);
            Assert.AreEqual(5, definition.TeamSizeMinimum);
            Assert.AreEqual(15, definition.TeamSizeMaximum);
            Assert.AreEqual(4684, definition.GiftItems.Single().VNum);
        }

        private static void RunNextStep(RecordingRun run)
        {
            var next = run.Scheduled.OrderBy(s => s.At).First();
            run.Scheduled.Remove(next);
            run.Elapsed = next.At;
            next.Step(run);
        }

        [TestMethod]
        public async Task TheArenaGivesAMinuteToChooseTheOrderBeforeTheFirstBout()
        {
            var script = await LoadAsync("talent-arena");
            var run = new RecordingRun();

            script.OnFirstEnter(run);

            CollectionAssert.AreEqual(new[] { "countdown(1,60s)" }, run.Calls);
            Assert.AreEqual(TimeSpan.FromMinutes(1), run.Scheduled.Single().At);
            Assert.AreEqual(2, script.Definition.Sides.Count);
            Assert.IsTrue(script.Definition.Sides.All(side => side.OrderTiles.Count == 3));
        }

        [TestMethod]
        [DataRow("rainbow-battle", 1000, 500)]
        [DataRow("talent-arena", 200, 20)]
        public async Task BothSidesOfATeamEventEarnReputation(string name, int won, int lost)
        {
            var definition = (await LoadAsync(name)).Definition;

            Assert.AreEqual(won, definition.Reputation);
            Assert.AreEqual(lost, definition.ConsolationReputation);
        }

        [TestMethod]
        public async Task ABoutOpensFiveSecondsAfterTheFightersAreCalled()
        {
            var script = await LoadAsync("talent-arena");
            var run = new RecordingRun();
            run.Fighters.Enqueue(true);
            script.OnFirstEnter(run);

            while (!run.Calls.Contains("open(1)"))
            {
                RunNextStep(run);
            }

            CollectionAssert.AreEqual(new[] { "countdown(1,60s)", "call(1,True)", "countdown(1,305s)", "open(1)" }, run.Calls);
            Assert.AreEqual(TimeSpan.FromSeconds(65), run.Elapsed);
        }

        [TestMethod]
        public async Task AFallCallsTheNextFightersThreeSecondsLater()
        {
            var script = await LoadAsync("talent-arena");
            var run = new RecordingRun();
            run.Fighters.Enqueue(true);
            run.Fighters.Enqueue(true);
            script.OnFirstEnter(run);
            RunNextStep(run);
            RunNextStep(run);

            run.Standing = 1;
            RunNextStep(run);
            RunNextStep(run);

            Assert.AreEqual(TimeSpan.FromSeconds(65), run.Elapsed);
            Assert.AreEqual("call(1,True)", run.Calls[^2]);
        }

        [TestMethod]
        public async Task ABoutStillGoingAfterFiveMinutesEndsWithoutAWinner()
        {
            var script = await LoadAsync("talent-arena");
            var run = new RecordingRun();
            run.Fighters.Enqueue(true);
            script.OnFirstEnter(run);

            while (!run.Calls.Contains("endBout(1)"))
            {
                RunNextStep(run);
            }

            Assert.AreEqual(TimeSpan.FromSeconds(60 + 305), run.Elapsed);
            RunNextStep(run);
            CollectionAssert.AreEqual(new[] { "call(1,False)", "succeed" }, run.Calls.TakeLast(2).ToList());
        }

        [TestMethod]
        public async Task TheMatchEndsOnceASideHasNobodyLeft()
        {
            var script = await LoadAsync("talent-arena");
            var run = new RecordingRun();
            script.OnFirstEnter(run);

            RunNextStep(run);

            CollectionAssert.AreEqual(new[] { "countdown(1,60s)", "call(1,False)", "succeed" }, run.Calls);
            Assert.AreEqual(0, run.Scheduled.Count);
        }

        [TestMethod]
        public async Task TheCubyRaidStartsInTheFieldWithElevenCubiesAndThreeLeversToOpenTheSquare()
        {
            var script = await LoadAsync("raid-mother-cuby");
            var run = new RecordingRun();

            script.OnFirstEnter(run);

            Assert.AreEqual(77, script.Definition.StartX);
            Assert.AreEqual(167, script.Definition.StartY);
            CollectionAssert.AreEqual(new short[] { 2511, 2512 }, script.Definition.Rooms.Select(r => r.VNum).ToArray());
            CollectionAssert.AreEqual(new[]
            {
                new InstanceObjective(ObjectiveKind.KillMonster, 283, 11),
                new InstanceObjective(ObjectiveKind.UseObject, 1135, 3)
            }, script.Definition.Objectives.ToArray());
            CollectionAssert.AreEqual(new[] { (1, 2, true), (2, 1, true) }, run.Portals);
            CollectionAssert.Contains(run.Calls, "clock(40m)");
            CollectionAssert.Contains(run.Calls, "targetLocker(1,11)");
            CollectionAssert.Contains(run.Calls, "monsterLocker(2,1,282)");
            Assert.AreEqual(11, run.Summoned.Count(m => m.VNum == 283 && m.IsTarget));
            CollectionAssert.IsSubsetOf(new[]
            {
                "button(1,1,79,107,1135,1136,False)", "button(1,2,41,70,1135,1136,False)", "button(1,3,26,162,1135,1136,False)",
                "button(1,4,86,15,1137,1138,True)", "button(1,5,109,139,1137,1138,True)"
            }, run.Calls);
            Assert.AreEqual(11, run.Summoned.Count(m => m.VNum == 283));
            Assert.AreEqual(2, run.Summoned.Count(m => m.VNum == 283 && m.OnHpBelow is { Count: 1 }));
            CollectionAssert.Contains(run.Calls, "summon(2,282)");
            CollectionAssert.Contains(run.Calls, "summon(2,167)");
        }

        [TestMethod]
        public async Task TheSquareOpensOnceTheCubiesAreDownAndTheThreeLeversPulled()
        {
            var script = await LoadAsync("raid-mother-cuby");
            var run = new RecordingRun { LockerLeft = 0 };
            script.OnFirstEnter(run);
            run.Calls.Clear();

            run.ButtonsOn.Add(1);
            run.ButtonsOn.Add(2);
            script.OnButtonUsed(run, 1, 2);
            script.OnRoomCleared(run, 1);
            run.ButtonsOn.Add(3);
            run.LockerLeft = 1;
            script.OnButtonUsed(run, 1, 3);
            Assert.IsFalse(run.Calls.Contains("unlock(1->2)"), "a Cuby still standing keeps the square shut");

            run.LockerLeft = 0;
            script.OnRoomCleared(run, 1);

            Assert.AreEqual(1, run.Calls.Count(c => c == "unlock(1->2)"));
            Assert.AreEqual("message(ADoorHasOpened)", run.Calls[^1]);
        }

        [TestMethod]
        public async Task TheFirstAndLastLeversCallTheirMonsters()
        {
            var script = await LoadAsync("raid-mother-cuby");
            var run = new RecordingRun { LockerLeft = 11 };

            script.OnButtonUsed(run, 1, 1);
            script.OnButtonUsed(run, 1, 2);
            script.OnButtonUsed(run, 1, 3);

            Assert.AreEqual(30, run.Summoned.Count(m => m.VNum == 37));
            Assert.AreEqual(20, run.Summoned.Count(m => m.VNum == 100));
            Assert.AreEqual(50, run.Summoned.Count);
        }

        [TestMethod]
        [DataRow(4, "teleport(1,86,15,10->132,152)")]
        [DataRow(5, "teleport(1,109,139,10->82,22)")]
        public async Task ATeleportLeverMovesWhoeverPullsIt(int lever, string teleport)
        {
            var script = await LoadAsync("raid-mother-cuby");
            var run = new RecordingRun { LockerLeft = 11 };

            script.OnButtonUsed(run, 1, lever);

            CollectionAssert.AreEqual(new[] { teleport }, run.Calls);
        }

        [TestMethod]
        public async Task JellyWavesComeEveryThirtySecondsInTheSquareWithMoreMonstersFromTheSecondOn()
        {
            var script = await LoadAsync("raid-mother-cuby");
            var run = new RecordingRun { Elapsed = TimeSpan.FromMinutes(5) };

            script.OnRoomEntered(run, 1);
            Assert.AreEqual(0, run.Scheduled.Count);
            script.OnRoomEntered(run, 2);
            Assert.AreEqual(TimeSpan.FromSeconds(330), run.Scheduled.Single().At);
            var first = NextWave(run);
            var second = NextWave(run);

            Assert.AreEqual(32, first.Length);
            Assert.AreEqual(41, second.Length);
            Assert.AreEqual(9, second.Count(m => m.VNum == 103));
            Assert.AreEqual(2, run.Calls.Count(c => c == "message(2,EnemiesReinforcements)"));
            Assert.AreEqual(TimeSpan.FromSeconds(390), run.Scheduled.Last().At);
        }

        [TestMethod]
        public async Task AFullSquareGetsNoMoreJellyWaves()
        {
            var script = await LoadAsync("raid-mother-cuby");
            var run = new RecordingRun { Alive = 100 };

            script.OnRoomEntered(run, 2);
            run.Scheduled[0].Step(run);

            Assert.AreEqual(0, run.Summoned.Count);
        }

        private static (List<ItemPile> Items, List<ItemPile> Gold) ThrownAfterTheWin(RecordingRun run, int room, short boss)
        {
            CollectionAssert.AreEqual(new[] { 6d, 8d }, run.AfterTheWin.Select(s => s.Seconds).ToList());
            run.Calls.Clear();
            run.AfterTheWin[0].Step(run);
            var items = run.Thrown.ToList();
            run.AfterTheWin[1].Step(run);
            CollectionAssert.AreEqual(Enumerable.Repeat($"throwWhereFell({room},{boss})", 2).ToList(), run.Calls);
            return (items, run.Thrown.Skip(items.Count).ToList());
        }

        private static void AssertLoot(RecordingRun run, int room, short boss, short ownItem, int leastGold, int mostGold)
        {
            var (items, gold) = ThrownAfterTheWin(run, room, boss);
            Assert.IsInRange(1, 3, items.Count(p => p.VNum == ownItem));
            Assert.IsInRange(14, 21, items.Count);
            Assert.IsTrue(items.All(p => p is { Piles: 1, Amount: 1 }));
            Assert.HasCount(30, gold);
            Assert.IsTrue(gold.All(p => p.VNum == 1046 && p.Amount >= leastGold && p.Amount <= mostGold));
        }

        [TestMethod]
        public async Task MotherCubyThrowsHerLootWhereSheFellAsTheRaidIsWon()
        {
            var script = await LoadAsync("raid-mother-cuby");
            var run = new RecordingRun();

            script.OnMonsterKilled(run, 1, 283);
            script.OnMonsterKilled(run, 2, 282);

            CollectionAssert.AreEqual(new[] { "succeed" }, run.Calls);
            AssertLoot(run, 2, 282, 13259, 1000, 2000);
        }

        [TestMethod]
        [DataRow("raid-mother-cuby", 0, 1127, 30, 49, 4684, true)]
        [DataRow("raid-ginseng", 1, 1128, 40, 59, 4685, true)]
        [DataRow("raid-castra", 2, 1129, 50, 69, 4686, true)]
        [DataRow("raid-chicken-king", 5, 1195, 65, 99, 4689, true)]
        [DataRow("raid-robber-gang", 9, 1892, 80, 99, 1877, false)]
        [DataRow("raid-draco", 16, 5500, 75, 99, 9871, false)]
        [DataRow("raid-glacerus", 17, 5512, 80, 99, 4772, true)]
        [DataRow("raid-grenigas", 15, 5922, 85, 99, 4698, true)]
        [DataRow("raid-zenas", 23, 5883, 85, 99, 9844, false)]
        [DataRow("raid-erenia", 24, 5882, 85, 99, 9845, false)]
        public async Task EachRaidIsOpenedByItsOwnSeal(string name, int raid, int seal, int minimum, int maximum, int box, bool rolledRarity)
        {
            var definition = (await LoadAsync(name)).Definition;

            Assert.AreEqual(raid, definition.Id);
            Assert.AreEqual(seal, definition.RequiredItems.Single().VNum);
            Assert.AreEqual(minimum, definition.LevelMinimum);
            Assert.AreEqual(maximum, definition.LevelMaximum);
            Assert.AreEqual(box, definition.GiftItems.Single().VNum);
            Assert.AreEqual(rolledRarity, definition.GiftItems.Single().RandomRare);
        }

        [TestMethod]
        [DataRow("raid-grenigas", 2700)]
        [DataRow("raid-draco", 2250)]
        [DataRow("raid-glacerus", 2400)]
        [DataRow("raid-zenas", 2700)]
        [DataRow("raid-erenia", 2700)]
        public async Task TheBossRaidsPayTheirReputation(string name, int reputation) =>
            Assert.AreEqual(reputation, (await LoadAsync(name)).Definition.Reputation);

        [TestMethod]
        [DataRow("raid-mother-cuby", 282, 25)]
        [DataRow("raid-ginseng", 284, 25)]
        [DataRow("raid-castra", 285, 25)]
        [DataRow("raid-chicken-king", 388, 25)]
        [DataRow("raid-robber-gang", 1028, 25)]
        [DataRow("raid-draco", 2034, 25)]
        [DataRow("raid-glacerus", 2049, 25)]
        [DataRow("raid-grenigas", 1058, 25)]
        [DataRow("raid-zenas", 2504, 20)]
        [DataRow("raid-erenia", 2514, 25)]
        [DataRow("raid-witch-laurena", 2326, 0)]
        public async Task TheBossRoomCountsItsBoss(string name, int boss, int hudValue)
        {
            var script = await LoadAsync(name);
            var run = new RecordingRun();
            script.OnFirstEnter(run);

            Assert.AreEqual((short)boss, script.Definition.BossVNum.GetValueOrDefault());
            Assert.AreEqual(hudValue, script.Definition.RaidHudValue);
            Assert.AreEqual(1, run.Calls.Count(c => c.StartsWith("monsterLocker(") && c.EndsWith($",1,{boss})")));
        }

        [TestMethod]
        [DataRow("raid-draco", null)]
        [DataRow("raid-glacerus", Game18NConstString.GlacerusIceCold)]
        public async Task TheElementRaidsAreWonFiveTimesADay(string name, Game18NConstString? named)
        {
            var definition = (await LoadAsync(name)).Definition;

            Assert.AreEqual(5, definition.WinsPerDay);
            Assert.AreEqual(named, definition.RaidName);
        }

        [TestMethod]
        public async Task EveryoneWhoBeatsGlacerusGetsAPieceOfHisMane()
        {
            var mane = (await LoadAsync("raid-glacerus")).Definition.SpecialItems.Single();

            Assert.AreEqual(2523, mane.VNum);
            Assert.AreEqual(1, mane.Amount);
        }

        [TestMethod]
        public async Task TheGhostsOfTheDenFightGlacerusOnTheTeamsSide()
        {
            var script = await LoadAsync("raid-glacerus");
            var run = new RecordingRun();
            script.OnFirstEnter(run);

            Assert.IsTrue(run.SummonedNpcs.All(n => n.IsAlly));
            CollectionAssert.AreEqual(new[] { (2100, 8), (2101, 5), (2102, 10) },
                run.SummonedNpcs.GroupBy(n => (int)n.VNum).OrderBy(g => g.Key).Select(g => (g.Key, g.Count())).ToArray());
        }

        [TestMethod]
        public async Task TheGinsengFarmStaysShutUntilTheLeversAndTheMonsterGoalAreDone()
        {
            var script = await LoadAsync("raid-ginseng");
            var run = new RecordingRun { LockerLeft = 3 };
            for (var lever = 1; lever <= 7; lever++)
            {
                run.ButtonsOn.Add(lever);
                script.OnButtonUsed(run, 1, lever);
            }

            Assert.IsFalse(run.Calls.Contains("unlock(1->2)"), "a mandra still standing keeps the farm shut");
            run.Calls.Clear();
            run.LockerLeft = 0;
            script.OnRoomCleared(run, 1);

            CollectionAssert.AreEqual(new[] { "unlock(1->2)" }, run.Calls);
        }

        [TestMethod]
        public async Task WitchLaurenaWaitsAloneInHerHouse()
        {
            var script = await LoadAsync("raid-witch-laurena");
            var run = new RecordingRun();

            script.OnFirstEnter(run);

            Assert.AreEqual(20, script.Definition.Id);
            Assert.AreEqual(5977, script.Definition.RequiredItems.Single().VNum);
            CollectionAssert.IsSubsetOf(new[] { "clock(60m)", "monsterLocker(1,1,2326)" }, run.Calls);
        }

        [TestMethod]
        public async Task KillingWitchLaurenaWinsTheRaid()
        {
            var run = new RecordingRun();

            (await LoadAsync("raid-witch-laurena")).OnMonsterKilled(run, 1, 2326);

            CollectionAssert.AreEqual(new[] { "succeed" }, run.Calls);
        }

        [TestMethod]
        public async Task OnlyTheFieryGiantsHoldTheGrenigasLavaFields()
        {
            var run = new RecordingRun();

            (await LoadAsync("raid-grenigas")).OnFirstEnter(run);

            CollectionAssert.IsSubsetOf(new[]
            {
                "portal(1->2,locked)", "portal(2->3,locked)", "monsterLocker(1,2,1925)", "monsterLocker(2,3,1925)"
            }, run.Calls);
        }

        [TestMethod]
        [DataRow(1, 2, "unlock(1->2)")]
        [DataRow(2, 3, "unlock(2->3)")]
        public async Task EachGrenigasFieldOpensOnceItsLeversAndGiantsAreDone(int room, int levers, string unlock)
        {
            var script = await LoadAsync("raid-grenigas");
            var run = new RecordingRun { LockerLeft = 1 };
            for (var lever = 1; lever <= levers; lever++)
            {
                run.ButtonsOn.Add(lever);
                script.OnButtonUsed(run, room, lever);
            }

            Assert.AreEqual(0, run.Calls.Count);

            run.LockerLeft = 0;
            script.OnRoomCleared(run, room);

            CollectionAssert.AreEqual(new[] { unlock }, run.Calls);
        }

        [TestMethod]
        public async Task TheGrenigasFieldStaysShutWhileALeverIsUp()
        {
            var script = await LoadAsync("raid-grenigas");
            var run = new RecordingRun();
            run.ButtonsOn.Add(1);

            script.OnRoomCleared(run, 1);

            Assert.AreEqual(0, run.Calls.Count);
        }

        [TestMethod]
        public async Task KillingGrenigasWinsTheRaid()
        {
            var run = new RecordingRun();

            (await LoadAsync("raid-grenigas")).OnMonsterKilled(run, 3, 1058);

            CollectionAssert.AreEqual(new[] { "succeed" }, run.Calls);
        }

        [TestMethod]
        public async Task TheZenasTeamIsSplitBetweenTheTwoEndsOfTheHall()
        {
            var definition = (await LoadAsync("raid-zenas")).Definition;

            CollectionAssert.AreEqual(new[] { new Spot(90, 103), new Spot(245, 102), new Spot(90, 103), new Spot(245, 102) },
                Enumerable.Range(0, 4).Select(definition.StartOf).ToList());
        }

        [TestMethod]
        public async Task TheFirstZenasTestStartsThirtySecondsInWithGuardsAtBothEnds()
        {
            var run = new RecordingRun();

            (await LoadAsync("raid-zenas")).OnFirstEnter(run);

            Assert.AreEqual("clock(60m)", run.Calls[0]);
            Assert.AreEqual(1, run.Summoned.Count(m => m.VNum == 2504));
            Assert.AreEqual(92, run.Summoned.Count(m => m.VNum is >= 2506 and <= 2509));
            CollectionAssert.AreEqual(new[] { TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30) }, run.Scheduled.Select(s => s.At).ToList());

            run.Scheduled[0].Step(run);
            run.Scheduled[1].Step(run);

            Assert.AreEqual("message(ZenasFirstTestWillStart)", run.Calls[7]);
            Assert.AreEqual(92 + 42, run.Summoned.Count(m => m.VNum is >= 2506 and <= 2508 || m.VNum == 2509));
            var firstTest = run.Summoned.Skip(run.Summoned.Count - 42).ToList();
            Assert.AreEqual(14, firstTest.Count(m => m.VNum == 2506 && m.Says == Game18NConstString.StopPunishEvilForces));
            Assert.IsTrue(firstTest.Where(m => m.VNum != 2506).All(m => m.Says == null));
        }

        [TestMethod]
        public async Task TheWestGuardsFallingOpensThePortalAndCallsLuciferThirtySecondsLater()
        {
            var run = new RecordingRun();
            (await LoadAsync("raid-zenas")).OnFirstEnter(run);
            run.Scheduled[1].Step(run);
            var west = run.Summoned.Where(m => m.OnDeath != null).ToList();
            Assert.AreEqual(21, west.Count);
            Assert.IsTrue(west.All(m => m.At.X < 150));
            run.Calls.Clear();

            foreach (var guard in west.Take(20))
            {
                guard.OnDeath!(run);
            }

            Assert.AreEqual(0, run.Calls.Count);

            run.Elapsed = TimeSpan.FromSeconds(55);
            west[20].OnDeath!(run);

            CollectionAssert.AreEqual(new[] { "teamPortal(1,91,149->88,175)", "message(ZenasFirstTestPassed)" }, run.Calls);
            var lucifer = run.Scheduled.Last();
            Assert.AreEqual(TimeSpan.FromSeconds(85), lucifer.At);
            lucifer.Step(run);
            CollectionAssert.AreEqual(new[] { "message(ArchangelLuciferZenas13thWingAppeared)", "summon(1,2553)" }, run.Calls.TakeLast(2).ToList());
        }

        // The run as Lucifer falls 90 s in, with nothing left scheduled.
        private static async Task<RecordingRun> LuciferFallsAsync()
        {
            var run = new RecordingRun { Players = 1 };
            (await LoadAsync("raid-zenas")).OnFirstEnter(run);
            run.Scheduled[1].Step(run);
            foreach (var guard in run.Summoned.Where(m => m.OnDeath != null).ToList())
            {
                guard.OnDeath!(run);
            }

            run.Scheduled.Last().Step(run);
            var lucifer = run.Summoned.Last(m => m.VNum == 2553);
            run.Scheduled.Clear();
            run.Calls.Clear();
            run.Elapsed = TimeSpan.FromSeconds(90);
            lucifer.OnDeath!(run);
            return run;
        }

        // Runs what is scheduled in time order, including what the steps schedule, up to that time.
        private static void PlayUntil(RecordingRun run, TimeSpan end)
        {
            while (run.Scheduled.Where(s => s.At <= end).OrderBy(s => s.At).FirstOrDefault() is { Step: not null } next)
            {
                run.Scheduled.Remove(next);
                run.Elapsed = next.At;
                next.Step(run);
            }
        }

        [TestMethod]
        public async Task LuciferFallingClearsTheGuardsAndLeadsToThePrayer()
        {
            var run = await LuciferFallsAsync();

            CollectionAssert.AreEqual(new[]
            {
                "dismiss(1,2506)", "dismiss(1,2507)", "dismiss(1,2508)", "dismiss(1,2509)", "throw(1,8)", "message(ZenasSecondTestPassed)"
            }, run.Calls);
            CollectionAssert.AreEqual(new[] { TimeSpan.FromSeconds(95), TimeSpan.FromSeconds(120) }, run.Scheduled.Select(s => s.At).ToList());
            run.Scheduled[0].Step(run);
            Assert.AreEqual("teamPortal(1,160,247->160,217)", run.Calls.Last());
        }

        [TestMethod]
        public async Task ThePrayerLastsAMinuteUnderSevenWavesThenOpensTheWayToZenas()
        {
            var run = await LuciferFallsAsync();
            PlayUntil(run, TimeSpan.FromSeconds(120));

            CollectionAssert.IsSubsetOf(new[] { "npcs(1,2550,2551,2549)", "npcs(1,2505,2505,2505,2505,2505,2505,2505)", "roomClock(1,60s)" }, run.Calls);
            Assert.IsTrue(run.SummonedNpcs.Where(n => n.VNum is 2505 or 2549).All(n => n.IsAlly));
            Assert.IsFalse(run.SummonedNpcs.Single(n => n.VNum == 2550).IsAlly);
            Assert.AreEqual(Game18NConstString.ProtectMeDuringPrayer, run.SummonedNpcs.Single(n => n.VNum == 2550).Says);

            run.Calls.Clear();
            var before = run.Summoned.Count;
            PlayUntil(run, TimeSpan.FromSeconds(186));

            Assert.AreEqual(7, run.Calls.Count(c => c == "summon(1,2506,2507,2508)"));
            var crusaderCells = run.SummonedNpcs.Where(n => n.VNum == 2505).Select(n => n.At).ToList();
            Assert.IsTrue(run.Summoned.Skip(before).All(m => crusaderCells.Contains(m.At)));
            CollectionAssert.AreEqual(new[] { "message(ZenasAllTestPassed)", "stopRoomClock(1)", "teamPortal(1,160,203->159,170)" },
                run.Calls.TakeLast(3).ToList());
        }

        [TestMethod]
        public async Task KillingZenasThrowsTheLootWhereHeFellAndWinsTheRaid()
        {
            var run = new RecordingRun();

            (await LoadAsync("raid-zenas")).OnMonsterKilled(run, 1, 2504);

            CollectionAssert.AreEqual(new[] { "succeed" }, run.Calls);
            AssertLoot(run, 1, 2504, 13270, 5000, 5000);
        }

        [TestMethod]
        public async Task TheEreniaTeamStartsTogetherWithTheOrdinaryTeamPackets()
        {
            var definition = (await LoadAsync("raid-erenia")).Definition;

            CollectionAssert.AreEqual(new[] { new Spot(81, 107), new Spot(81, 107) },
                Enumerable.Range(0, 2).Select(definition.StartOf).ToList());
            Assert.IsTrue(definition.IsAct6);
            Assert.IsFalse(definition.UsesRaidfPackets);
            Assert.AreEqual(25, definition.RaidHudValue);
            Assert.AreEqual(2605, definition.Rooms.Single().VNum);
        }

        [TestMethod]
        public async Task TheEreniaHallHoldsHerGuardsAndTheAmbushComesThirtySecondsIn()
        {
            var run = new RecordingRun();

            (await LoadAsync("raid-erenia")).OnFirstEnter(run);

            CollectionAssert.IsSubsetOf(new[] { "clock(60m)", "roomClock(1,1200s)", "monsterLocker(1,1,2514)" }, run.Calls);
            Assert.IsTrue(run.Summoned.Single(m => m.VNum == 2514).IsBoss);
            Assert.AreEqual(5, run.Summoned.Count(m => m.VNum == 2555));
            Assert.AreEqual(72, run.Summoned.Count(m => m.VNum is >= 2516 and <= 2519));
            Assert.IsTrue(run.SummonedNpcs.Single(n => n.VNum == 2535).IsAlly);
            CollectionAssert.AreEqual(new[] { TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(20) },
                run.Scheduled.Select(s => s.At).Order().ToList());

            run.Scheduled.Single(s => s.At == TimeSpan.FromSeconds(10)).Step(run);
            run.Scheduled.Single(s => s.At == TimeSpan.FromSeconds(30)).Step(run);

            Assert.AreEqual("message(EreniasfirsttestWillStartShortly)", run.Calls[^2]);
            Assert.AreEqual(72 + 24, run.Summoned.Count(m => m.VNum is >= 2516 and <= 2519));
            var ambush = run.Summoned.Skip(run.Summoned.Count - 24).ToList();
            Assert.IsTrue(ambush.Where(m => m.VNum == 2516).All(m => m.Says == Game18NConstString.ItsAnAmbushSneekyAngels));
            Assert.IsTrue(ambush.Where(m => m.VNum != 2516).All(m => m.Says == null));
        }

        [TestMethod]
        public async Task TheWholeAmbushFallingOpensTheWayToTheSeals()
        {
            var run = new RecordingRun();
            (await LoadAsync("raid-erenia")).OnFirstEnter(run);
            run.Scheduled.Single(s => s.At == TimeSpan.FromSeconds(30)).Step(run);
            var ambush = run.Summoned.Where(m => m.VNum is not 2555 and not 2514 && m.OnDeath != null).ToList();
            Assert.AreEqual(24, ambush.Count);
            run.Calls.Clear();

            foreach (var angel in ambush.Take(23))
            {
                angel.OnDeath!(run);
            }

            Assert.AreEqual(0, run.Calls.Count);

            run.Elapsed = TimeSpan.FromSeconds(36);
            ambush[23].OnDeath!(run);

            CollectionAssert.AreEqual(new[] { "message(YouvepassedEreniasFirstTestTheSecondWillSoonBegin)" }, run.Calls);
            Assert.AreEqual(TimeSpan.FromSeconds(41), run.Scheduled.Last().At);
            run.Scheduled.Last().Step(run);
            Assert.AreEqual("teamPortal(1,90,153->85,170)", run.Calls.Last());
        }

        [TestMethod]
        public async Task TheFiveSealsBrokenRaiseTheGuardianStone()
        {
            var run = new RecordingRun();
            (await LoadAsync("raid-erenia")).OnFirstEnter(run);
            var seals = run.Summoned.Where(m => m.VNum == 2555).ToList();
            run.Calls.Clear();
            run.Scheduled.Clear();

            foreach (var seal in seals.Take(4))
            {
                seal.OnDeath!(run);
            }

            Assert.AreEqual(0, run.Calls.Count);

            run.Elapsed = TimeSpan.FromSeconds(96);
            seals[4].OnDeath!(run);

            CollectionAssert.AreEqual(new[] { "message(EreniasFirstTestWillStart)" }, run.Calls);
            Assert.AreEqual(TimeSpan.FromSeconds(106), run.Scheduled.Single().At);
            run.Scheduled.Single().Step(run);
            Assert.AreEqual("summon(1,2556)", run.Calls.Last());
        }

        [TestMethod]
        public async Task TheGuardianStoneFallingOpensThePortalAndCallsAmonAndHisGuards()
        {
            var run = await EreniaStoneAsync();
            run.Elapsed = TimeSpan.FromSeconds(116);

            run.Summoned.Last(m => m.VNum == 2556).OnDeath!(run);

            CollectionAssert.AreEqual(new[] { TimeSpan.FromSeconds(119), TimeSpan.FromSeconds(122) }, run.Scheduled.Select(s => s.At).ToList());
            run.Scheduled[0].Step(run);
            run.Elapsed = TimeSpan.FromSeconds(122);
            run.Scheduled[1].Step(run);
            Assert.AreEqual(TimeSpan.FromSeconds(128), run.Scheduled[2].At);
            run.Scheduled[2].Step(run);

            CollectionAssert.AreEqual(new[] { "teamPortal(1,236,169->220,128)", "summon(1,2552)", "summon(1,2516,2517,2518)" }, run.Calls);
        }

        // The run as the Guardian Stone stands, with nothing called or scheduled yet.
        private static async Task<RecordingRun> EreniaStoneAsync()
        {
            var run = new RecordingRun();
            (await LoadAsync("raid-erenia")).OnFirstEnter(run);
            foreach (var seal in run.Summoned.Where(m => m.VNum == 2555).ToList())
            {
                seal.OnDeath!(run);
            }

            run.Scheduled.Last().Step(run);
            run.Scheduled.Clear();
            run.Calls.Clear();
            return run;
        }

        [TestMethod]
        public async Task AmonFallingClearsTheGuardsStopsTheRedClockAndLeadsToErenia()
        {
            var run = await EreniaStoneAsync();
            run.Summoned.Last(m => m.VNum == 2556).OnDeath!(run);
            run.Scheduled[1].Step(run);
            var amon = run.Summoned.Last(m => m.VNum == 2552);
            run.Scheduled.Clear();
            run.Calls.Clear();
            run.Elapsed = TimeSpan.FromSeconds(143);

            amon.OnDeath!(run);

            CollectionAssert.AreEqual(new[]
            {
                "dismiss(1,2516)", "dismiss(1,2517)", "dismiss(1,2518)", "dismiss(1,2519)", "throw(1,8)", "stopRoomClock(1)"
            }, run.Calls);
            Assert.AreEqual(TimeSpan.FromSeconds(149), run.Scheduled.Single().At);
            run.Scheduled.Single().Step(run);
            Assert.AreEqual("teamPortal(1,247,101->159,167)", run.Calls.Last());
        }

        [TestMethod]
        public async Task EreniasKissSendsTwoPlayersToHerCommandersUntilTheyFall()
        {
            var run = new RecordingRun();
            (await LoadAsync("raid-erenia")).OnFirstEnter(run);
            var erenia = run.Summoned.Single(m => m.VNum == 2514);
            run.Scheduled.Clear();
            run.Elapsed = TimeSpan.FromSeconds(155);

            erenia.OnHit!(run);
            erenia.OnHit!(run);

            Assert.AreEqual(TimeSpan.FromSeconds(157), run.Scheduled.Single().At);
            run.Calls.Clear();
            run.Elapsed = TimeSpan.FromSeconds(157);
            run.Scheduled.Single().Step(run);

            CollectionAssert.AreEqual(new[]
            {
                "say(1,2514,HeytakethiskissofdeathMuah)", "teleportRandom(1,2->160,217,TheKissOfAGoddessWow)", "summon(1,2517,2517)"
            }, run.Calls);
            CollectionAssert.AreEqual(new[] { TimeSpan.FromSeconds(157), TimeSpan.FromSeconds(172), TimeSpan.FromSeconds(174) },
                run.Scheduled.Select(s => s.At).ToList());
            var commanders = run.Summoned.TakeLast(2).ToList();
            commanders[0].OnDeath!(run);
            Assert.AreEqual("summon(1,2517,2517)", run.Calls.Last());
            commanders[1].OnDeath!(run);
            Assert.AreEqual("teleport(1,160,217,17->160,165)", run.Calls.Last());

            run.Scheduled[1].Step(run);
            CollectionAssert.AreEqual(new[] { "teleport(1,160,217,17->160,165)", "dismiss(1,2517)" }, run.Calls.TakeLast(2).ToList());
        }

        [TestMethod]
        public async Task EreniasThirdKissBringsFourCommanders()
        {
            var run = new RecordingRun();
            (await LoadAsync("raid-erenia")).OnFirstEnter(run);
            run.Scheduled.Clear();
            run.Calls.Clear();
            run.Summoned.Single(m => m.VNum == 2514).OnHit!(run);

            for (var kiss = 0; kiss < 3; kiss++)
            {
                var next = run.Scheduled.Last();
                run.Elapsed = next.At;
                run.Scheduled.Clear();
                next.Step(run);
            }

            CollectionAssert.AreEqual(new[] { "summon(1,2517,2517)", "summon(1,2517,2517)", "summon(1,2517,2517,2517,2517)" },
                run.Calls.Where(c => c.StartsWith("summon(1,2517")).ToList());
            Assert.AreEqual(3, run.Calls.Count(c => c == "teleportRandom(1,2->160,217,TheKissOfAGoddessWow)"));
        }

        [TestMethod]
        public async Task KillingEreniaClearsTheHallThrowsTheLootWhereSheFellAndWinsTheRaid()
        {
            var run = new RecordingRun();
            var script = await LoadAsync("raid-erenia");
            script.OnFirstEnter(run);
            run.Calls.Clear();

            run.Summoned.Single(m => m.VNum == 2514).OnDeath!(run);
            script.OnMonsterKilled(run, 1, 2514);

            CollectionAssert.AreEqual(new[] { "dismiss(1)", "succeed" }, run.Calls);
            AssertLoot(run, 1, 2514, 13271, 5000, 5000);
        }

        [TestMethod]
        public async Task AGinsengDecoyLeverDoesNotCount()
        {
            var script = await LoadAsync("raid-ginseng");
            var run = new RecordingRun();
            for (var lever = 2; lever <= 19; lever++)
            {
                run.ButtonsOn.Add(lever);
                script.OnButtonUsed(run, 1, lever);
            }

            Assert.IsFalse(run.Calls.Contains("unlock(1->2)"));
        }

        [TestMethod]
        public async Task TheGinsengRaidPlacesItsLeversAndWaitsForItsEightMarkedGiantMandras()
        {
            var script = await LoadAsync("raid-ginseng");
            var run = new RecordingRun();

            script.OnFirstEnter(run);

            CollectionAssert.IsSubsetOf(new[] { "clock(120m)", "portal(1->2,locked)", "targetLocker(1,8)", "monsterLocker(2,1,284)" },
                run.Calls);
            Assert.AreEqual(1, run.Calls.Count(c => c.StartsWith("portal(")));
            Assert.AreEqual(19, run.Calls.Count(c => c.StartsWith("button(1,")));
            Assert.AreEqual(8, run.Summoned.Count(m => m.IsTarget));
            Assert.IsTrue(run.Summoned.Where(m => m.IsTarget).All(m => m.VNum == 161));
            Assert.IsTrue(run.Summoned.Single(m => m.VNum == 284).IsBoss);
        }

        [TestMethod]
        public async Task GinsengIsReinforcedAMinuteAfterHisLastPotFellThenEveryThirtySeconds()
        {
            var script = await LoadAsync("raid-ginseng");
            var run = new RecordingRun { Elapsed = TimeSpan.FromMinutes(5) };

            script.OnRoomEntered(run, 2);
            run.Kills[2] = 6;
            script.OnMonsterKilled(run, 2, 291);
            Assert.AreEqual(0, run.Scheduled.Count, "he still sleeps");
            run.Kills[2] = 7;
            script.OnMonsterKilled(run, 2, 291);
            Assert.AreEqual(TimeSpan.FromSeconds(360), run.Scheduled.Single().At);
            var first = NextWave(run);
            var second = NextWave(run);

            CollectionAssert.AreEqual(Enumerable.Repeat((short)290, 19).ToArray(), first.Select(m => m.VNum).ToArray());
            Assert.AreEqual(19, second.Count(m => m.VNum == 290));
            Assert.AreEqual(13, second.Count(m => m.VNum == 161));
            Assert.AreEqual(2, run.Calls.Count(c => c == "message(2,EnemiesReinforcements)"));
            Assert.AreEqual(TimeSpan.FromSeconds(420), run.Scheduled.Last().At);
        }

        [TestMethod]
        public async Task AFullGinsengFarmGetsNoMoreReinforcements()
        {
            var script = await LoadAsync("raid-ginseng");
            var run = new RecordingRun { Alive = 100 };

            run.Kills[2] = 7;
            script.OnMonsterKilled(run, 2, 291);

            Assert.AreEqual(0, NextWave(run).Length);
        }

        [TestMethod]
        public async Task GinsengThrowsItsLootWhereItFellAsTheRaidIsWon()
        {
            var script = await LoadAsync("raid-ginseng");
            var run = new RecordingRun();

            script.OnMonsterKilled(run, 2, 284);

            CollectionAssert.AreEqual(new[] { "succeed" }, run.Calls);
            AssertLoot(run, 2, 284, 13260, 3000, 4000);
        }

        [TestMethod]
        public async Task TheChickenKingRaidWaitsForTenMarkedGamecocksAndSevenLevers()
        {
            var script = await LoadAsync("raid-chicken-king");
            var run = new RecordingRun();

            script.OnFirstEnter(run);

            Assert.AreEqual(88, script.Definition.StartX);
            Assert.AreEqual(170, script.Definition.StartY);
            CollectionAssert.AreEqual(new short[] { 2551, 2552 }, script.Definition.Rooms.Select(r => r.VNum).ToArray());
            CollectionAssert.AreEqual(new[]
            {
                new InstanceObjective(ObjectiveKind.KillMonster, 387, 10),
                new InstanceObjective(ObjectiveKind.UseObject, 1000, 7)
            }, script.Definition.Objectives.ToArray());
            CollectionAssert.IsSubsetOf(new[] { "clock(40m)", "targetLocker(1,10)", "monsterLocker(2,1,388)" }, run.Calls);
            Assert.AreEqual(7, run.Calls.Count(c => c.StartsWith("button(1,") && c.EndsWith(",1000,1045,False)")));
            Assert.AreEqual(14, run.Calls.Count(c => c.StartsWith("button(1,") && c.EndsWith(",1137,1138,True)")));
            Assert.AreEqual(10, run.Summoned.Count(m => m.IsTarget && m.VNum == 387));
            Assert.IsTrue(run.Summoned.Single(m => m.VNum == 388).IsBoss);
        }

        [TestMethod]
        public async Task TheFarmsOwnChickensAreTougherThanThePacksAGamecockCalls()
        {
            var script = await LoadAsync("raid-chicken-king");
            var run = new RecordingRun();
            script.OnFirstEnter(run);

            CollectionAssert.AreEquivalent(new int?[] { 900 },
                run.Summoned.Where(m => m.VNum is 384 or 385 or 386).Select(m => m.Strength?.MaxHp).Distinct().ToArray());
            CollectionAssert.AreEquivalent(new int?[] { 3200 },
                run.Summoned.Where(m => m.VNum == 387).Select(m => m.Strength?.MaxHp).Distinct().ToArray());
            Assert.IsNull(run.Summoned.Single(m => m.VNum == 388).Strength);
        }

        [TestMethod]
        public async Task TheBreedingGroundsOpenOnceTheGamecocksAreDownAndTheLeversPulled()
        {
            var script = await LoadAsync("raid-chicken-king");
            var run = new RecordingRun { LockerLeft = 1 };
            script.OnFirstEnter(run);
            run.Calls.Clear();
            for (var lever = 1; lever <= 7; lever++)
            {
                run.ButtonsOn.Add(lever);
                script.OnButtonUsed(run, 1, lever);
            }

            Assert.IsFalse(run.Calls.Contains("unlock(1->2)"), "a Gamecock still standing keeps the grounds shut");
            run.LockerLeft = 0;
            script.OnRoomCleared(run, 1);
            run.Cleared.Add(1);
            script.OnButtonUsed(run, 1, 7);

            Assert.AreEqual(1, run.Calls.Count(c => c == "unlock(1->2)"));
            Assert.AreEqual("message(ADoorHasOpened)", run.Calls[^1]);
        }

        [TestMethod]
        public async Task AChickenKingTeleportLeverMovesWhoeverStandsByIt()
        {
            var script = await LoadAsync("raid-chicken-king");
            var run = new RecordingRun { LockerLeft = 10 };

            script.OnButtonUsed(run, 1, 12);
            run.ButtonsOn.Add(12);
            script.OnButtonUsed(run, 1, 12);

            CollectionAssert.AreEqual(new[] { "teleport(1,76,145,10->68,140)", "teleport(1,76,145,10->68,140)" }, run.Calls);
        }

        [TestMethod]
        [DataRow(10, "teleport(1,31,114,10->43,146)")]
        [DataRow(18, "teleport(1,149,42,10->148,63)")]
        public async Task TheIslandsOfTheFarmHaveAWayBack(int lever, string teleport)
        {
            var script = await LoadAsync("raid-chicken-king");
            var run = new RecordingRun { LockerLeft = 10 };

            script.OnButtonUsed(run, 1, lever);

            CollectionAssert.AreEqual(new[] { teleport }, run.Calls);
        }

        [TestMethod]
        public async Task OnlyReinforcementsJoinTheChickenKingsFight()
        {
            var script = await LoadAsync("raid-chicken-king");
            var run = new RecordingRun { Elapsed = TimeSpan.FromMinutes(5), PlayerCell = new Spot(10, 10) };

            script.OnRoomEntered(run, 2);

            CollectionAssert.AreEquivalent(new[] { 480.0, 600.0, 720.0, 900.0 }, run.Scheduled.Select(s => s.At.TotalSeconds).ToList());
            Assert.IsFalse(run.Summoned.Any(m => m.VNum == 416), "the miniatures in the traces were called by players");
            Assert.IsFalse(run.Summoned.Any(m => m.VNum == 390), "his landing skills lay the eggs");
            var before = run.Summoned.Count;
            foreach (var reinforcement in run.Scheduled.OrderBy(s => s.At).ToList())
            {
                reinforcement.Step(run);
            }

            Assert.AreEqual(4, run.Scheduled.Count, "no fight seen so far tells what would follow");
            Assert.AreEqual(4, run.Calls.Count(c => c == "message(2,EnemiesReinforcements)"));
            CollectionAssert.AreEqual(
                Enumerable.Repeat((short)384, 12).Concat(Enumerable.Repeat((short)385, 12))
                    .Concat(Enumerable.Repeat((short)386, 8)).Concat(Enumerable.Repeat((short)387, 5)).ToList(),
                run.Summoned.Skip(before).Select(m => m.VNum).ToList());
            Assert.IsFalse(run.Summoned.Skip(before).Any(m => m.IsTarget));
        }

        [TestMethod]
        [DataRow(35, 92, 385, 5)]
        [DataRow(25, 44, 385, 5)]
        [DataRow(70, 22, 386, 3)]
        [DataRow(128, 11, 386, 3)]
        [DataRow(155, 67, 387, 3)]
        [DataRow(118, 35, 386, 4)]
        [DataRow(145, 164, 386, 6)]
        public async Task AGamecockCallsItsPackAroundWhereItStandsByThen(int x, int y, int called, int count)
        {
            var script = await LoadAsync("raid-chicken-king");
            var run = new RecordingRun();
            script.OnFirstEnter(run);
            var gamecock = run.Summoned.Single(m => m.VNum == 387 && m.At == new Spot((short)x, (short)y));
            var before = run.Summoned.Count;

            gamecock.OnHpBelow!.Single().Step(run, new Spot(60, 70));

            var pack = run.Summoned.Skip(before).ToList();
            Assert.AreEqual(count, pack.Count);
            Assert.IsTrue(pack.All(m => m.VNum == called && !m.IsTarget && m.Strength == null));
            Assert.IsTrue(pack.All(m => Math.Abs(m.At.X - 60) <= 10 && Math.Abs(m.At.Y - 70) <= 10));
        }

        [TestMethod]
        [DataRow(2, 50, 139, 7)]
        [DataRow(5, 151, 72, 6)]
        public async Task AFarmLeversPackComesInBesideTheLever(int lever, int x, int y, int count)
        {
            var script = await LoadAsync("raid-chicken-king");
            var run = new RecordingRun();
            script.OnFirstEnter(run);
            var before = run.Summoned.Count;

            script.OnButtonUsed(run, 1, lever);

            var pack = run.Summoned.Skip(before).ToList();
            Assert.AreEqual(count, pack.Count);
            Assert.IsTrue(pack.All(m => m.VNum == 384 && m.Strength?.MaxHp == 900));
            Assert.IsTrue(pack.All(m => Math.Abs(m.At.X - x) <= 2 && Math.Abs(m.At.Y - y) <= 2));
        }

        [TestMethod]
        public async Task TheCastraRaidWaitsForTwentyTwoMarkedDustDeathsAndSixLevers()
        {
            var script = await LoadAsync("raid-castra");
            var run = new RecordingRun();

            script.OnFirstEnter(run);

            Assert.AreEqual(15, script.Definition.StartX);
            Assert.AreEqual(172, script.Definition.StartY);
            CollectionAssert.AreEqual(new short[] { 2501, 2502 }, script.Definition.Rooms.Select(r => r.VNum).ToArray());
            CollectionAssert.IsSubsetOf(new[] { "clock(120m)", "targetLocker(1,22)", "monsterLocker(2,1,285)" }, run.Calls);
            Assert.AreEqual(6, run.Calls.Count(c => c.StartsWith("button(1,")));
            Assert.AreEqual(22, run.Summoned.Count(m => m.IsTarget && m.VNum == 245));
            Assert.AreEqual(26, run.Summoned.Count(m => m.VNum == 245));
            Assert.IsTrue(run.Summoned.Single(m => m.VNum == 285).IsBoss);
        }

        [TestMethod]
        public async Task OnlyTheSecondFifthAndSixthCastraLeversCallMonsters()
        {
            var script = await LoadAsync("raid-castra");
            var run = new RecordingRun();
            script.OnFirstEnter(run);
            var before = run.Summoned.Count;

            for (var lever = 1; lever <= 6; lever++)
            {
                script.OnButtonUsed(run, 1, lever);
            }

            var called = run.Summoned.Skip(before).ToList();
            Assert.AreEqual(30, called.Count(m => m.VNum == 245));
            Assert.AreEqual(80, called.Count(m => m.VNum is 259 or 263));
            Assert.AreEqual(10, called.Count(m => m.VNum == 276));
            Assert.AreEqual(120, called.Count);
        }

        [TestMethod]
        public async Task DarkCastraThrowsHerLootWhereSheFellAsTheRaidIsWon()
        {
            var script = await LoadAsync("raid-castra");
            var run = new RecordingRun();

            script.OnMonsterKilled(run, 1, 245);
            script.OnMonsterKilled(run, 2, 285);

            CollectionAssert.AreEqual(new[] { "succeed" }, run.Calls);
            AssertLoot(run, 2, 285, 13261, 5000, 6000);
        }

        [TestMethod]
        public async Task TheRobberGangHideoutAndPassEachWaitForTwoCommandersAndTheirCountingLevers()
        {
            var script = await LoadAsync("raid-robber-gang");
            var run = new RecordingRun();

            script.OnFirstEnter(run);

            Assert.AreEqual(52, script.Definition.StartX);
            Assert.AreEqual(131, script.Definition.StartY);
            CollectionAssert.AreEqual(new short[] { 2591, 2592, 2593 }, script.Definition.Rooms.Select(r => r.VNum).ToArray());
            CollectionAssert.IsSubsetOf(new[] { "clock(60m)", "targetLocker(1,2)", "targetLocker(2,2)", "monsterLocker(3,1,1028)" }, run.Calls);
            CollectionAssert.AreEqual(new[] { (1, 2, true), (2, 1, true), (2, 3, true), (3, 2, true) }, run.Portals);
            Assert.AreEqual(8, run.Calls.Count(c => c.StartsWith("button(1,")));
            Assert.AreEqual(9, run.Calls.Count(c => c.StartsWith("button(2,")));
            Assert.AreEqual(4 + 6, run.Decoys.Count);
            Assert.AreEqual(7, script.Definition.Objectives.Single(o => o.Kind == ObjectiveKind.UseObject).Count);
            CollectionAssert.AreEquivalent(new short[] { 1356, 1357, 1358, 1359 },
                run.Summoned.Where(m => m.IsTarget).Select(m => m.VNum).ToArray());
            Assert.IsTrue(run.Summoned.Where(m => m.IsTarget).All(m => m.OnHpBelow is [{ Percent: 50 }]));
            Assert.AreEqual(91 + 108 + 5, run.Summoned.Count);
            Assert.IsTrue(run.Summoned.Single(m => m.VNum == 1028).IsBoss);
        }

        [TestMethod]
        public async Task ACommanderCallsSevenMenAtHalfHp()
        {
            var script = await LoadAsync("raid-robber-gang");
            var run = new RecordingRun();
            script.OnFirstEnter(run);
            var garton = run.Summoned.Single(m => m.VNum == 1359);
            run.Summoned.Clear();

            garton.OnHpBelow![0].Step(run, garton.At);

            Assert.AreEqual(7, run.Summoned.Count(m => m.VNum == 1355));
        }

        [TestMethod]
        public async Task TheHideoutDoorOpensOnlyOnceItsCommandersAndFourCountingLeversAreDone()
        {
            var script = await LoadAsync("raid-robber-gang");
            var run = new RecordingRun { LockerLeft = 1 };
            for (var lever = 1; lever <= 4; lever++)
            {
                run.ButtonsOn.Add(lever);
            }

            script.OnButtonUsed(run, 1, 4);
            Assert.IsFalse(run.Calls.Contains("unlock(1->2)"), "a commander still standing keeps the door shut");
            run.Calls.Clear();

            run.LockerLeft = 0;
            script.OnRoomCleared(run, 1);

            CollectionAssert.AreEqual(new[] { "unlock(1->2)", "message(ADoorHasOpened)" }, run.Calls);
        }

        [TestMethod]
        public async Task TheDecoysOfThePassAreNotNeededAndItsDoorOpensTheWayBackToo()
        {
            var script = await LoadAsync("raid-robber-gang");
            var run = new RecordingRun();
            for (var decoy = 4; decoy <= 9; decoy++)
            {
                run.ButtonsOn.Add(decoy);
            }

            script.OnRoomCleared(run, 2);
            Assert.IsFalse(run.Calls.Contains("unlock(2->3)"), "a counting lever is still up");

            run.ButtonsOn.UnionWith([1, 2, 3]);
            script.OnRoomCleared(run, 2);

            CollectionAssert.AreEqual(new[] { "unlock(2->3)", "unlock(2->1)", "message(ADoorHasOpened)" }, run.Calls);
        }

        [TestMethod]
        [DataRow(1, 1, 1353, 12)]
        [DataRow(1, 2, 1355, 10)]
        [DataRow(1, 3, 1354, 10)]
        [DataRow(1, 4, 0, 0)]
        [DataRow(1, 5, 1354, 5)]
        [DataRow(2, 2, 1354, 15)]
        [DataRow(2, 5, 1355, 7)]
        [DataRow(2, 9, 0, 0)]
        public async Task EachRobberGangLeverCallsItsOwnWave(int room, int lever, int vNum, int count)
        {
            var run = new RecordingRun();

            (await LoadAsync("raid-robber-gang")).OnButtonUsed(run, room, lever);

            Assert.AreEqual(count, run.Summoned.Count);
            Assert.IsTrue(run.Summoned.All(m => m.VNum == vNum));
        }

        [TestMethod]
        [DataRow(1, 0)]
        [DataRow(2, 1)]
        [DataRow(3, 4)]
        [DataRow(4, 0)]
        [DataRow(6, 4)]
        [DataRow(8, 2)]
        public async Task AssassinsComeOutOfHidingAsTheHideoutsMonstersFall(int kills, int assassins)
        {
            var run = new RecordingRun();
            run.Kills[1] = kills;

            (await LoadAsync("raid-robber-gang")).OnMonsterKilled(run, 1, 1352);

            Assert.AreEqual(assassins, run.Summoned.Count(m => m.VNum == 1353));
        }

        [TestMethod]
        [DataRow("raid-mother-cuby", 2, "bringEveryone(1->2,26,40)")]
        [DataRow("raid-ginseng", 2, "bringEveryone(1->2,31,57)")]
        [DataRow("raid-castra", 2, "bringEveryone(1->2,21,58)")]
        [DataRow("raid-chicken-king", 2, "bringEveryone(1->2,17,35)")]
        [DataRow("raid-draco", 2, "bringEveryone(1->2,21,41)")]
        [DataRow("raid-robber-gang", 2, "bringEveryone(1->2,30,117)")]
        [DataRow("raid-robber-gang", 3, "bringEveryone(2->3,63,29)")]
        public async Task TheTeamFollowsItsFirstMemberThroughEachRaidDoor(string raid, int room, string brought)
        {
            var run = new RecordingRun();

            (await LoadAsync(raid)).OnRoomEntered(run, room);

            Assert.AreEqual(brought, run.Calls.Single(call => call.StartsWith("bringEveryone")));
        }

        [TestMethod]
        [DataRow("raid-ginseng", 1, "teleport(1,113,145,10->24,172)")]
        [DataRow("raid-ginseng", 6, "teleport(1,142,168,10->158,117)")]
        [DataRow("raid-ginseng", 10, "teleport(1,121,129,10->123,14)")]
        [DataRow("raid-castra", 1, "teleport(1,15,119,10->22,65)")]
        [DataRow("raid-castra", 3, "teleport(1,76,29,10->75,120)")]
        [DataRow("raid-robber-gang", 4, "teleport(1,78,62,10->150,146)")]
        [DataRow("raid-robber-gang", 8, "teleport(1,49,207,10->112,202)")]
        public async Task SomeOrdinaryLeversSendWhoeverStandsByThemElsewhere(string raid, int lever, string teleport)
        {
            var run = new RecordingRun();

            (await LoadAsync(raid)).OnButtonUsed(run, 1, lever);

            CollectionAssert.Contains(run.Calls, teleport);
        }

        [TestMethod]
        public async Task IbrahimsMenComeEveryThirtySeconds()
        {
            var script = await LoadAsync("raid-robber-gang");
            var run = new RecordingRun { Elapsed = TimeSpan.FromSeconds(300) };

            script.OnRoomEntered(run, 3);
            run.Elapsed = TimeSpan.FromSeconds(330);
            run.Scheduled[0].Step(run);

            CollectionAssert.AreEqual(new[] { TimeSpan.FromSeconds(330), TimeSpan.FromSeconds(360) }, run.Scheduled.Select(s => s.At).ToArray());
            CollectionAssert.Contains(run.Calls, "message(3,EnemiesReinforcements)");
            CollectionAssert.AreEquivalent(new short[] { 1352, 1352, 1353, 1353, 1354, 1354, 1355, 1355 },
                run.Summoned.Select(m => m.VNum).ToArray());
        }

        [TestMethod]
        public async Task IbrahimThrowsHisLootWhereHeFellAsTheRaidIsWon()
        {
            var script = await LoadAsync("raid-robber-gang");
            var run = new RecordingRun();

            script.OnMonsterKilled(run, 3, 1360);
            script.OnMonsterKilled(run, 3, 1028);

            CollectionAssert.AreEqual(new[] { "succeed" }, run.Calls);
            AssertLoot(run, 3, 1028, 13264, 19000, 20000);
        }

        [TestMethod]
        [DataRow("raid-ginseng", 7, 12)]
        [DataRow("raid-grenigas", 5, 0)]
        [DataRow("raid-robber-gang", 7, 10)]
        public async Task TheRaidWindowCountsTheLeversThatHoldADoor(string raid, int counted, int decoys)
        {
            var script = await LoadAsync(raid);
            var run = new RecordingRun();

            script.OnFirstEnter(run);

            Assert.AreEqual(counted, script.Definition.Objectives.Single(o => o.Kind == ObjectiveKind.UseObject).Count);
            Assert.AreEqual(decoys, run.Decoys.Count);
            Assert.AreEqual(counted + decoys, run.Buttons.Count);
            Assert.AreEqual(25, script.Definition.RaidHudValue);
        }

        [TestMethod]
        public async Task PullingTheGlacerusLeverOpensTheDen()
        {
            var script = await LoadAsync("raid-glacerus");
            var run = new RecordingRun();
            run.ButtonsOn.Add(1);

            script.OnButtonUsed(run, 1, 1);
            script.OnMonsterKilled(run, 2, 2049);

            CollectionAssert.AreEqual(new[] { "unlock(1->2)", "succeed" }, run.Calls);
        }

        [TestMethod]
        public async Task TheLordDracoRaidOpensOnALeverWithHimWaitingInHisLair()
        {
            var script = await LoadAsync("raid-draco");
            var run = new RecordingRun();

            script.OnFirstEnter(run);
            script.OnButtonUsed(run, 1, 1);

            Assert.AreEqual(16, script.Definition.Id);
            Assert.AreEqual((short)2034, script.Definition.BossVNum);
            CollectionAssert.AreEqual(new[]
            {
                "clock(60m)", "monsterLocker(2,1,2034)", "portal(1->2,locked)", "portal(2->1,locked)",
                "button(1,1,16,19,1000,1045,False)", "summon(2,2034)", "unlock(1->2)", "message(ADoorHasOpened)"
            }, run.Calls);
            var draco = run.Summoned.Single();
            Assert.IsTrue(draco.IsBoss);
            Assert.AreEqual(new Spot(22, 13), draco.At);
            CollectionAssert.AreEqual(new short[] { 1224, 1225 }, draco.OrderedSkills?.ToArray());
            Assert.AreEqual(new SkillSounds(1719, 1720), draco.Sounds?[1223]);
            Assert.AreEqual(new SkillSounds(1722, 1723), draco.Sounds?[1224]);
            Assert.AreEqual(new SkillSounds(1432), draco.Sounds?[1226]);
        }

        [TestMethod]
        public async Task LordDracoLeapsOnceTheTeamHasBeenInHisLairAWhile()
        {
            var script = await LoadAsync("raid-draco");
            var run = new RecordingRun { Elapsed = TimeSpan.FromSeconds(100) };

            script.OnRoomEntered(run, 1);
            Assert.AreEqual(0, run.Scheduled.Count);
            script.OnRoomEntered(run, 2);

            Assert.AreEqual(TimeSpan.FromSeconds(125.5), run.Scheduled.Single().At);
        }

        [TestMethod]
        public async Task ALeapBringsFireballsSummonsAMarkAndALandingThenTheNextLeap()
        {
            var script = await LoadAsync("raid-draco");
            var run = new RecordingRun();
            script.OnRoomEntered(run, 2);
            run.Calls.Clear();

            RunScheduled(run);

            CollectionAssert.AreEqual(new[] { "leap(2,2034,1224)" }, run.Calls);
            CollectionAssert.AreEqual(new[] { 27.5, 29.5, 32.5, 34.15, 50.8 }, run.Scheduled.Select(s => s.At.TotalSeconds).ToArray());

            run.Calls.Clear();
            var steps = run.Scheduled.ToList();
            run.Scheduled.Clear();
            foreach (var (_, step) in steps.Take(4))
            {
                step(run);
            }

            CollectionAssert.AreEqual(new[]
            {
                $"summon(2,{string.Join(",", Enumerable.Repeat(2048, 20))})",
                $"summon(2,{string.Join(",", Enumerable.Repeat(2043, 10).Concat(Enumerable.Repeat(2044, 10)))})",
                "mark(2,2034,4431)", "land(2,2034)", "cast(2,2034,1226)"
            }, run.Calls);
            Assert.AreEqual(40, run.RandomCellRooms.Count(room => room == 2));
        }

        [TestMethod]
        public async Task LordDracosSummonsComeBackOnlyOnceTheLastOnesAreAllDown()
        {
            var script = await LoadAsync("raid-draco");
            var run = new RecordingRun();
            script.OnRoomEntered(run, 2);
            RunScheduled(run);
            var first = run.Scheduled.ToList();
            run.Scheduled.Clear();
            first[1].Step(run);
            var summons = run.Summoned.ToList();

            first[4].Step(run);
            var second = run.Scheduled.ToList();
            run.Scheduled.Clear();
            run.Summoned.Clear();
            second[1].Step(run);
            Assert.AreEqual(0, run.Summoned.Count);

            foreach (var summon in summons)
            {
                summon.OnDeath?.Invoke(run);
            }

            second[1].Step(run);
            Assert.AreEqual(20, run.Summoned.Count);
        }

        [TestMethod]
        public async Task LordDracoThrowsHisLootWhereHeFellAsTheRaidIsWon()
        {
            var script = await LoadAsync("raid-draco");
            var run = new RecordingRun();

            script.OnMonsterKilled(run, 2, 2048);
            script.OnMonsterKilled(run, 2, 2034);

            CollectionAssert.AreEqual(new[] { "succeed" }, run.Calls);
            var (items, gold) = ThrownAfterTheWin(run, 2, 2034);
            Assert.AreEqual(32, items.Sum(p => p.Piles));
            CollectionAssert.AreEqual(new[] { new ItemPile(1046, 8, 20000) }, gold);
            Assert.AreEqual(2522, script.Definition.SpecialItems.Single().VNum);
        }

        private static void RunScheduled(RecordingRun run)
        {
            var steps = run.Scheduled.ToList();
            run.Scheduled.Clear();
            foreach (var (at, step) in steps)
            {
                run.Elapsed = at;
                step(run);
            }
        }

        [TestMethod]
        public async Task ABrokenScriptSaysSoAtLoad()
        {
            var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            Directory.CreateDirectory(dir);
            await File.WriteAllTextAsync(Path.Combine(dir, "broken.csx"), "this is not C#;");

            var ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
                () => new CsxInstanceScriptLoader(dir).LoadAsync("broken"));

            StringAssert.Contains(ex.Message, "did not compile");
        }

        [TestMethod]
        public async Task AScriptFixedAfterAFailedLoadLoadsOnTheNextTry()
        {
            var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, "fixed.csx");
            await File.WriteAllTextAsync(path, "this is not C#;");
            var loader = new CsxInstanceScriptLoader(dir);
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => loader.LoadAsync("fixed"));

            await File.WriteAllTextAsync(path, "public class Fixed : InstanceScript; return new Fixed();");

            Assert.IsNotNull(await loader.LoadAsync("fixed"));
        }

        [TestMethod]
        [DataRow("../outside")]
        [DataRow("sub/inside")]
        [DataRow("..")]
        [DataRow("")]
        public async Task OnlyScriptsDirectlyInTheFolderAreLoaded(string name)
        {
            var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            var dir = Path.Combine(root, "instances");
            Directory.CreateDirectory(Path.Combine(dir, "sub"));
            const string valid = "class S : InstanceScript { } return new S();";
            await File.WriteAllTextAsync(Path.Combine(root, "outside.csx"), valid);
            await File.WriteAllTextAsync(Path.Combine(dir, "sub", "inside.csx"), valid);

            await Assert.ThrowsExactlyAsync<ArgumentException>(
                () => new CsxInstanceScriptLoader(dir).LoadAsync(name));
        }

        [TestMethod]
        public async Task CompilingIsPaidOnceThenCached()
        {
            var loader = Loader();
            var first = await loader.LoadAsync("timespace-sample");
            var second = await loader.LoadAsync("timespace-sample");

            Assert.AreSame(first, second);
        }

        [TestMethod]
        [DataRow("act4-morcos", (short)563, (short)882)]
        [DataRow("act4-hatus", (short)577, (short)185)]
        [DataRow("act4-calvina", (short)629, (short)942)]
        [DataRow("act4-berios", (short)624, (short)999)]
        public async Task AGlacernonRaidOpensItsBossDoorAtHalfTime(string name, short boss, short gift)
        {
            var script = await LoadAsync(name);
            var run = new RecordingRun();

            script.OnFirstEnter(run);

            Assert.AreEqual("clock(60m)", run.Calls.First());
            Assert.AreEqual($"summon(2,{boss})", run.Calls.Last());
            Assert.AreEqual(30d, run.Scheduled.Min(s => s.At.TotalMinutes));
            Assert.AreEqual(21, run.Scheduled.Count);
            Assert.AreEqual(60, script.Definition.LevelMinimum);
            Assert.AreEqual(gift, script.Definition.GiftItems.Single().VNum);
            Assert.AreEqual(50, script.Definition.GiftItems.Single().Design);

            run.Calls.Clear();
            run.Scheduled.First(s => s.At == TimeSpan.FromMinutes(30)).Step(run);
            Assert.IsTrue(run.Calls.Contains("portal(1->2,open)"));
        }

        [TestMethod]
        [DataRow("act4-morcos", 40, 177)]
        [DataRow("act4-hatus", 14, 6)]
        [DataRow("act4-calvina", 26, 7)]
        [DataRow("act4-berios", 17, 17)]
        public async Task AGlacernonRaidOpensAWayBackOnItsStartCell(string name, int x, int y)
        {
            var script = await LoadAsync(name);
            var run = new RecordingRun();

            script.OnFirstEnter(run);

            Assert.IsTrue(run.Calls.Contains($"wayout(1,{x},{y})"));
            Assert.AreEqual(x, script.Definition.StartX);
            Assert.AreEqual(y, script.Definition.StartY);
        }

        [TestMethod]
        [DataRow("act4-calvina", "770,770,770,771,771,771")]
        [DataRow("act4-berios", "780,781,782,782,783,783")]
        public async Task CalvinaAndBeriosSendPlayersAndGuardsToRandomBossRoomCells(string name, string guards)
        {
            var script = await LoadAsync(name);
            var run = new RecordingRun();
            script.OnFirstEnter(run);
            run.Calls.Clear();
            run.Summoned.Clear();

            foreach (var step in run.Scheduled.Where(s => s.At <= TimeSpan.FromSeconds(1890)).ToList())
            {
                step.Step(run);
            }

            CollectionAssert.Contains(run.Calls, $"summon(2,{guards})");
            Assert.AreEqual(12 + 1, run.RandomCellRooms.Count(room => room == 2));
            Assert.AreEqual(12, run.Summoned.Select(m => m.At).Distinct().Count());
        }

        [TestMethod]
        public async Task AGlacernonRaidReachedLateKeepsOnlyTheGuardsStillToCome()
        {
            var script = await LoadAsync("act4-hatus");
            var run = new RecordingRun { Elapsed = TimeSpan.FromMinutes(45) };

            script.OnFirstEnter(run);

            Assert.AreEqual("clock(15m)", run.Calls.First());
            Assert.IsTrue(run.Scheduled.All(s => s.At >= TimeSpan.FromMinutes(45) || s.At == TimeSpan.FromMinutes(30)));
        }

        [TestMethod]
        public async Task TheGlacernonRaidBossThrowsItsLootAndEndsTheRaid()
        {
            var script = await LoadAsync("act4-morcos");
            var run = new RecordingRun();

            script.OnMonsterKilled(run, 2, 562);
            Assert.AreEqual(0, run.Calls.Count);
            script.OnMonsterKilled(run, 2, 563);

            CollectionAssert.AreEqual(new[] { "message(CongratulationsKilledTheBoss)", "throw(2,5)", "succeed" }, run.Calls);
        }
    }
}
