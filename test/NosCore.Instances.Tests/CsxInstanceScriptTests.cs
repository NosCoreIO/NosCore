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

        public void Summon(int room, params MonsterSpawn[] monsters)
        {
            Summoned.AddRange(monsters);
            Calls.Add($"summon({room},{string.Join(",", monsters.Select(m => m.VNum))})");
        }

        public void Hunt(int room, short vNum) => Calls.Add($"hunt({room},{vNum})");

        public void Dismiss(int room, short vNum) => Calls.Add($"dismiss({room},{vNum})");

        public void Dismiss(int room) => Calls.Add($"dismiss({room})");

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

        public void Dialog(int room, int dialog)
        {
            Dialogs.Add((room, dialog));
            Calls.Add($"dialog({room},{dialog})");
        }

        public void SetMonsterLocker(int room, short count) => Calls.Add($"monsterLocker({room},{count})");

        public void SetMonsterLocker(int room, short count, short countedVNum) =>
            Calls.Add($"monsterLocker({room},{count},{countedVNum})");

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

        public void PlaceButton(int room, int button, Spot at, short offVNum, short onVNum, bool toggles = false, ButtonKind kind = ButtonKind.Lever)
        {
            Buttons.Add((room, button));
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

        public void TeleportRandomPlayers(int room, short count, Spot to, Game18NConstString? says = null, bool withMates = false) =>
            Calls.Add((says is { } line
                ? $"teleportRandom({room},{count}->{to.X},{to.Y},{line})"
                : $"teleportRandom({room},{count}->{to.X},{to.Y})") + (withMates ? "+mates" : ""));

        public void Devour(int room, short vNum, short count, Spot to, int dialog, short card) =>
            Calls.Add($"devour({room},{vNum},{count}->{to.X},{to.Y},{dialog},{card})");

        public void CloseDevour(int room, Spot at, short radius) =>
            Calls.Add($"closeDevour({room},{at.X},{at.Y},{radius})");

        public IDictionary<string, object> State { get; } = new Dictionary<string, object>();

        public void Cast(int room, short vNum, short skill, Spot? spared = null) =>
            Calls.Add(spared is { } cell ? $"cast({room},{vNum},{skill},{cell.X},{cell.Y})" : $"cast({room},{vNum},{skill})");

        public void Heal(int room, short vNum) => Calls.Add($"heal({room},{vNum})");

        public void ForbidSkill(int room, short skillVNum) => Calls.Add($"forbid({room},{skillVNum})");

        public List<(int Room, short VNum, short Skill, TimeSpan For)> Rested { get; } = new();

        public void RestSkill(int room, short vNum, short skill, TimeSpan rest) => Rested.Add((room, vNum, skill, rest));

        public void BringEveryone(int fromRoom, int toRoom, Spot to) => Calls.Add($"bringEveryone({fromRoom},{toRoom},{to.X},{to.Y})");

        public void SendOut(int room, Spot from, short radius) => Calls.Add($"sendOut({room},{from.X},{from.Y},{radius})");

        public void AddLives(short lives) => Calls.Add($"lives({lives})");

        public void HideSafeCircle(int room, Spot at) => Calls.Add($"hideCircle({room},{at.X},{at.Y})");

        public void OpenSafeCircle(int room) => Calls.Add($"openCircle({room})");

        public void CloseSafeCircle(int room) => Calls.Add($"closeCircle({room})");

        public void ClearSafeCircle(int room) => Calls.Add($"clearCircle({room})");

        public void Say(int room, short vNum, Game18NConstString line) => Calls.Add($"say({room},{vNum},{line})");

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

        public void CompleteKillAll() => Calls.Add("killedAll");

        public void Succeed() => Calls.Add("succeed");

        public void Fail() => Calls.Add("fail");
    }

    [TestClass]
    public class CsxInstanceScriptTests
    {
        private static CsxInstanceScriptLoader Loader() =>
            new(Path.Combine(AppContext.BaseDirectory, "instances"));

        private static async Task<IInstanceScript> LoadAsync(string name) =>
            await Loader().LoadAsync(name) ?? throw new AssertFailedException($"{name}.csx did not load.");

        [TestMethod]
        public async Task AScriptThatDoesNotExistLoadsAsNothing()
        {
            Assert.IsNull(await Loader().LoadAsync("no-such-script"));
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
            var run = new RecordingRun();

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
        public async Task TheShipBringsTheCaptainAboardAndOnlyHim()
        {
            var room = (await LoadAsync("act4-ship")).Definition.Rooms.Single();

            Assert.AreEqual(148, room.VNum);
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
        public async Task TheArenaGivesFifteenSecondsBeforeTheFirstBout()
        {
            var script = await LoadAsync("talent-arena");
            var run = new RecordingRun();

            script.OnFirstEnter(run);

            CollectionAssert.AreEqual(new[] { "countdown(1,15s)" }, run.Calls);
            Assert.AreEqual(TimeSpan.FromSeconds(15), run.Scheduled.Single().At);
            Assert.AreEqual(2, script.Definition.Sides.Count);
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

            CollectionAssert.AreEqual(new[] { "countdown(1,15s)", "call(1,True)", "countdown(1,305s)", "open(1)" }, run.Calls);
            Assert.AreEqual(TimeSpan.FromSeconds(20), run.Elapsed);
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

            Assert.AreEqual(TimeSpan.FromSeconds(20), run.Elapsed);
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

            Assert.AreEqual(TimeSpan.FromSeconds(15 + 305), run.Elapsed);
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

            CollectionAssert.AreEqual(new[] { "countdown(1,15s)", "call(1,False)", "succeed" }, run.Calls);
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
                "button(1,4,86,15,1137,1138,False)", "button(1,5,109,139,1137,1138,False)"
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
        [DataRow(4, "teleport(1,86,15,4->132,152)")]
        [DataRow(5, "teleport(1,109,139,4->82,22)")]
        public async Task ATeleportLeverMovesWhoeverPullsIt(int lever, string teleport)
        {
            var script = await LoadAsync("raid-mother-cuby");
            var run = new RecordingRun { LockerLeft = 11 };

            script.OnButtonUsed(run, 1, lever);

            CollectionAssert.AreEqual(new[] { teleport }, run.Calls);
        }

        [TestMethod]
        public async Task JellyWavesComeEveryTwentySecondsAfterTheFirstHalfMinuteInTheSquare()
        {
            var script = await LoadAsync("raid-mother-cuby");
            var run = new RecordingRun { Elapsed = TimeSpan.FromMinutes(5) };

            script.OnRoomEntered(run, 1);
            Assert.AreEqual(0, run.Scheduled.Count);
            script.OnRoomEntered(run, 2);

            var times = run.Scheduled.Select(s => s.At).OrderBy(t => t).ToList();
            Assert.AreEqual(TimeSpan.FromSeconds(330), times[0]);
            Assert.AreEqual(TimeSpan.FromSeconds(350), times[1]);
            Assert.IsTrue(times[^1] < TimeSpan.FromMinutes(40));
            run.Scheduled[0].Step(run);
            Assert.AreEqual(32, run.Summoned.Count);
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

        [TestMethod]
        public async Task MotherCubyThrowsHerLootAsTheRaidIsWon()
        {
            var script = await LoadAsync("raid-mother-cuby");
            var run = new RecordingRun();

            script.OnMonsterKilled(run, 1, 283);
            script.OnMonsterKilled(run, 2, 282);

            CollectionAssert.AreEqual(new[] { "throw(2,41)", "succeed" }, run.Calls);
        }

        [TestMethod]
        [DataRow("raid-mother-cuby", 0, 1127, 30, 49, 4684)]
        [DataRow("raid-ginseng", 1, 1128, 40, 59, 4685)]
        [DataRow("raid-castra", 2, 1129, 50, 69, 4686)]
        [DataRow("raid-chicken-king", 5, 1195, 65, 99, 4689)]
        [DataRow("raid-glacerus", 17, 5512, 80, 99, 4772)]
        [DataRow("raid-grenigas", 15, 5922, 85, 99, 4698)]
        [DataRow("raid-zenas", 23, 5883, 85, 99, 9844)]
        [DataRow("raid-erenia", 24, 5882, 85, 99, 9845)]
        [DataRow("raid-fafnir", 26, 5857, 85, 99, 4775)]
        public async Task EachRaidIsOpenedByItsOwnSeal(string name, int raid, int seal, int minimum, int maximum, int box)
        {
            var definition = (await LoadAsync(name)).Definition;

            Assert.AreEqual(raid, definition.Id);
            Assert.AreEqual(seal, definition.RequiredItems.Single().VNum);
            Assert.AreEqual(minimum, definition.LevelMinimum);
            Assert.AreEqual(maximum, definition.LevelMaximum);
            Assert.AreEqual(box, definition.GiftItems.Single().VNum);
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

            Assert.AreEqual("message(ZenasFirstTestWillStart)", run.Calls[6]);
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

        [TestMethod]
        public async Task LuciferFallingClearsTheGuardsAndLeadsToThePrayer()
        {
            var script = await LoadAsync("raid-zenas");
            var run = new RecordingRun { Elapsed = TimeSpan.FromSeconds(90) };

            script.OnMonsterKilled(run, 1, 2553);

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
            var script = await LoadAsync("raid-zenas");
            var run = new RecordingRun { Elapsed = TimeSpan.FromSeconds(90) };
            script.OnMonsterKilled(run, 1, 2553);
            run.Elapsed = TimeSpan.FromSeconds(120);
            run.Scheduled[1].Step(run);
            run.Scheduled.RemoveRange(0, 2);

            CollectionAssert.IsSubsetOf(new[] { "npcs(1,2550,2551,2549)", "npcs(1,2505,2505,2505,2505,2505,2505,2505)", "roomClock(1,60s)" }, run.Calls);
            Assert.IsTrue(run.SummonedNpcs.Where(n => n.VNum is 2505 or 2549).All(n => n.IsAlly));
            Assert.IsFalse(run.SummonedNpcs.Single(n => n.VNum == 2550).IsAlly);
            Assert.AreEqual(Game18NConstString.ProtectMeDuringPrayer, run.SummonedNpcs.Single(n => n.VNum == 2550).Says);
            CollectionAssert.AreEqual(new[] { 126, 134, 142, 150, 158, 166, 174, 180, 186 },
                run.Scheduled.Select(s => (int)s.At.TotalSeconds).ToList());

            run.Calls.Clear();
            foreach (var (_, step) in run.Scheduled)
            {
                step(run);
            }

            Assert.AreEqual(7, run.Calls.Count(c => c == "summon(1,2506,2507,2508)"));
            CollectionAssert.AreEqual(new[] { "stopRoomClock(1)", "message(ZenasAllTestPassed)", "teamPortal(1,160,203->159,170)" },
                run.Calls.TakeLast(3).ToList());
        }

        [TestMethod]
        public async Task KillingZenasThrowsTheLootAndWinsTheRaid()
        {
            var run = new RecordingRun();

            (await LoadAsync("raid-zenas")).OnMonsterKilled(run, 1, 2504);

            CollectionAssert.AreEqual(new[] { "throw(1,11)", "succeed" }, run.Calls);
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

            CollectionAssert.AreEqual(new[] { "clock(60m)", "roomClock(1,1200s)", "monsterLocker(1,1,2514)" }, run.Calls.Take(3).ToList());
            Assert.IsTrue(run.Summoned.Single(m => m.VNum == 2514).IsBoss);
            Assert.AreEqual(5, run.Summoned.Count(m => m.VNum == 2555));
            Assert.AreEqual(72, run.Summoned.Count(m => m.VNum is >= 2516 and <= 2519));
            Assert.IsTrue(run.SummonedNpcs.Single(n => n.VNum == 2535).IsAlly);
            CollectionAssert.AreEqual(new[] { TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30) }, run.Scheduled.Select(s => s.At).ToList());

            run.Scheduled[0].Step(run);
            run.Scheduled[1].Step(run);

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
            run.Scheduled[1].Step(run);
            var ambush = run.Summoned.Where(m => m.VNum != 2555 && m.OnDeath != null).ToList();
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
            var run = new RecordingRun { Elapsed = TimeSpan.FromSeconds(116) };

            (await LoadAsync("raid-erenia")).OnMonsterKilled(run, 1, 2556);

            CollectionAssert.AreEqual(new[] { TimeSpan.FromSeconds(119), TimeSpan.FromSeconds(122) }, run.Scheduled.Select(s => s.At).ToList());
            run.Scheduled[0].Step(run);
            run.Elapsed = TimeSpan.FromSeconds(122);
            run.Scheduled[1].Step(run);
            Assert.AreEqual(TimeSpan.FromSeconds(128), run.Scheduled[2].At);
            run.Scheduled[2].Step(run);

            CollectionAssert.AreEqual(new[] { "teamPortal(1,236,169->220,128)", "summon(1,2552)", "summon(1,2516,2517,2518)" }, run.Calls);
        }

        [TestMethod]
        public async Task AmonFallingClearsTheGuardsStopsTheRedClockAndLeadsToErenia()
        {
            var run = new RecordingRun { Elapsed = TimeSpan.FromSeconds(143) };

            (await LoadAsync("raid-erenia")).OnMonsterKilled(run, 1, 2552);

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
            Assert.AreEqual("teleport(1,160,217,12->160,165)", run.Calls.Last());

            run.Scheduled[1].Step(run);
            CollectionAssert.AreEqual(new[] { "teleport(1,160,217,12->160,165)", "dismiss(1,2517)" }, run.Calls.TakeLast(2).ToList());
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
        public async Task KillingEreniaClearsTheHallThrowsTheLootAndWinsTheRaid()
        {
            var run = new RecordingRun();

            (await LoadAsync("raid-erenia")).OnMonsterKilled(run, 1, 2514);

            CollectionAssert.AreEqual(new[] { "dismiss(1)", "throw(1,12)", "succeed" }, run.Calls);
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

            Assert.AreEqual(0, run.Calls.Count);
        }

        [TestMethod]
        public async Task TheGinsengRaidPlacesItsLeversAndWaitsForItsEightMarkedGiantMandras()
        {
            var script = await LoadAsync("raid-ginseng");
            var run = new RecordingRun();

            script.OnFirstEnter(run);

            CollectionAssert.AreEqual(new[] { "clock(120m)", "portal(1->2,locked)", "targetLocker(1,8)", "monsterLocker(2,1,284)" },
                run.Calls.Take(4).ToList());
            Assert.AreEqual(19, run.Calls.Count(c => c.StartsWith("button(1,")));
            Assert.AreEqual(8, run.Summoned.Count(m => m.IsTarget));
            Assert.IsTrue(run.Summoned.Where(m => m.IsTarget).All(m => m.VNum == 161));
            Assert.IsTrue(run.Summoned.Single(m => m.VNum == 284).IsBoss);
        }

        [TestMethod]
        public async Task GinsengThrowsItsLootAsTheRaidIsWon()
        {
            var script = await LoadAsync("raid-ginseng");
            var run = new RecordingRun();

            script.OnMonsterKilled(run, 2, 284);

            CollectionAssert.AreEqual(new[] { "throw(2,40)", "succeed" }, run.Calls);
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
            Assert.AreEqual(12, run.Calls.Count(c => c.StartsWith("button(1,") && c.EndsWith(",1137,1138,True)")));
            Assert.AreEqual(10, run.Summoned.Count(m => m.IsTarget && m.VNum == 387));
            Assert.IsTrue(run.Summoned.Single(m => m.VNum == 388).IsBoss);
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

            Assert.AreEqual(1, run.Calls.Count(c => c == "unlock(1->2)"));
            Assert.AreEqual("message(ADoorHasOpened)", run.Calls[^1]);
        }

        [TestMethod]
        public async Task AChickenKingTeleportLeverMovesWhoeverStandsByIt()
        {
            var script = await LoadAsync("raid-chicken-king");
            var run = new RecordingRun { LockerLeft = 10 };

            script.OnButtonUsed(run, 1, 14);

            CollectionAssert.AreEqual(new[] { "teleport(1,76,145,4->68,140)" }, run.Calls);
        }

        [TestMethod]
        public async Task TheChickenKingLaysEggsThatHatchAndCallsReinforcementsEveryTwoMinutes()
        {
            var script = await LoadAsync("raid-chicken-king");
            var run = new RecordingRun { Elapsed = TimeSpan.FromMinutes(5) };

            script.OnRoomEntered(run, 2);

            var times = run.Scheduled.Select(s => s.At).OrderBy(t => t).ToList();
            Assert.AreEqual(TimeSpan.FromSeconds(306), times[0]);
            Assert.IsTrue(times[^1] < TimeSpan.FromMinutes(40));
            run.Scheduled.OrderBy(s => s.At).First().Step(run);
            Assert.AreEqual(4, run.Summoned.Count(m => m.VNum == 390 && m.Hatches == new Hatching(TimeSpan.FromSeconds(7), 383)));
            var reinforcement = run.Scheduled.First(s => s.At == TimeSpan.FromMinutes(8));
            reinforcement.Step(run);
            CollectionAssert.Contains(run.Calls, "message(2,EnemiesReinforcements)");
            Assert.AreEqual(12, run.Summoned.Count(m => m.VNum == 384));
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
        public async Task DarkCastraThrowsHerLootAsTheRaidIsWon()
        {
            var script = await LoadAsync("raid-castra");
            var run = new RecordingRun();

            script.OnMonsterKilled(run, 1, 245);
            script.OnMonsterKilled(run, 2, 285);

            CollectionAssert.AreEqual(new[] { "throw(2,44)", "succeed" }, run.Calls);
        }

        [TestMethod]
        public async Task PullingTheGlacerusLeverOpensTheDen()
        {
            var script = await LoadAsync("raid-glacerus");
            var run = new RecordingRun();

            script.OnButtonUsed(run, 1, 1);
            script.OnMonsterKilled(run, 2, 2049);

            CollectionAssert.AreEqual(new[] { "unlock(1->2)", "succeed" }, run.Calls);
        }

        // A run whose Fafnir has just devoured: the teeth come a little later, so their step is run here.
        private static async Task<(IInstanceScript Script, RecordingRun Run, List<MonsterSpawn> Teeth)> SwallowedAsync(int players = 4)
        {
            var script = await LoadAsync("raid-fafnir");
            var run = new RecordingRun { Players = players };
            script.OnFirstEnter(run);
            script.OnMonsterCast(run, 2, 2619, 1479);
            run.Scheduled.Single().Step(run);
            run.Scheduled.RemoveAt(0);
            var closedAgain = run.Scheduled.Single(s => s.At == TimeSpan.FromSeconds(1.1));
            run.Scheduled.Remove(closedAgain);
            closedAgain.Step(run);
            var teeth = run.Summoned.Where(m => m.VNum is >= 2624 and <= 2627).ToList();
            run.Calls.Clear();
            return (script, run, teeth);
        }

        [TestMethod]
        public async Task FafnirSwallowsHalfToAllButOnePlayerWithTheirPetsWhenHeDevours()
        {
            var script = await LoadAsync("raid-fafnir");
            var run = new RecordingRun { Players = 4 };
            script.OnFirstEnter(run);
            run.Calls.Clear();

            script.OnMonsterCast(run, 2, 2619, 1479);

            // Official 2026-12-18, four players: two or three swallowed, wherever they stood.
            CollectionAssert.Contains(new[] { "devour(2,2619,2->10,16,3150,641)", "devour(2,2619,3->10,16,3150,641)" }, run.Calls.Single());
            Assert.AreEqual(TimeSpan.FromSeconds(2.2), run.Scheduled.Single().At);
        }

        [TestMethod]
        public async Task FafnirsDialogClosesForTheSwallowedAsTheTeethComeAndOnceMoreASecondLater()
        {
            var script = await LoadAsync("raid-fafnir");
            var run = new RecordingRun { Players = 4 };
            script.OnFirstEnter(run);
            script.OnMonsterCast(run, 2, 2619, 1479);
            run.Calls.Clear();

            run.Scheduled.Single().Step(run);
            var closedAgain = run.Scheduled.Single(s => s.At == TimeSpan.FromSeconds(1.1));
            closedAgain.Step(run);

            Assert.AreEqual(2, run.Calls.Count(c => c == "closeDevour(2,10,16,20)"));
            Assert.AreEqual("closeDevour(2,10,16,20)", run.Calls[0]);
        }

        [TestMethod]
        public async Task TheTeethComeWithTheMouthsMinute()
        {
            var (_, run, teeth) = await SwallowedAsync();

            CollectionAssert.AreEqual(new short[] { 2627, 2626, 2625, 2624, 2624 }, teeth.Select(t => t.VNum).ToArray());
            Assert.IsTrue(teeth.All(t => !t.IsHostile));
            Assert.AreEqual(TimeSpan.FromSeconds(60), run.Scheduled.Single().At);
        }

        [TestMethod]
        public async Task AllFiveTeethGiveTheTeamFiveLivesAndSendThemBack()
        {
            var (_, run, teeth) = await SwallowedAsync();

            foreach (var tooth in teeth)
            {
                tooth.OnDeath!(run);
            }

            CollectionAssert.AreEqual(new[]
            {
                "stopRoomClock(2)", "dismiss(2,2627)", "dismiss(2,2626)", "dismiss(2,2625)", "dismiss(2,2624)",
                "lives(5)", "teleport(2,10,16,20->86,88)"
            }, run.Calls);
        }

        [TestMethod]
        public async Task ThreeTeethByTheEndOfTheMinuteSendTheTeamBackWithoutLives()
        {
            var (_, run, teeth) = await SwallowedAsync();
            teeth[0].OnDeath!(run);
            teeth[1].OnDeath!(run);
            teeth[2].OnDeath!(run);
            Assert.AreEqual(0, run.Calls.Count);

            run.Scheduled.Single().Step(run);

            CollectionAssert.Contains(run.Calls, "teleport(2,10,16,20->86,88)");
            CollectionAssert.DoesNotContain(run.Calls, "lives(5)");
            CollectionAssert.DoesNotContain(run.Calls, "heal(2,2619)");
        }

        [TestMethod]
        public async Task FewerThanThreeTeethHealFafnirAndHeKeepsThoseHeSwallowed()
        {
            var (_, run, teeth) = await SwallowedAsync();
            teeth[0].OnDeath!(run);
            teeth[1].OnDeath!(run);

            run.Scheduled.Single().Step(run);

            CollectionAssert.AreEqual(new[]
            {
                "stopRoomClock(2)", "dismiss(2,2627)", "dismiss(2,2626)", "dismiss(2,2625)", "dismiss(2,2624)",
                "heal(2,2619)", "message(2,ItsSoDelicious)"
            }, run.Calls);
            var (at, step) = run.Scheduled.Last();
            Assert.AreEqual(TimeSpan.FromSeconds(5), at);
            step(run);
            CollectionAssert.Contains(run.Calls, "sendOut(2,10,16,20)");
        }

        [TestMethod]
        public async Task FafnirDoesNotDevourAgainWhileHisMouthIsFull()
        {
            var (script, run, _) = await SwallowedAsync();

            script.OnMonsterCast(run, 2, 2619, 1479);

            Assert.AreEqual(0, run.Calls.Count);
        }

        [TestMethod]
        public async Task FafnirSwallowsAgainOnlyFiftyFiveSecondsAfterHisMouthClosed()
        {
            var (script, run, _) = await SwallowedAsync();
            run.Scheduled.Single().Step(run);
            run.Scheduled.Clear();
            run.Calls.Clear();

            run.Elapsed += TimeSpan.FromSeconds(54);
            script.OnMonsterCast(run, 2, 2619, 1479);
            Assert.IsFalse(run.Calls.Any(c => c.StartsWith("devour(")));

            run.Elapsed += TimeSpan.FromSeconds(1);
            script.OnMonsterCast(run, 2, 2619, 1479);
            Assert.IsTrue(run.Calls.Any(c => c.StartsWith("devour(")));
        }

        [TestMethod]
        public async Task TeethLeftFromAnEarlierDevourDoNotCountForTheNextOne()
        {
            var (script, run, first) = await SwallowedAsync();
            first[0].OnDeath!(run);
            first[1].OnDeath!(run);
            run.Scheduled.Single().Step(run);
            run.Scheduled.Clear();
            run.Elapsed += TimeSpan.FromSeconds(55);
            script.OnMonsterCast(run, 2, 2619, 1479);
            run.Scheduled.Single().Step(run);
            run.Calls.Clear();

            first[2].OnDeath!(run);
            first[3].OnDeath!(run);
            first[4].OnDeath!(run);

            Assert.AreEqual(0, run.Calls.Count);
        }

        [TestMethod]
        public async Task WindPressureRaisesTheFireWall()
        {
            var script = await LoadAsync("raid-fafnir");
            var run = new RecordingRun();
            script.OnFirstEnter(run);
            run.Summoned.Clear();

            script.OnMonsterCast(run, 2, 2619, 1480);

            CollectionAssert.AreEqual(new[] { "79,90", "80,92", "83,92", "86,92", "89,92", "92,92", "94,90" },
                run.Summoned.Select(m => $"{m.At.X},{m.At.Y}").ToArray());
            Assert.IsTrue(run.Summoned.All(m => m.VNum == 2633));
        }

        // Official, 2026-12-15 to 12-17: his winds 32 to 55 s apart, his Dragon Dreads 46 to 79 s, though their cooldowns
        // are 16 and 23 s.
        [TestMethod]
        public async Task HisWindAndDragonDreadRestLongerThanTheirCooldowns()
        {
            var script = await LoadAsync("raid-fafnir");
            var run = new RecordingRun();
            script.OnFirstEnter(run);

            for (var i = 0; i < 50; i++)
            {
                script.OnMonsterCast(run, 2, 2619, 1480);
                script.OnMonsterCast(run, 2, 2619, 1478);
            }

            var wind = run.Rested.Where(r => r.Skill == 1480).ToList();
            var dread = run.Rested.Where(r => r.Skill == 1478).ToList();
            Assert.AreEqual(50, wind.Count);
            Assert.IsTrue(wind.All(r => r.Room == 2 && r.VNum == 2619 && r.For >= TimeSpan.FromSeconds(32) && r.For <= TimeSpan.FromSeconds(55)));
            Assert.IsTrue(dread.All(r => r.For >= TimeSpan.FromSeconds(46) && r.For <= TimeSpan.FromSeconds(79)));
        }

        [TestMethod]
        public async Task DragonDreadBringsAStormOfShrinkingWaves()
        {
            var script = await LoadAsync("raid-fafnir");
            var run = new RecordingRun();
            script.OnFirstEnter(run);
            run.Summoned.Clear();

            script.OnMonsterCast(run, 2, 2619, 1478);
            var waves = new List<int>();
            foreach (var (_, step) in run.Scheduled.ToList())
            {
                var before = run.Summoned.Count;
                step(run);
                waves.Add(run.Summoned.Count - before);
            }

            CollectionAssert.AreEqual(new[] { 17, 13, 9, 6, 4, 2 }, waves);
            Assert.IsTrue(run.Summoned.All(m => m.VNum is 2637 or 2638));
        }

        [TestMethod]
        public async Task OnlyFafnirsOwnCastsInHisLairCount()
        {
            var script = await LoadAsync("raid-fafnir");
            var run = new RecordingRun();
            script.OnFirstEnter(run);
            run.Calls.Clear();
            run.Summoned.Clear();

            script.OnMonsterCast(run, 2, 2637, 1485);
            script.OnMonsterCast(run, 1, 2619, 1480);

            Assert.AreEqual(0, run.Calls.Count + run.Summoned.Count + run.Scheduled.Count + run.Rested.Count);
        }

        [TestMethod]
        public async Task TheLairRainsMeteorsAndThePawsThrowRodsAndGold()
        {
            var script = await LoadAsync("raid-fafnir");
            var run = new RecordingRun();
            script.OnFirstEnter(run);
            run.Summoned.Clear();

            script.OnRoomEntered(run, 2);
            foreach (var (_, step) in run.Scheduled.ToList())
            {
                step(run);
            }

            Assert.AreEqual(2, run.Summoned.Count(m => m.VNum is 2637 or 2638));
            Assert.AreEqual(2, run.Calls.Count(c => c == "throw(2,2)"));
            Assert.AreEqual(3 + 3, run.Scheduled.Count);
        }

        [TestMethod]
        public async Task FafnirWarnsAtEachThresholdAndBreathesThreeSecondsLaterSparingTheCircleHiddenSinceTheStart()
        {
            var script = await LoadAsync("raid-fafnir");
            var run = new RecordingRun();
            script.OnFirstEnter(run);
            var fafnir = run.Summoned.Single(m => m.VNum == 2619);
            // Hidden from the start: a rod can find it long before the first breath.
            var circle = run.Calls.Single(c => c.StartsWith("hideCircle(2,"))["hideCircle(2,".Length..^1];
            run.Calls.Clear();

            CollectionAssert.AreEqual(new byte[] { 80, 60, 40, 20, 10 }, fafnir.OnHpBelow!.Select(t => t.Percent).ToArray());
            fafnir.OnHpBelow![0].Step(run);
            CollectionAssert.AreEqual(new[] { "announce(2,IWillMeltYouAll)" }, run.Calls);

            var (at, breath) = run.Scheduled.Single();
            Assert.AreEqual(TimeSpan.FromSeconds(3), at);
            run.Scheduled.Clear();
            breath(run);
            CollectionAssert.AreEqual(new[] { "announce(2,IWillMeltYouAll)", $"cast(2,2619,1477,{circle})", "openCircle(2)" }, run.Calls);

            // Another threshold while the breath is under way adds nothing.
            fafnir.OnHpBelow![1].Step(run);
            Assert.AreEqual(1, run.Scheduled.Count);

            var (closeAt, close) = run.Scheduled.Single();
            Assert.AreEqual(TimeSpan.FromSeconds(3), closeAt);
            run.Calls.Clear();
            close(run);
            Assert.AreEqual("closeCircle(2)", run.Calls[0]);
            Assert.IsTrue(run.Calls[1].StartsWith("hideCircle(2,"));
        }

        [TestMethod]
        public async Task JajamarusMiniaturesCannotBeSummonedAnywhereInFafnirsRaid()
        {
            var script = await LoadAsync("raid-fafnir");
            var run = new RecordingRun();

            script.OnFirstEnter(run);

            CollectionAssert.IsSubsetOf(new[] { "forbid(1,887)", "forbid(2,887)" }, run.Calls);
        }

        [TestMethod]
        public async Task TheWholeTeamFollowsTheFirstPlayerIntoFafnirsLair()
        {
            var script = await LoadAsync("raid-fafnir");
            var run = new RecordingRun();

            script.OnRoomEntered(run, 2);

            CollectionAssert.Contains(run.Calls, "bringEveryone(1,2,101,83)");
        }

        [TestMethod]
        public async Task PullingTheFafnirLeverOpensHisLair()
        {
            var script = await LoadAsync("raid-fafnir");
            var run = new RecordingRun();

            script.OnButtonUsed(run, 1, 1);
            script.OnMonsterKilled(run, 2, 2619);

            CollectionAssert.AreEqual(new[] { "unlock(1->2)", "succeed" }, run.Calls);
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
