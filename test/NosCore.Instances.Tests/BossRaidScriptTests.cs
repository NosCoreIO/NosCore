//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.Instances.Tests
{
    [TestClass]
    public class BossRaidScriptTests
    {
        private const short Boss = 59;
        private const short Grunt = 58;
        private const short Guard = 57;

        private readonly Declared _script = new();
        private readonly RecordingRun _run = new();
        private readonly IRoom _hall;
        private readonly List<double> _roundsAt = [];

        public BossRaidScriptTests()
        {
            _hall = _script.NewRoom();
        }

        private sealed class Declared : BossRaidScript
        {
            public Declared() : base(1, "Declared", Boss)
            {
            }

            public IRoom NewRoom() => Room(4100, 0, 0);

            public static IMonster Mob(short vNum) => Monster(vNum);

            public void Drops(ItemPile[] items, params ItemPile[] gold) => Loot(items, gold);

            public void Gated(IRoom room, IPortal way, params IButton[] levers) => Gate(room, way, levers);
        }

        private IInstanceScript Script => _script;

        [TestMethod]
        public void TheBossFallingWinsTheRaidAndItsLootFollows()
        {
            new Spec("A grunt's fall does nothing; the boss's wins, and its items then its gold are thrown from where it fell")
                .Given(TheBossDrops_Piles, 3)
                .When(A_FallsInTheHall, Grunt)
                .And(A_FallsInTheHall, Boss)
                .Then(TheCallsShouldBe_, new[] { "succeed" })
                .When(SixSecondsGoBy)
                .Then(_PilesOf_AreThrown, 3, 1012)
                .And(_PilesOf_AreThrown, 0, 1046)
                .When(TwoMoreSecondsGoBy)
                .Then(_PilesOf_AreThrown, 8, 1046)
                .And(TheCallsShouldBe_, new[] { "succeed", "throwWhereFell(1,59)", "throwWhereFell(1,59)" })
                .Execute();
        }

        [TestMethod]
        public void RunningOutOfTimeLosesTheRaid()
        {
            new Spec("The raid fails when its clock runs out")
                .When(TheRunTimesOut)
                .Then(TheCallsShouldBe_, new[] { "fail" })
                .Execute();
        }

        [TestMethod]
        public void ABossHoldsItsSkillsAndCarriesItsSoundsAndItsHpBar()
        {
            new Spec("A boss shows its HP bar, keeps the skills it holds for the script and plays its sounds")
                .Given(TheHallHoldsABossThatHolds_WithSoundsFor_, (short)7, (short)8)
                .When(TheRunStarts)
                .Then(TheBossShouldShowItsHpBar)
                .And(TheBossShouldHold_, new short[] { 7 })
                .And(TheBossShouldPlay_ForSkill_, new SkillSounds(1, 2), (short)8)
                .Execute();
        }

        [TestMethod]
        public void RoundsRepeatForTheRestOfTheRunFromWhenTheRoomIsEntered()
        {
            new Spec("Entering at 10 s with rounds every 20 s from 5 s runs them at 15, 35 and 55 s")
                .Given(EnteringTheHallStartsRoundsEvery_SecondsFrom_Seconds, 20, 5)
                .And(TheRunIsAt_Seconds, 10)
                .When(TheHallIsEntered)
                .And(TheRunGoesOnUntil_Seconds, 60)
                .Then(TheRoundsShouldRunAt_, new[] { 15.0, 35.0, 55.0 })
                .Execute();
        }

        [TestMethod]
        public void ARoundsStepsCountFromTheStartOfThatRound()
        {
            new Spec("Each round leaps at once and lands three seconds into that round")
                .Given(EachRoundEvery_SecondsLeapsThenLandsThreeSecondsLater, 20)
                .When(TheHallIsEntered)
                .And(TheRunGoesOnUntil_Seconds, 45)
                .Then(TheCallsShouldBe_, new[] { "leap(1,59,5)", "land(1,59)", "leap(1,59,5)", "land(1,59)" })
                .Execute();
        }

        [TestMethod]
        public void ASquadComesBackOnlyOnceItsLastCallIsAllDown()
        {
            new Spec("A squad called while some of it stands brings nobody; once they are all down it comes again")
                .Given(EachRoundEvery_SecondsCallsAGruntAndAGuard, 20)
                .When(TheHallIsEntered)
                .And(TheRunGoesOnUntil_Seconds, 20)
                .And(Monster_Falls, 0)
                .And(TheRunGoesOnUntil_Seconds, 40)
                .And(Monster_Falls, 1)
                .And(TheRunGoesOnUntil_Seconds, 60)
                .Then(TheCallsShouldBe_, new[] { "summon(1,58,57)", "summon(1,58,57)" })
                .Execute();
        }

        [TestMethod]
        public void ARoutedSquadRunsItsStepOnceItsLastMonsterFalls()
        {
            new Spec("A squad of a grunt and a guard opens a team portal only once both are down")
                .Given(EnteringTheHallCallsASquadThatOpensATeamPortalWhenRouted)
                .When(TheHallIsEntered)
                .And(Monster_Falls, 0)
                .Then(TheCallsShouldBe_, new[] { "summon(1,58,57)" })
                .When(Monster_Falls, 1)
                .Then(TheCallsShouldEndWith_, new[] { "teamPortal(1,3,3->4,4)" })
                .Execute();
        }

        [TestMethod]
        public void AMonsterSentToOneOfSomeCellsTakesOneOfThemAndSpeaksItsLine()
        {
            new Spec("Twenty grunts sent to one of two cells all stand on those cells, saying their line")
                .Given(EnteringTheHallSpawns_GruntsOnOneOf_And_Saying_, 20, new Spot(5, 5), new Spot(9, 9), Game18NConstString.ADoorHasOpened)
                .When(TheHallIsEntered)
                .Then(TheGruntsShouldStandOnlyOn_And_, new Spot(5, 5), new Spot(9, 9))
                .And(TheGruntsShouldAllSay_, Game18NConstString.ADoorHasOpened)
                .Execute();
        }

        [TestMethod]
        public void AFirstHitStepRunsOnceForEachCopy()
        {
            new Spec("Two grunts that each start a round on their first hit start one round each, however often they are hit")
                .Given(EnteringTheHallSpawnsTwoGruntsThatTeleportTwoPlayersOnTheirFirstHit)
                .When(TheHallIsEntered)
                .And(Monster_IsHit, 0)
                .And(Monster_IsHit, 0)
                .And(Monster_IsHit, 1)
                .Then(TheCallsShouldEndWith_, new[] { "summon(1,58,58)", "teleportRandom(1,2->3,3)", "teleportRandom(1,2->3,3)" })
                .Execute();
        }

        [TestMethod]
        public void AMonsterIsToldWhichSkillsItJumpsWith()
        {
            new Spec("The boss comes in knowing the skills it jumps with and how far")
                .Given(EnteringTheHallBringsABossThatJumpsWith, new short[] { 8, 9 })
                .When(TheHallIsEntered)
                .Then(TheBossShouldJumpWith_, new short[] { 8, 9 })
                .Execute();
        }

        [TestMethod]
        public void MonstersCanDropOntoAPlayerOrNearAMonster()
        {
            new Spec("A grunt dropped on a player lands around that player, a guard around the boss")
                .Given(TheBossStandsAt_, new Spot(10, 10))
                .And(APlayerStandsAt_, new Spot(30, 30))
                .And(EnteringTheHallDropsAGruntOnAPlayerAndAGuardNearTheBoss)
                .When(TheHallIsEntered)
                .Then(Monster_ShouldStandAt_, 0, new Spot(31, 29))
                .And(Monster_ShouldStandAt_, 1, new Spot(12, 9))
                .Execute();
        }

        [TestMethod]
        public void MonstersDroppedOnAPlayerAreNotDroppedWhenNobodyStands()
        {
            new Spec("Grunts dropped on a player do not come when no player stands in the room")
                .Given(EnteringTheHallDropsFourGruntsOnAPlayer)
                .When(TheHallIsEntered)
                .Then(NoMonsterShouldBeSummoned)
                .Execute();
        }

        [TestMethod]
        public void ACountOneOfPicksOneOfItsCounts()
        {
            new Spec("Each spawn of a CountOneOf brings one of its counts")
                .Given(EnteringTheHallSpawnsOneOf_Grunts, new[] { 4, 7, 10 })
                .When(TheHallIsEntered)
                .Then(TheGruntsShouldNumberOneOf_, new[] { 4, 7, 10 })
                .Execute();
        }

        [TestMethod]
        public void RoundsKnowTheirNumberAndKeepTheirGapsWithinTheSpread()
        {
            new Spec("Rounds every 10 s give or take 3 s each come 7 to 13 s after the last and count up from 0")
                .Given(EnteringTheHallStartsNumberedRoundsEvery_SecondsGiveOrTake_, 10, 3)
                .When(TheHallIsEntered)
                .And(TheRunGoesOnUntil_Seconds, 200)
                .Then(TheRoundsShouldBeNumberedFromZeroWithGapsBetween_And_, 7.0, 13.0)
                .Execute();
        }

        [TestMethod]
        public void AGateOpensOnceTheRoomIsClearedAndEveryLeverUsed()
        {
            new Spec("Two levers and a clear open the way once, whichever comes last")
                .Given(TheHallHasAGateWithTwoLevers)
                .And(TheRunStarts)
                .When(Lever_IsUsed, 1)
                .And(TheHallIsCleared)
                .And(Lever_IsUsed, 2)
                .Then(TheCallsShouldEndWith_, new[] { "unlock(1->2)", "message(ADoorHasOpened)" })
                .And(TheWayShouldHaveOpened_Times, 1)
                .Execute();
        }

        private void TheBossDrops_Piles(int piles) =>
            _script.Drops(Enumerable.Repeat(new ItemPile(1012, 1, 1), piles).ToArray(), new ItemPile(1046, 8, 20000));

        private void SixSecondsGoBy() => _run.AfterTheWin.Single(s => s.Seconds == 6).Step(_run);

        private void TwoMoreSecondsGoBy() => _run.AfterTheWin.Single(s => s.Seconds == 8).Step(_run);

        private void _PilesOf_AreThrown(int piles, int vNum) => Assert.AreEqual(piles, _run.Thrown.Where(p => p.VNum == vNum).Sum(p => p.Piles));

        private void TheHallHoldsABossThatHolds_WithSoundsFor_(short held, short sounding) =>
            _hall.Spawn(Declared.Mob(Boss).At(5, 5).Boss().Holds(held).Sound(sounding, new SkillSounds(1, 2)));

        private void EnteringTheHallStartsRoundsEvery_SecondsFrom_Seconds(int every, int from) =>
            _hall.OnEnter(fight => fight.Every(TimeSpan.FromSeconds(every), round => _roundsAt.Add(_run.Elapsed.TotalSeconds),
                TimeSpan.FromSeconds(from)));

        private void EachRoundEvery_SecondsLeapsThenLandsThreeSecondsLater(int every) =>
            _hall.OnEnter(fight => fight.Every(TimeSpan.FromSeconds(every), round => round
                .Leap(Boss, 5)
                .After(TimeSpan.FromSeconds(3), landing => landing.Land(Boss))));

        private void EachRoundEvery_SecondsCallsAGruntAndAGuard(int every) =>
            _hall.OnEnter(fight =>
            {
                var squad = fight.Squad(Declared.Mob(Grunt).Anywhere(), Declared.Mob(Guard).At(2, 2));
                fight.Every(TimeSpan.FromSeconds(every), round => round.Call(squad));
            });

        private void EnteringTheHallCallsASquadThatOpensATeamPortalWhenRouted() =>
            _hall.OnEnter(fight => fight.Call(fight
                .Squad(Declared.Mob(Grunt).Anywhere(), Declared.Mob(Guard).At(2, 2))
                .OnRouted(routed => routed.TeamPortal(new Spot(3, 3), new Spot(4, 4)))));

        private void EnteringTheHallSpawns_GruntsOnOneOf_And_Saying_(int grunts, Spot one, Spot other, Game18NConstString line) =>
            _hall.OnEnter(fight => fight.Spawn(Declared.Mob(Grunt).AtOneOf(one, other).Count(grunts).Says(line)));

        private void TheGruntsShouldStandOnlyOn_And_(Spot one, Spot other) =>
            Assert.IsTrue(_run.Summoned.All(m => m.At == one || m.At == other));

        private void TheGruntsShouldAllSay_(Game18NConstString line) => Assert.IsTrue(_run.Summoned.All(m => m.Says == line));

        private void EnteringTheHallSpawnsTwoGruntsThatTeleportTwoPlayersOnTheirFirstHit() =>
            _hall.OnEnter(fight => fight.Spawn(Declared.Mob(Grunt).At(1, 1).Count(2)
                .OnFirstHit(struck => struck.TeleportRandomPlayers(2, new Spot(3, 3)))));

        private void Monster_IsHit(int index) => _run.Summoned[index].OnHit?.Invoke(_run);

        private readonly List<int> _numbers = [];
        private readonly List<double> _numberedAt = [];
        private IRoom? _next;

        private void TheBossStandsAt_(Spot at) => _run.Positions[Boss] = at;

        private void APlayerStandsAt_(Spot at) => _run.PlayerCell = at;

        private void EnteringTheHallBringsABossThatJumpsWith(short[] skills) =>
            _hall.OnEnter(fight => fight.Spawn(Declared.Mob(Grunt).At(1, 1).JumpsWith(3, skills)));

        private void TheBossShouldJumpWith_(short[] skills)
        {
            var jumps = _run.Summoned.Single().Jumps;
            Assert.AreEqual((short)3, jumps?.Reach);
            CollectionAssert.AreEqual(skills, jumps?.Skills.ToArray());
        }

        private void EnteringTheHallDropsAGruntOnAPlayerAndAGuardNearTheBoss() =>
            _hall.OnEnter(fight => fight.Spawn(Declared.Mob(Grunt).OnAPlayer(1), Declared.Mob(Guard).Near(Boss, 2)));

        private void EnteringTheHallDropsFourGruntsOnAPlayer() =>
            _hall.OnEnter(fight => fight.Spawn(Declared.Mob(Grunt).OnAPlayer(1).Count(4)));

        private void NoMonsterShouldBeSummoned() => Assert.AreEqual(0, _run.Summoned.Count);

        private void EnteringTheHallSpawnsOneOf_Grunts(int[] counts) =>
            _hall.OnEnter(fight => fight.Spawn(Declared.Mob(Grunt).Anywhere().CountOneOf(counts)));

        private void TheGruntsShouldNumberOneOf_(int[] counts) => CollectionAssert.Contains(counts, _run.Summoned.Count);

        private void EnteringTheHallStartsNumberedRoundsEvery_SecondsGiveOrTake_(int every, int spread) =>
            _hall.OnEnter(fight => fight.Every(TimeSpan.FromSeconds(every), (round, n) =>
            {
                _numbers.Add(n);
                _numberedAt.Add(_run.Elapsed.TotalSeconds);
            }, spread: TimeSpan.FromSeconds(spread)));

        private void TheRoundsShouldBeNumberedFromZeroWithGapsBetween_And_(double shortest, double longest)
        {
            CollectionAssert.AreEqual(Enumerable.Range(0, _numbers.Count).ToList(), _numbers);
            var gaps = _numberedAt.Zip(_numberedAt.Skip(1), (a, b) => b - a).ToList();
            Assert.IsTrue(gaps.Count > 10);
            Assert.IsTrue(gaps.All(gap => gap >= shortest - 1e-9 && gap <= longest + 1e-9));
        }

        private void TheHallHasAGateWithTwoLevers()
        {
            _next = _script.NewRoom();
            var (way, _) = _hall.Connect(new Spot(1, 1), _next, new Spot(2, 2));
            _script.Gated(_hall, way, _hall.Lever(new Spot(3, 3)), _hall.Lever(new Spot(4, 4)));
        }

        private void Lever_IsUsed(int lever)
        {
            _run.ButtonsOn.Add(lever);
            Script.OnButtonUsed(_run, 1, lever);
        }

        private void TheHallIsCleared()
        {
            Script.OnRoomCleared(_run, 1);
            _run.Cleared.Add(1);
        }

        private void TheCallsShouldEndWith_(string[] calls) =>
            CollectionAssert.AreEqual(calls, _run.Calls.TakeLast(calls.Length).ToList());

        private void TheWayShouldHaveOpened_Times(int times) => Assert.AreEqual(times, _run.Calls.Count(c => c == "unlock(1->2)"));

        private void Monster_ShouldStandAt_(int index, Spot at) => Assert.AreEqual(at, _run.Summoned[index].At);

        private void TheRunIsAt_Seconds(int seconds) => _run.Elapsed = TimeSpan.FromSeconds(seconds);

        private void TheRunStarts() => Script.OnFirstEnter(_run);

        private void TheHallIsEntered() => Script.OnRoomEntered(_run, 1);

        private void A_FallsInTheHall(short vNum) => Script.OnMonsterKilled(_run, 1, vNum);

        private void Monster_Falls(int index) => _run.Summoned[index].OnDeath?.Invoke(_run);

        private void TheRunTimesOut() => Script.OnTimeout(_run);

        private void TheRunGoesOnUntil_Seconds(int seconds)
        {
            var until = TimeSpan.FromSeconds(seconds);
            while (_run.Scheduled.Where(s => s.At <= until).OrderBy(s => s.At).FirstOrDefault() is { Step: not null } next)
            {
                _run.Scheduled.Remove(next);
                _run.Elapsed = next.At;
                next.Step(_run);
            }
        }

        private void TheRoundsShouldRunAt_(double[] seconds) => CollectionAssert.AreEqual(seconds, _roundsAt);

        private void TheCallsShouldBe_(string[] calls) => CollectionAssert.AreEqual(calls, _run.Calls);

        private void TheBossShouldShowItsHpBar() => Assert.IsTrue(_run.Summoned.Single().IsBoss);

        private void TheBossShouldHold_(short[] skills) => CollectionAssert.AreEqual(skills, _run.Summoned.Single().OrderedSkills?.ToArray());

        private void TheBossShouldPlay_ForSkill_(SkillSounds sounds, short skill) =>
            Assert.AreEqual(sounds, _run.Summoned.Single().Sounds?[skill]);
    }
}
