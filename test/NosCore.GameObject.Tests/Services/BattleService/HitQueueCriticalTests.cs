//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class HitQueueCriticalTests
    {
        private TestWorld World;
        private Mock<IDamageCalculator> _calculator;
        private Mock<IBattleStatsProvider> _stats;
        private Mock<ILimitedUseChanceService> _limited;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _calculator = World.Freeze<Mock<IDamageCalculator>>();
            _stats = World.Freeze<Mock<IBattleStatsProvider>>();
            _stats.Setup(s => s.GetStats(It.IsAny<IAliveEntity>())).Returns(new CombatStats());
            _limited = World.Freeze<Mock<ILimitedUseChanceService>>();
            World.Inject(ManaShieldMock.Shieldless());
            World.Inject(ManaShieldMock.Armourless());
        }

        private void Deals(int damage, SuPacketHitMode mode) =>
            _calculator.Setup(c => c.Calculate(It.IsAny<CombatStats>(), It.IsAny<CombatStats>(), It.IsAny<SkillInfo>()))
                .Returns(new DamageResult(damage, mode));

        private static HitRequest Request(IAliveEntity attacker, IAliveEntity target, CancellationToken cancellation = default) => new(
            Origin: attacker,
            Target: target,
            Skill: new SkillInfo(
                SkillVnum: 1, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
                Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0, TargetType: 0,
                Element: 0, MpCost: 0, BCards: Array.Empty<BCardDto>()),
            IsPrimaryTarget: true,
            Completion: new TaskCompletionSource<HitOutcome>(TaskCreationOptions.RunContinuationsAsynchronously),
            Cancellation: cancellation);

        private IAliveEntity Monster(int hp = 1000) => World.SpawnMonster(hp, maxHp: 1000);

        [TestMethod]
        public async Task ACriticalHitCountsForTheAttackerAndForTheTarget()
        {
            var attacker = Monster();
            var target = Monster();
            Deals(100, SuPacketHitMode.CriticalAttack);

            await World.Create<HitQueue>().EnqueueAsync(Request(attacker, target));

            _limited.Verify(l => l.CountCriticalHit(attacker), Times.Once);
            _limited.Verify(l => l.CountCriticalHitTaken(target), Times.Once);
        }

        [TestMethod]
        public async Task AnOrdinaryHitCountsNoCritical()
        {
            Deals(100, SuPacketHitMode.SuccessAttack);

            await World.Create<HitQueue>().EnqueueAsync(Request(Monster(), Monster()));

            _limited.Verify(l => l.CountCriticalHit(It.IsAny<IAliveEntity>()), Times.Never);
            _limited.Verify(l => l.CountCriticalHitTaken(It.IsAny<IAliveEntity>()), Times.Never);
            _limited.Verify(l => l.SpendCriticalDamageCap(It.IsAny<IAliveEntity>(), It.IsAny<int>()), Times.Never);
        }

        [TestMethod]
        public async Task ACriticalDamageCapHoldsTheCriticalHitDown()
        {
            var target = Monster();
            Deals(400, SuPacketHitMode.CriticalAttack);
            _limited.Setup(l => l.SpendCriticalDamageCap(target, 400)).Returns(150);

            var outcome = await World.Create<HitQueue>().EnqueueAsync(Request(Monster(), target));

            Assert.AreEqual(150, outcome.Damage);
            Assert.AreEqual(850, target.Hp);
        }

        [TestMethod]
        public async Task WithoutACapTheCriticalHitLandsInFull()
        {
            var target = Monster();
            Deals(400, SuPacketHitMode.CriticalAttack);
            _limited.Setup(l => l.SpendCriticalDamageCap(target, 400)).Returns((int?)null);

            var outcome = await World.Create<HitQueue>().EnqueueAsync(Request(Monster(), target));

            Assert.AreEqual(400, outcome.Damage);
            Assert.AreEqual(600, target.Hp);
        }

        [TestMethod]
        public async Task ACancelledRequestLeavesTheTargetUntouched()
        {
            var target = Monster();
            Deals(400, SuPacketHitMode.SuccessAttack);
            using var cancelled = new CancellationTokenSource();
            await cancelled.CancelAsync();

            var outcome = await World.Create<HitQueue>().EnqueueAsync(Request(Monster(), target, cancelled.Token));

            Assert.AreEqual(HitStatus.Cancelled, outcome.Status);
            Assert.AreEqual(1000, target.Hp);
        }

        [TestMethod]
        public async Task AFixedDamageSkillSkipsTheCalculatorAndCountsNoCritical()
        {
            var target = Monster();
            Deals(999, SuPacketHitMode.CriticalAttack);
            var request = Request(Monster(), target);
            request = request with { Skill = request.Skill with { FixedDamage = 30 } };

            var outcome = await World.Create<HitQueue>().EnqueueAsync(request);

            Assert.AreEqual(30, outcome.Damage);
            Assert.AreEqual(SuPacketHitMode.SuccessAttack, outcome.HitMode);
            _limited.Verify(l => l.CountCriticalHit(It.IsAny<IAliveEntity>()), Times.Never);
            _limited.Verify(l => l.TryGuaranteeHit(It.IsAny<IAliveEntity>()), Times.Never);
        }

        private async Task<(PlayerComponentBundle Attacker, PlayerComponentBundle Target)> DuelAsync(int mpDrain, bool protectedFromDrain)
        {
            var attacker = (await World.CreateSessionAsync()).Character;
            var target = (await World.CreateSessionAsync()).Character;
            target.MaxHp = 1000;
            target.Hp = 1000;
            target.MaxMp = 500;
            target.Mp = 500;
            _stats.Setup(s => s.GetStats(attacker)).Returns(new CombatStats { PvpShell = new PvpShellStats(MpDrain: mpDrain) });
            _stats.Setup(s => s.GetStats(target)).Returns(new CombatStats { PvpShell = new PvpShellStats(ProtectedFromManaDrain: protectedFromDrain) });
            Deals(100, SuPacketHitMode.SuccessAttack);
            return (attacker, target);
        }

        [TestMethod]
        public async Task AWeaponShellDrainsTheOtherPlayersMana()
        {
            var (attacker, target) = await DuelAsync(mpDrain: 40, protectedFromDrain: false);

            await World.Create<HitQueue>().EnqueueAsync(Request(attacker, target));

            Assert.AreEqual(460, target.Mp);
        }

        [TestMethod]
        public async Task AnArmourShellProtectsTheManaFromTheDrain()
        {
            var (attacker, target) = await DuelAsync(mpDrain: 40, protectedFromDrain: true);

            await World.Create<HitQueue>().EnqueueAsync(Request(attacker, target));

            Assert.AreEqual(500, target.Mp);
        }

        [TestMethod]
        public async Task TheManaDrainNeverTakesTheManaBelowZero()
        {
            var (attacker, target) = await DuelAsync(mpDrain: 40, protectedFromDrain: false);
            target.Mp = 10;

            await World.Create<HitQueue>().EnqueueAsync(Request(attacker, target));

            Assert.AreEqual(0, target.Mp);
        }

        [TestMethod]
        public async Task AManaDrainShellDoesNothingAgainstAMonster()
        {
            var attacker = (await World.CreateSessionAsync()).Character;
            _stats.Setup(s => s.GetStats(attacker)).Returns(new CombatStats { PvpShell = new PvpShellStats(MpDrain: 40) });
            var monster = Monster();
            var mpBefore = monster.Mp;
            Deals(100, SuPacketHitMode.SuccessAttack);

            await World.Create<HitQueue>().EnqueueAsync(Request(attacker, monster));

            Assert.AreEqual(mpBefore, monster.Mp);
        }
    }
}
