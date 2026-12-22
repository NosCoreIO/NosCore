//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Instances.Abstractions;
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

            public void Drops(params ItemPile[] piles) => Loot(10, piles);
        }

        private IInstanceScript Script => _script;

        [TestMethod]
        public void TheBossFallingThrowsItsLootWhereItFellAndWinsTheRaid()
        {
            new Spec("A grunt's fall does nothing; the boss's throws its loot from where it fell and wins")
                .Given(TheBossDrops_Piles, 3)
                .When(A_FallsInTheHall, Grunt)
                .And(A_FallsInTheHall, Boss)
                .Then(TheCallsShouldBe_, new[] { "throwWhereFell(1,59,3)", "succeed" })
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

        private void TheBossDrops_Piles(int piles) =>
            _script.Drops(Enumerable.Repeat(new ItemPile(1046, 1, 1000), piles).ToArray());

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
