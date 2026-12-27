//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NodaTime.Testing;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // Threat on a real monster bundle: who becomes the target, who takes it over, when it lapses.
    [TestClass]
    public class AggroThreatTests
    {
        private FakeClock _clock;
        private AggroService _aggro;
        private MonsterComponentBundle _monster;

        [TestInitialize]
        public void Setup()
        {
            _clock = new FakeClock(Instant.FromUtc(2026, 1, 1, 0, 0));
            _aggro = new AggroService(_clock);
            var world = new MapWorld(_clock);
            _monster = new MonsterComponentBundle(
                world.Exclusive(w => w.Create(AggroComponent.Fresh)), world);
        }

        private static IAliveEntity Attacker(long visualId)
        {
            var attacker = new Mock<IAliveEntity>();
            attacker.Setup(a => a.VisualId).Returns(visualId);
            attacker.Setup(a => a.VisualType).Returns(VisualType.Player);
            return attacker.Object;
        }

        [TestMethod]
        public void AMonsterNobodyStruckHasNoTarget()
        {
            Assert.IsFalse(_aggro.Current(_monster).HasTarget);
        }

        [TestMethod]
        public void TheFirstAttackerBecomesTheTarget()
        {
            _aggro.Engage(_monster, Attacker(7));

            var snapshot = _aggro.Current(_monster);

            Assert.IsTrue(snapshot.HasTarget);
            Assert.AreEqual(7, snapshot.TargetVisualId);
        }

        [TestMethod]
        public void AMonsterAlreadyFightingStaysOnItsTarget()
        {
            _aggro.Engage(_monster, Attacker(7));

            _aggro.Engage(_monster, Attacker(8));

            Assert.AreEqual(7, _aggro.Current(_monster).TargetVisualId);
        }

        [TestMethod]
        public void AMonsterTurnsOnSomebodyElseWhateverItWasFighting()
        {
            _aggro.Engage(_monster, Attacker(7));

            _aggro.TurnOn(_monster, Attacker(8));

            Assert.AreEqual(8, _aggro.Current(_monster).TargetVisualId);
        }

        [TestMethod]
        public void AMonsterIsDistractedOnceBetweenTwoOfItsBlows()
        {
            _aggro.Engage(_monster, Attacker(7));

            var first = _aggro.TryDistract(_monster);
            var again = _aggro.TryDistract(_monster);
            _aggro.KeepFighting(_monster, VisualType.Player, 7);

            Assert.AreEqual((true, false, true), (first, again, _aggro.TryDistract(_monster)));
        }

        [TestMethod]
        public void AMonsterThatStrikesNobodyIsDistractedAgainEveryThreeSeconds()
        {
            _aggro.Engage(_monster, Attacker(7));
            _aggro.TryDistract(_monster);

            _clock.Advance(Duration.FromMilliseconds(2999));
            var early = _aggro.TryDistract(_monster);
            _clock.Advance(Duration.FromMilliseconds(1));

            Assert.AreEqual((false, true), (early, _aggro.TryDistract(_monster)));
        }

        [TestMethod]
        public void TheTargetLapsesAfterSixteenSecondsWithoutABlow()
        {
            _aggro.Engage(_monster, Attacker(7));

            _clock.Advance(Duration.FromSeconds(15));
            Assert.IsTrue(_aggro.Current(_monster).HasTarget);

            _clock.Advance(Duration.FromSeconds(1));
            Assert.IsFalse(_aggro.Current(_monster).HasTarget);
        }

        [TestMethod]
        public void ANewBlowRestartsTheSixteenSeconds()
        {
            var attacker = Attacker(7);
            _aggro.Engage(_monster, attacker);
            _clock.Advance(Duration.FromSeconds(15));

            _aggro.Engage(_monster, attacker);
            _clock.Advance(Duration.FromSeconds(15));

            Assert.IsTrue(_aggro.Current(_monster).HasTarget);
        }

        [TestMethod]
        public void ATargetThatGotAwayIsForgottenWhoeverElseHitsTheMonster()
        {
            _aggro.Engage(_monster, Attacker(7));
            _clock.Advance(Duration.FromSeconds(15));

            _aggro.Engage(_monster, Attacker(8));
            _clock.Advance(Duration.FromSeconds(1));

            Assert.IsFalse(_aggro.Current(_monster).HasTarget);
        }

        [TestMethod]
        public void OnceTheTargetIsForgottenTheNextAttackerTakesItsPlace()
        {
            _aggro.Engage(_monster, Attacker(7));
            _clock.Advance(Duration.FromSeconds(16));

            _aggro.Engage(_monster, Attacker(8));

            var snapshot = _aggro.Current(_monster);
            Assert.AreEqual(8, snapshot.TargetVisualId);
        }

        [TestMethod]
        public void ClearingDropsTheTargetAtOnce()
        {
            _aggro.Engage(_monster, Attacker(7));

            _aggro.Clear(_monster);

            Assert.IsFalse(_aggro.Current(_monster).HasTarget);
        }
    }
}
