//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Arch.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class HitQueueTests
    {
        private TestWorld World;

        [TestInitialize]
        public async Task SetupAsync() => World = await TestWorld.CreateAsync();
        private static SkillInfo MakeSkill() => new(
            SkillVnum: 1, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
            Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0, TargetType: 0,
            Element: 0, MpCost: 0, BCards: Array.Empty<BCardDto>());

        [TestMethod]
        public async Task EnqueueLandedHitSubtractsDamage()
        {
            var target = Fighter(100, maxHp: 100);
            var attacker = Fighter();
            var queue = BuildQueue(d => d.Damage = 40);

            var outcome = await queue.EnqueueAsync(Request(attacker, target));

            Assert.AreEqual(HitStatus.Landed, outcome.Status);
            Assert.AreEqual(40, outcome.Damage);
            Assert.AreEqual(60, target.Hp);
            Assert.IsFalse(outcome.Killed);
        }

        [TestMethod]
        public async Task ConcurrentAttackersStillConserveHp()
        {
            // Two attackers fire twenty 10-damage hits in parallel. Since the queue
            // serializes per-target, final HP must be 200 - 400 = -200 (clamped to 0),
            // with total credited damage in HitList == 200 (not more, overkill clipped).
            var target = Fighter(200, maxHp: 200);
            var a = Fighter();
            var b = Fighter();
            var queue = BuildQueue(d => d.Damage = 10);

            var tasks = Enumerable.Range(0, 20).Select(async i =>
            {
                var attacker = i % 2 == 0 ? a : b;
                return await queue.EnqueueAsync(Request(attacker, target));
            }).ToArray();

            await Task.WhenAll(tasks);

            Assert.AreEqual(0, target.Hp);
            Assert.AreEqual(200, target.HitList.Values.Sum(), "sum of credited damage must equal max HP (overkill clipped)");
            Assert.IsTrue(tasks.Any(t => t.Result.Killed), "at least one hit should have dealt the killing blow");
        }

        [TestMethod]
        public async Task HitsToDeadTargetAreCancelled()
        {
            var target = Fighter(0, maxHp: 100);
            var attacker = Fighter();
            var queue = BuildQueue(d => d.Damage = 50);

            var outcome = await queue.EnqueueAsync(Request(attacker, target));

            Assert.AreEqual(HitStatus.Cancelled, outcome.Status);
            Assert.AreEqual(0, outcome.Damage);
        }

        [TestMethod]
        public async Task ABlowFromACasterThatDiedMeanwhileIsCancelled()
        {
            var target = Fighter(100, maxHp: 100);
            var caster = World.SpawnMonster();
            caster.IsAlive = false;

            var outcome = await BuildQueue(d => d.Damage = 40).EnqueueAsync(Request(caster, target));

            Assert.AreEqual(HitStatus.Cancelled, outcome.Status);
            Assert.AreEqual(100, target.Hp);
        }

        [TestMethod]
        public async Task ABlowFromAMonsterThatStandsStillIsCancelled()
        {
            var target = Fighter(100, maxHp: 100);
            var caster = World.SpawnMonster();
            target.MapInstance.MonstersStandStill = true;

            var outcome = await BuildQueue(d => d.Damage = 40).EnqueueAsync(Request(caster, target));

            Assert.AreEqual(HitStatus.Cancelled, outcome.Status);
            Assert.AreEqual(100, target.Hp);
        }

        [TestMethod]
        [DataRow(7, 4)]
        [DataRow(8, 5)]
        [DataRow(1, 1)]
        public async Task AMonstersBlowKeepsTheMapsShareOfItsDamage(int rolled, int dealt)
        {
            var target = Fighter(100, maxHp: 100);
            target.MapInstance.MonsterDamagePercent = 70;

            var outcome = await BuildQueue(d => d.Damage = rolled).EnqueueAsync(Request(World.SpawnMonster(), target));

            Assert.AreEqual(dealt, outcome.Damage);
        }

        [TestMethod]
        public async Task APlayersBlowKeepsAllOfItsDamage()
        {
            var player = (await World.CreateSessionAsync()).Character;
            var target = World.SpawnMonster(100, map: player.MapInstance, maxHp: 100);
            target.MapInstance.MonsterDamagePercent = 70;

            var outcome = await BuildQueue(d => d.Damage = 40).EnqueueAsync(Request(player, target));

            Assert.AreEqual(40, outcome.Damage);
        }

        [TestMethod]
        public async Task ASummonFightingForAPlayerKeepsAllOfItsDamage()
        {
            var player = (await World.CreateSessionAsync()).Character;
            var target = World.SpawnMonster(100, map: player.MapInstance, maxHp: 100);
            var trap = World.SpawnMonster(map: player.MapInstance);
            trap.World.AddComponent(trap.Entity, new SummonerComponent(player.Entity, true, null));
            target.MapInstance.MonsterDamagePercent = 70;

            var outcome = await BuildQueue(d => d.Damage = 40).EnqueueAsync(Request(trap, target));

            Assert.AreEqual(40, outcome.Damage);
        }

        [TestMethod]
        public async Task OnlyAPlayersBlowLandsWhileATalkStopsTheRoom()
        {
            var player = (await World.CreateSessionAsync()).Character;
            var target = World.SpawnMonster(100, map: player.MapInstance, maxHp: 100);
            target.MapInstance.OnlyPlayersAct = true;
            var queue = BuildQueue(d => d.Damage = 40);

            Assert.AreEqual(HitStatus.Cancelled, (await queue.EnqueueAsync(Request(World.SpawnMonster(map: player.MapInstance), target))).Status);
            Assert.AreEqual(40, (await queue.EnqueueAsync(Request(player, target))).Damage);
        }

        [TestMethod]
        public async Task ABlowFromACasterOnAnotherMapIsCancelled()
        {
            var target = Fighter(100, maxHp: 100);
            var caster = World.SpawnMonster(map: World.CreateTimeSpaceRoom());

            var outcome = await BuildQueue(d => d.Damage = 40).EnqueueAsync(Request(caster, target));

            Assert.AreEqual(HitStatus.Cancelled, outcome.Status);
            Assert.AreEqual(100, target.Hp);
        }

        [TestMethod]
        public async Task ALandedHitInflictsTheSkillsCards()
        {
            var target = Fighter(100, maxHp: 100);
            var attacker = Fighter();
            var buffs = new Mock<IBuffService>();
            var calc = new Mock<IDamageCalculator>();
            calc.Setup(c => c.Calculate(It.IsAny<CombatStats>(), It.IsAny<CombatStats>(), It.IsAny<SkillInfo>()))
                .Returns(new DamageResult(10, SuPacketHitMode.SuccessAttack));
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(It.IsAny<IAliveEntity>())).Returns(new CombatStats());

            var queue = new HitQueue(calc.Object, stats.Object, buffs.Object, new Mock<IRegenerationService>().Object, new Mock<IOnHitBuffService>().Object, new Mock<IDamageLeechService>().Object, new Mock<IDamageReflectionService>().Object, ManaShieldMock.Shieldless(), ManaShieldMock.Armourless(), new Mock<IDamageAbsorptionService>().Object, new Mock<IDamageTransferService>().Object, new Mock<NosCore.GameObject.Services.ExtraVitalsService.IExtraVitalsService>().Object, new Mock<ILimitedUseChanceService>().Object, new Mock<IAggroService>().Object, new RandomProvider(), new Mock<IRaidDamageService>().Object, RuneMock.Powerless(), new Mock<ILogger<HitQueue>>().Object, TestLocalizers.Log);
            var skill = MakeSkill() with
            {
                SkillVnum = 7,
                BCards = new[] { new BCardDto { Type = BCardType.CardType.AttackPower /*AttackPower*/, FirstData = 10 } },
            };
            var request = Request(attacker, target) with { Skill = skill };

            await queue.EnqueueAsync(request);

            buffs.Verify(b => b.InflictCardsAsync(target, attacker, skill.BCards), Times.Once);
        }

        [TestMethod]
        public async Task AFollowUpBlowDealsItsShareOfTheDamage()
        {
            var target = Fighter(1000, maxHp: 1000);
            var calc = new Mock<IDamageCalculator>();
            calc.Setup(c => c.Calculate(It.IsAny<CombatStats>(), It.IsAny<CombatStats>(), It.IsAny<SkillInfo>()))
                .Returns(new DamageResult(200, SuPacketHitMode.SuccessAttack));
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(It.IsAny<IAliveEntity>())).Returns(new CombatStats());
            var queue = new HitQueue(calc.Object, stats.Object, new Mock<IBuffService>().Object, new Mock<IRegenerationService>().Object, new Mock<IOnHitBuffService>().Object, new Mock<IDamageLeechService>().Object, new Mock<IDamageReflectionService>().Object, ManaShieldMock.Shieldless(), ManaShieldMock.Armourless(), new Mock<IDamageAbsorptionService>().Object, new Mock<IDamageTransferService>().Object, new Mock<NosCore.GameObject.Services.ExtraVitalsService.IExtraVitalsService>().Object, new Mock<ILimitedUseChanceService>().Object, new Mock<IAggroService>().Object, new RandomProvider(), new Mock<IRaidDamageService>().Object, RuneMock.Powerless(), new Mock<ILogger<HitQueue>>().Object, TestLocalizers.Log);

            var outcome = await queue.EnqueueAsync(Request(Fighter(), target) with { Skill = MakeSkill() with { DamagePercent = 50 } });

            Assert.AreEqual(100, outcome.Damage);
        }

        [TestMethod]
        public async Task ALandedHitDoesNotFinishBeforeTheCardIsApplied()
        {
            var target = Fighter(100, maxHp: 100);
            var attacker = Fighter();
            var calc = new Mock<IDamageCalculator>();
            calc.Setup(c => c.Calculate(It.IsAny<CombatStats>(), It.IsAny<CombatStats>(), It.IsAny<SkillInfo>()))
                .Returns(new DamageResult(10, SuPacketHitMode.SuccessAttack));
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(It.IsAny<IAliveEntity>())).Returns(new CombatStats());

            var buffs = new Mock<IBuffService>();
            var entered = new TaskCompletionSource();
            var applying = new TaskCompletionSource();
            buffs.Setup(b => b.InflictCardsAsync(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(),
                    It.IsAny<System.Collections.Generic.IReadOnlyList<BCardDto>>()))
                .Returns(() =>
                {
                    entered.TrySetResult();
                    return applying.Task;
                });

            var queue = new HitQueue(calc.Object, stats.Object, buffs.Object,
                new Mock<IRegenerationService>().Object, new Mock<IOnHitBuffService>().Object, new Mock<IDamageLeechService>().Object, new Mock<IDamageReflectionService>().Object, ManaShieldMock.Shieldless(), ManaShieldMock.Armourless(),
                new Mock<IDamageAbsorptionService>().Object, new Mock<IDamageTransferService>().Object, new Mock<NosCore.GameObject.Services.ExtraVitalsService.IExtraVitalsService>().Object,
                new Mock<ILimitedUseChanceService>().Object, new Mock<IAggroService>().Object, new RandomProvider(), new Mock<IRaidDamageService>().Object, RuneMock.Powerless(), new Mock<ILogger<HitQueue>>().Object, TestLocalizers.Log);
            var skill = MakeSkill() with { BCards = new[] { new BCardDto { Type = BCardType.CardType.AttackPower } } };

            var hit = queue.EnqueueAsync(Request(attacker, target) with { Skill = skill });

            try
            {
                Assert.AreSame(entered.Task, await Task.WhenAny(entered.Task, Task.Delay(5000)),
                    "the worker never reached the card application");

                // Now that the call is in flight, the hit must not be finished. The wait can only
                // fail in the safe direction: if the call is awaited the hit can never complete,
                // so the delay always wins.
                Assert.AreNotSame(hit, await Task.WhenAny(hit, Task.Delay(200)),
                    "the hit finished while the card was still being applied");
            }
            finally
            {
                // In a finally, or a failed assertion above would leave the queue's worker parked
                // on a gate nobody opens for the rest of the run.
                applying.TrySetResult();
            }

            await hit;
        }

        [TestMethod]
        public async Task KillingHitSkipsBuffApplication()
        {
            var target = Fighter(5, maxHp: 100);
            var attacker = Fighter();
            var buffs = new Mock<IBuffService>();
            var calc = new Mock<IDamageCalculator>();
            calc.Setup(c => c.Calculate(It.IsAny<CombatStats>(), It.IsAny<CombatStats>(), It.IsAny<SkillInfo>()))
                .Returns(new DamageResult(50, SuPacketHitMode.SuccessAttack));
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(It.IsAny<IAliveEntity>())).Returns(new CombatStats());

            var queue = new HitQueue(calc.Object, stats.Object, buffs.Object, new Mock<IRegenerationService>().Object, new Mock<IOnHitBuffService>().Object, new Mock<IDamageLeechService>().Object, new Mock<IDamageReflectionService>().Object, ManaShieldMock.Shieldless(), ManaShieldMock.Armourless(), new Mock<IDamageAbsorptionService>().Object, new Mock<IDamageTransferService>().Object, new Mock<NosCore.GameObject.Services.ExtraVitalsService.IExtraVitalsService>().Object, new Mock<ILimitedUseChanceService>().Object, new Mock<IAggroService>().Object, new RandomProvider(), new Mock<IRaidDamageService>().Object, RuneMock.Powerless(), new Mock<ILogger<HitQueue>>().Object, TestLocalizers.Log);
            var skill = MakeSkill() with { BCards = new[] { new BCardDto { Type = BCardType.CardType.AttackPower } } };

            await queue.EnqueueAsync(Request(attacker, target) with { Skill = skill });

            buffs.Verify(b => b.InflictCardsAsync(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(),
                It.IsAny<System.Collections.Generic.IReadOnlyList<BCardDto>>()), Times.Never);
        }

        [TestMethod]
        public async Task AFixedDamageBlowTakesExactlyItsDamageWhateverTheRoll()
        {
            var target = Fighter(1000, maxHp: 1000);
            var attacker = Fighter();
            var queue = BuildQueue(d => { d.Damage = 0; d.HitMode = SuPacketHitMode.Miss; });

            var outcome = await queue.EnqueueAsync(Request(attacker, target) with
            {
                Skill = MakeSkill() with { FixedDamage = 500 }
            });

            Assert.AreEqual(HitStatus.Landed, outcome.Status);
            Assert.AreEqual(500, outcome.Damage);
            Assert.AreEqual(500, target.Hp);
        }

        [TestMethod]
        public async Task MissHitsDoNotAffectHpOrHitList()
        {
            var target = Fighter(100, maxHp: 100);
            var attacker = Fighter();
            var queue = BuildQueue(d => { d.Damage = 0; d.HitMode = SuPacketHitMode.Miss; });

            var outcome = await queue.EnqueueAsync(Request(attacker, target));

            Assert.AreEqual(HitStatus.Missed, outcome.Status);
            Assert.AreEqual(100, target.Hp);
            Assert.AreEqual(0, target.HitList.Count);
        }

        // --- Type 37 subtype 31, "Decreases the opponent's HP by %s%%" ----------------------
        //
        // The blow is worth that share of the MAXIMUM HP, counted in whole hundredths, and nothing else.

        private BCardDto PercentOfHp(short percent) => new()
        {
            Type = BCardEffect.RecoveryAndDamagePercentDecreaseEnemyHp.Type(),
            SubType = BCardEffect.RecoveryAndDamagePercentDecreaseEnemyHp.SubType(),
            FirstData = percent
        };

        private HitQueue QueueDealing(int ordinaryDamage, IDamageLeechService? leech = null, IManaShieldService? shield = null,
            bool onyxDragon = false, IBattleStatsProvider? statsProvider = null, IRaidDamageService? raidDamage = null,
            IDamageAbsorptionService? absorption = null, IBuffService? buffs = null,
            SuPacketHitMode hitMode = SuPacketHitMode.SuccessAttack, IDamageReflectionService? reflection = null,
            IOnHitBuffService? onHit = null)
        {
            var calc = new Mock<IDamageCalculator>();
            calc.Setup(c => c.Calculate(It.IsAny<CombatStats>(), It.IsAny<CombatStats>(), It.IsAny<SkillInfo>()))
                .Returns(new DamageResult(ordinaryDamage, hitMode, onyxDragon));
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(It.IsAny<IAliveEntity>())).Returns(new CombatStats());
            return new HitQueue(calc.Object, statsProvider ?? stats.Object, buffs ?? new Mock<IBuffService>().Object,
                new Mock<IRegenerationService>().Object, onHit ?? new Mock<IOnHitBuffService>().Object,
                leech ?? new Mock<IDamageLeechService>().Object, reflection ?? new Mock<IDamageReflectionService>().Object, shield ?? ManaShieldMock.Shieldless(), ManaShieldMock.Armourless(),
                absorption ?? new Mock<IDamageAbsorptionService>().Object, new Mock<IDamageTransferService>().Object, new Mock<NosCore.GameObject.Services.ExtraVitalsService.IExtraVitalsService>().Object,
                new Mock<ILimitedUseChanceService>().Object, new Mock<IAggroService>().Object, new RandomProvider(), raidDamage ?? new Mock<IRaidDamageService>().Object, RuneMock.Powerless(), new Mock<ILogger<HitQueue>>().Object, TestLocalizers.Log);
        }

        [TestMethod]
        public async Task ALimitedDodgeThatLandsMakesTheDefenderDodgeAndALimitedHitBeatsIt()
        {
            var target = Fighter(500, maxHp: 1000);
            var attacker = Fighter();
            var seen = new List<(CombatStats Attacker, CombatStats Defender)>();
            var calc = new Mock<IDamageCalculator>();
            calc.Setup(c => c.Calculate(It.IsAny<CombatStats>(), It.IsAny<CombatStats>(), It.IsAny<SkillInfo>()))
                .Callback<CombatStats, CombatStats, SkillInfo>((a, d, _) => seen.Add((a, d)))
                .Returns(new DamageResult(10, SuPacketHitMode.SuccessAttack));
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(It.IsAny<IAliveEntity>())).Returns(new CombatStats());
            var limited = new Mock<ILimitedUseChanceService>();
            limited.Setup(l => l.TryDodge(target)).Returns(true);
            var queue = new HitQueue(calc.Object, stats.Object, new Mock<IBuffService>().Object,
                new Mock<IRegenerationService>().Object, new Mock<IOnHitBuffService>().Object,
                new Mock<IDamageLeechService>().Object, new Mock<IDamageReflectionService>().Object, ManaShieldMock.Shieldless(), ManaShieldMock.Armourless(),
                new Mock<IDamageAbsorptionService>().Object, new Mock<IDamageTransferService>().Object, new Mock<NosCore.GameObject.Services.ExtraVitalsService.IExtraVitalsService>().Object, limited.Object, new Mock<IAggroService>().Object, new RandomProvider(),
                new Mock<IRaidDamageService>().Object, RuneMock.Powerless(), new Mock<ILogger<HitQueue>>().Object, TestLocalizers.Log);

            await queue.EnqueueAsync(Request(attacker, target));
            limited.Setup(l => l.TryGuaranteeHit(attacker)).Returns(true);
            await queue.EnqueueAsync(Request(attacker, target));

            Assert.AreEqual(100, seen[0].Defender.GuaranteedDodgeChance);
            Assert.AreEqual(0, seen[1].Defender.GuaranteedDodgeChance);
            Assert.AreEqual(100, seen[1].Attacker.GuaranteedHitChance);
        }

        [TestMethod]
        [DataRow(BCardEffect.HpmpDecreaseRemainingHp, 70, 270, 1000)]
        [DataRow(BCardEffect.HpmpDecreaseRemainingMp, 20, 900, 800)]
        [DataRow(BCardEffect.HealingBurningAndCastingDecreaseHp, 500, 400, 1000)]
        [DataRow(BCardEffect.RecoveryAndDamagePercentHpReduced, 60, 300, 1000)]
        [DataRow(BCardEffect.HpmpDecreaseRemainingHp, 0, 900, 1000)]
        [DataRow(BCardEffect.HealingBurningAndCastingRestoreHp, 50, 900, 1000)]
        public async Task ASkillsOwnLineTakesFromTheBarsAfterItsBlow(BCardEffect effect, int first, int hp, int mp)
        {
            var target = (await World.CreateSessionAsync()).Character;
            (target.MaxHp, target.Hp, target.MaxMp, target.Mp) = (1050, 1000, 1000, 1000);
            var skill = MakeSkill() with { BCards = [new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = first }] };

            await QueueDealing(100, buffs: World.Create<BuffService>()).EnqueueAsync(Request(Fighter(), target, skill));

            Assert.AreEqual((hp, mp), (target.Hp, target.Mp));
        }

        [TestMethod]
        [DataRow(30, false)]
        [DataRow(31, true)]
        public async Task AMonsterThatFallsAtAShareOfItsHpDiesOnTheHitThatLeavesItWithLess(int damage, bool falls)
        {
            var monster = World.SpawnMonster(100);
            monster.FallsAtPercent = 70;

            var outcome = await QueueDealing(damage).EnqueueAsync(Request(Fighter(), monster));

            Assert.AreEqual(falls, outcome.Killed);
            Assert.AreEqual(falls, outcome.FellEarly);
            Assert.AreEqual(!falls, monster.IsAlive);
            Assert.AreEqual(100 - damage, monster.Hp);
        }

        [TestMethod]
        public async Task ALandedBlowIsReportedForTheRaidRankingBeforeTheHitCompletes()
        {
            var target = Fighter(50, maxHp: 1000);
            var attacker = Fighter();
            var raidDamage = new Mock<IRaidDamageService>();
            var request = Request(attacker, target);
            raidDamage.Setup(r => r.Landed(attacker, target, 100))
                .Callback(() => Assert.IsFalse(request.Completion.Task.IsCompleted));

            var outcome = await QueueDealing(100, raidDamage: raidDamage.Object).EnqueueAsync(request);

            Assert.IsTrue(outcome.Killed);
            raidDamage.Verify(r => r.Landed(attacker, target, 100), Times.Once);
        }

        [TestMethod]
        public async Task ABlowFromAnEnemyCountsForTheEffectsThatStopOnDamage()
        {
            var target = Fighter(500, maxHp: 1000);
            var buffs = new Mock<IBuffService>();

            await QueueDealing(100, buffs: buffs.Object).EnqueueAsync(Request(Fighter(), target));

            buffs.Verify(b => b.CountDamageTakenAsync(target, 100), Times.Once);
            buffs.Verify(b => b.CountDamageTakenAsync(It.IsAny<IAliveEntity>(), It.IsAny<int>()), Times.Once);
        }

        [TestMethod]
        [DataRow(SuPacketHitMode.SuccessAttack, true)]
        [DataRow(SuPacketHitMode.Miss, false)]
        public async Task OnlyABlowThatLandsEndsTheHidingOfTheStruck(SuPacketHitMode hitMode, bool ends)
        {
            var target = Fighter(500, maxHp: 1000);
            var buffs = new Mock<IBuffService>();
            buffs.Setup(b => b.HasEffect(target, BCardEffect.SpecialActionsHide)).Returns(true);

            await QueueDealing(100, buffs: buffs.Object, hitMode: hitMode).EnqueueAsync(Request(Fighter(), target));

            buffs.Verify(b => b.RemoveEffectAsync(target, BCardEffect.SpecialActionsHide), ends ? Times.Once : Times.Never);
        }

        [TestMethod]
        public async Task AMissIsNotReportedForTheRaidRanking()
        {
            var target = Fighter(500, maxHp: 1000);
            var raidDamage = new Mock<IRaidDamageService>();

            await QueueDealing(0, raidDamage: raidDamage.Object).EnqueueAsync(Request(Fighter(), target));

            raidDamage.Verify(r => r.Landed(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<int>()), Times.Never);
        }

        // The share is counted in whole hundredths of the maximum: 25 % of 156 HP is 25 hundredths of 1 HP.
        [TestMethod]
        [DataRow(400, 25, 100)]
        [DataRow(156, 25, 25)]
        [DataRow(32715, 3, 981)]
        [DataRow(80, 25, 1)]
        public async Task EveryHitOnAMonsterThatLosesAFixedShareTakesThatShareOfItsMaximumHp(int maxHp, int percent, int expected)
        {
            var target = Fighter(maxHp, maxHp: maxHp);
            var attacker = Fighter();
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(target)).Returns(new CombatStats { MaxHpPercentPerHit = percent });
            var queue = QueueDealing(9999, statsProvider: stats.Object);

            var outcome = await queue.EnqueueAsync(Request(attacker, target));

            Assert.AreEqual(expected, outcome.Damage);
            Assert.AreEqual(maxHp - expected, target.Hp);
        }

        // 3 000 HP over 28 hits is 107 a hit, for a critical and for the weakest blow alike.
        [TestMethod]
        [DataRow(1, SuPacketHitMode.SuccessAttack)]
        [DataRow(99999, SuPacketHitMode.CriticalAttack)]
        public async Task EveryHitTakesTheSameShareOfAMonsterKilledByANumberOfHits(int rolled, SuPacketHitMode hitMode)
        {
            var target = Fighter(3000, maxHp: 3000);
            var attacker = Fighter();
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(target)).Returns(new CombatStats { HitsToKill = 28 });
            var queue = QueueDealing(rolled, statsProvider: stats.Object, hitMode: hitMode);
            var percentLoss = MakeSkill() with
            {
                BCards = [new BCardDto { Type = BCardType.CardType.RecoveryAndDamagePercent, SubType = 31, FirstData = 50 }],
            };

            var outcome = await queue.EnqueueAsync(Request(attacker, target) with { Skill = percentLoss });

            Assert.AreEqual(107, outcome.Damage);
            Assert.AreEqual(2893, target.Hp);
        }

        [TestMethod]
        public async Task ADebuffOnlySkillLandsItsCardsWithoutDamage()
        {
            var target = Fighter(600, maxHp: 1000);
            var attacker = Fighter();
            var buffs = new Mock<IBuffService>();
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(It.IsAny<IAliveEntity>())).Returns(new CombatStats());
            var calc = new Mock<IDamageCalculator>();
            calc.Setup(c => c.Calculate(It.IsAny<CombatStats>(), It.IsAny<CombatStats>(), It.IsAny<SkillInfo>()))
                .Returns(new DamageResult(300, SuPacketHitMode.SuccessAttack));
            var queue = new HitQueue(calc.Object, stats.Object, buffs.Object, new Mock<IRegenerationService>().Object,
                new Mock<IOnHitBuffService>().Object, new Mock<IDamageLeechService>().Object, new Mock<IDamageReflectionService>().Object,
                ManaShieldMock.Shieldless(), ManaShieldMock.Armourless(), new Mock<IDamageAbsorptionService>().Object, new Mock<IDamageTransferService>().Object, new Mock<NosCore.GameObject.Services.ExtraVitalsService.IExtraVitalsService>().Object, new Mock<ILimitedUseChanceService>().Object, new Mock<IAggroService>().Object, new RandomProvider(), new Mock<IRaidDamageService>().Object, RuneMock.Powerless(), new Mock<ILogger<HitQueue>>().Object, TestLocalizers.Log);
            var skill = MakeSkill() with
            {
                Kind = SkillKind.Debuff,
                BCards = new[] { new BCardDto { Type = BCardType.CardType.Buff, FirstData = 400, SecondData = 144 } },
            };

            var outcome = await queue.EnqueueAsync(Request(attacker, target) with { Skill = skill });

            Assert.AreEqual(HitStatus.Landed, outcome.Status);
            Assert.AreEqual(0, outcome.Damage);
            Assert.AreEqual(SuPacketHitMode.NoDamageSuccess, outcome.HitMode);
            Assert.AreEqual(600, target.Hp);
            buffs.Verify(b => b.InflictCardsAsync(target, attacker, skill.BCards), Times.Once);
        }

        [TestMethod]
        public async Task ADodgeHandsTheTargetToTheDodgeRecovery()
        {
            var target = Fighter(600, maxHp: 1000);
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(It.IsAny<IAliveEntity>())).Returns(new CombatStats());
            var calc = new Mock<IDamageCalculator>();
            calc.Setup(c => c.Calculate(It.IsAny<CombatStats>(), It.IsAny<CombatStats>(), It.IsAny<SkillInfo>()))
                .Returns(new DamageResult(0, SuPacketHitMode.Miss));
            var leech = new Mock<IDamageLeechService>();
            var queue = new HitQueue(calc.Object, stats.Object, new Mock<IBuffService>().Object, new Mock<IRegenerationService>().Object,
                new Mock<IOnHitBuffService>().Object, leech.Object, new Mock<IDamageReflectionService>().Object,
                ManaShieldMock.Shieldless(), ManaShieldMock.Armourless(), new Mock<IDamageAbsorptionService>().Object, new Mock<IDamageTransferService>().Object, new Mock<NosCore.GameObject.Services.ExtraVitalsService.IExtraVitalsService>().Object, new Mock<ILimitedUseChanceService>().Object, new Mock<IAggroService>().Object, new RandomProvider(), new Mock<IRaidDamageService>().Object, RuneMock.Powerless(), new Mock<ILogger<HitQueue>>().Object, TestLocalizers.Log);

            var outcome = await queue.EnqueueAsync(Request(Fighter(), target));

            Assert.AreEqual(HitStatus.Missed, outcome.Status);
            leech.Verify(l => l.DodgedAsync(target), Times.Once);
        }

        [TestMethod]
        public async Task ADodgedBlowNamesWhoDealtIt()
        {
            var (attacker, target) = (Fighter(), Fighter());
            var onHit = new Mock<IOnHitBuffService>();

            await QueueDealing(0, hitMode: SuPacketHitMode.Miss, onHit: onHit.Object).EnqueueAsync(Request(attacker, target));

            onHit.Verify(o => o.DodgedAsync(attacker, target, It.IsAny<IReadOnlyList<BCardDto>>()), Times.Once);
        }

        [TestMethod]
        public async Task TheOnyxDragonTakesHalfTheHitAgain()
        {
            var target = Fighter(600, maxHp: 1000);
            var attacker = Fighter();

            var outcome = await QueueDealing(100, onyxDragon: true).EnqueueAsync(Request(attacker, target));

            Assert.AreEqual(100, outcome.Damage);
            Assert.AreEqual(50, outcome.OnyxDamage);
            Assert.AreEqual(450, target.Hp);
            Assert.AreEqual(150, target.HitList[attacker.Entity]);
        }

        [TestMethod]
        public async Task TheOnyxDragonsShareCanKill()
        {
            var target = Fighter(120, maxHp: 1000);

            var outcome = await QueueDealing(100, onyxDragon: true).EnqueueAsync(Request(Fighter(), target));

            Assert.IsTrue(outcome.Killed);
            Assert.AreEqual(0, target.Hp);
        }

        [TestMethod]
        public async Task WithoutTheDragonTheHitIsAlone()
        {
            var target = Fighter(600, maxHp: 1000);

            var outcome = await QueueDealing(100).EnqueueAsync(Request(Fighter(), target));

            Assert.AreEqual(0, outcome.OnyxDamage);
            Assert.AreEqual(500, target.Hp);
        }

        [TestMethod]
        public async Task WhatTheManaShieldPaysNeverReachesHp()
        {
            var target = Fighter(600, maxHp: 1000);
            var shield = new Mock<IManaShieldService>();
            shield.Setup(s => s.AbsorbAsync(target, 100)).ReturnsAsync(75);

            await QueueDealing(100, shield: shield.Object).EnqueueAsync(Request(Fighter(), target));

            Assert.AreEqual(525, target.Hp);
        }

        [TestMethod]
        public async Task AShareTakenFromHpInsteadOfTheBlowIsWhatTheAttackerDealt()
        {
            var target = Fighter(600, maxHp: 1000);
            var attacker = Fighter();
            var absorption = new Mock<IDamageAbsorptionService>();
            absorption.Setup(a => a.Absorb(target, 400)).Returns(120);

            var outcome = await QueueDealing(400, absorption: absorption.Object).EnqueueAsync(Request(attacker, target));

            Assert.AreEqual(480, target.Hp);
            Assert.AreEqual(120, outcome.Damage);
            Assert.AreEqual(120, target.HitList[attacker.Entity]);
        }

        [TestMethod]
        public async Task AShareTakenFromHpThatKillsCreditsTheAttacker()
        {
            var target = Fighter(100, maxHp: 1000);
            var attacker = Fighter();
            var absorption = new Mock<IDamageAbsorptionService>();
            absorption.Setup(a => a.Absorb(target, 400)).Returns(120);

            var outcome = await QueueDealing(400, absorption: absorption.Object).EnqueueAsync(Request(attacker, target));

            Assert.IsTrue(outcome.Killed);
            Assert.AreEqual(100, target.HitList[attacker.Entity]);
        }

        [TestMethod]
        public async Task AnAbsorbedBlowThatHealsShowsNoDamage()
        {
            var target = Fighter(600, maxHp: 1000);
            var absorption = new Mock<IDamageAbsorptionService>();
            absorption.Setup(a => a.Absorb(target, 400)).Returns(-120);

            var outcome = await QueueDealing(400, absorption: absorption.Object).EnqueueAsync(Request(Fighter(), target));

            Assert.AreEqual(720, target.Hp);
            Assert.AreEqual(0, outcome.Damage);
        }

        [TestMethod]
        public async Task TheAttackerLeechesOnWhatTheTargetActuallyLost()
        {
            var target = Fighter(600, maxHp: 1000);
            var attacker = Fighter();
            var leech = new Mock<IDamageLeechService>();

            await QueueDealing(10, leech.Object).EnqueueAsync(Request(attacker, target) with
            {
                Skill = MakeSkill() with { BCards = new[] { PercentOfHp(50) } }
            });

            leech.Verify(l => l.ApplyAsync(attacker, 500), Times.Once);
        }

        [TestMethod]
        public async Task AKillingBlowLeechesOnlyOnTheHpThatWasLeft()
        {
            var target = Fighter(200, maxHp: 1000);
            var attacker = Fighter();
            var leech = new Mock<IDamageLeechService>();

            await QueueDealing(1, leech.Object).EnqueueAsync(Request(attacker, target) with
            {
                Skill = MakeSkill() with { BCards = new[] { PercentOfHp(90) } }
            });

            leech.Verify(l => l.ApplyAsync(attacker, 200), Times.Once);
        }

        [TestMethod]
        public async Task OnePlayerHittingAnotherDealsHalfTheDamage()
        {
            var (attacker, target) = await TwoPlayersAsync();

            await QueueDealing(100).EnqueueAsync(Request(attacker, target) with { Skill = MakeSkill() });

            Assert.AreEqual(950, target.Hp);
        }

        private async Task<(PlayerComponentBundle Attacker, PlayerComponentBundle Target)> TwoPlayersAsync()
        {
            var attacker = (await World.CreateSessionAsync()).Character;
            var target = (await World.CreateSessionAsync()).Character;
            target.MaxHp = 1000;
            target.Hp = 1000;
            return (attacker, target);
        }

        [TestMethod]
        public async Task AKnockedOutMateIsNoLongerAlive()
        {
            var session = await World.CreateSessionAsync();
            var pet = TestMates.Pet(session.Character.CharacterId);
            session.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(session.Character, session.Character.MapInstance, 5, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            var mate = pet.Entity.NotNull();
            mate.Hp = 50;

            var outcome = await QueueDealing(100).EnqueueAsync(Request(Fighter(), mate));

            Assert.IsTrue(outcome.Killed);
            Assert.IsFalse(mate.IsAlive);
        }

        [TestMethod]
        public async Task ThePercentageComesOffTheMaximumAndNotTheCurrentHp()
        {
            // Half of the maximum is 500. Off the current 600 it would be 300.
            var target = Fighter(600, maxHp: 1000);
            var attacker = Fighter();

            await QueueDealing(10).EnqueueAsync(Request(attacker, target) with
            {
                Skill = MakeSkill() with { BCards = new[] { PercentOfHp(50) } }
            });

            Assert.AreEqual(100, target.Hp);
        }

        [TestMethod]
        [DataRow(1, SuPacketHitMode.SuccessAttack)]
        [DataRow(99999, SuPacketHitMode.CriticalAttack)]
        public async Task APercentageBlowIsWorthWholeHundredthsOfTheMaximumHpWhateverWasRolled(int rolled, SuPacketHitMode hitMode)
        {
            var target = Fighter(12345, maxHp: 12345);

            var outcome = await QueueDealing(rolled, hitMode: hitMode, onyxDragon: true).EnqueueAsync(Request(Fighter(), target) with
            {
                Skill = MakeSkill() with { BCards = [PercentOfHp(11)] }
            });

            Assert.AreEqual(1353, outcome.Damage);
            Assert.AreEqual(0, outcome.OnyxDamage);
            Assert.AreEqual(12345 - 1353, target.Hp);
        }

        [TestMethod]
        public async Task APercentageBlowThatMissesTakesNothing()
        {
            var target = Fighter(1000, maxHp: 1000);

            await QueueDealing(0, hitMode: SuPacketHitMode.Miss).EnqueueAsync(Request(Fighter(), target) with
            {
                Skill = MakeSkill() with { BCards = [PercentOfHp(50)] }
            });

            Assert.AreEqual(1000, target.Hp);
        }

        [TestMethod]
        public async Task WithoutTheEffectOnlyTheOrdinaryDamageLands()
        {
            var target = Fighter(600, maxHp: 1000);
            var attacker = Fighter();

            await QueueDealing(10).EnqueueAsync(Request(attacker, target) with { Skill = MakeSkill() });

            Assert.AreEqual(590, target.Hp);
        }

        // Two slots on one skill add up: the loop must not stop at the first.
        [TestMethod]
        public async Task TwoDeclarationsOnOneSkillBothCount()
        {
            var target = Fighter(1000, maxHp: 1000);
            var attacker = Fighter();

            await QueueDealing(1).EnqueueAsync(Request(attacker, target) with
            {
                Skill = MakeSkill() with { BCards = new[] { PercentOfHp(20), PercentOfHp(30) } }
            });

            Assert.AreEqual(500, target.Hp);
        }

        // It goes through the ordinary death rather than being floored short of it.
        [TestMethod]
        public async Task ThePercentageDamageCanKillAndTheDeathIsTheOrdinaryOne()
        {
            var target = Fighter(200, maxHp: 1000);
            var attacker = Fighter();

            var outcome = await QueueDealing(1).EnqueueAsync(Request(attacker, target) with
            {
                Skill = MakeSkill() with { BCards = new[] { PercentOfHp(90) } }
            });

            Assert.AreEqual(0, target.Hp);
            Assert.IsTrue(outcome.Killed);
            Assert.IsFalse(target.IsAlive);
        }

        // Subtype 32 hits the caster, and no skill in the file declares it. Reading it here would
        // take the HP off the wrong entity.
        [TestMethod]
        public async Task TheSelfInflictedSubtypeIsNotReadAsIfItHitTheTarget()
        {
            var target = Fighter(1000, maxHp: 1000);
            var attacker = Fighter();
            var selfInflicted = new BCardDto
            {
                Type = BCardEffect.RecoveryAndDamagePercentDecreaseSelfHp.Type(),
                SubType = BCardEffect.RecoveryAndDamagePercentDecreaseSelfHp.SubType(),
                FirstData = 50
            };

            await QueueDealing(1).EnqueueAsync(Request(attacker, target) with
            {
                Skill = MakeSkill() with { BCards = new[] { selfInflicted } }
            });

            // Only the ordinary point of damage: the self-inflicted subtype took nothing here.
            Assert.AreEqual(999, target.Hp);
        }

        private static BCardDto Card(BCardEffect effect, short first, short second) => new()
        {
            Type = effect.Type(),
            SubType = effect.SubType(),
            FirstData = first,
            SecondData = second
        };

        [TestMethod]
        [DataRow((short)8, 299)]
        [DataRow((short)7, 999)]
        public async Task TheFarStrikeTakesItsShareOnlyBeyondItsDistance(short distance, int hpLeft)
        {
            var attacker = Fighter(x: 10, y: 10);
            var target = Fighter(1000, maxHp: 1000, x: 10, y: (short)(10 + distance));

            await QueueDealing(1).EnqueueAsync(Request(attacker, target) with
            {
                Skill = MakeSkill() with { BCards = new[] { Card(BCardEffect.BossMonstersSkillInflictDamageAfter, 7, 70) } }
            });

            Assert.AreEqual(hpLeft, target.Hp);
        }

        [TestMethod]
        [DataRow((short)4, 299)]
        [DataRow((short)5, 999)]
        public async Task TheCloseStrikeTakesItsShareOnlyWithinItsDistance(short distance, int hpLeft)
        {
            var attacker = Fighter(x: 10, y: 10);
            var target = Fighter(1000, maxHp: 1000, x: (short)(10 + distance), y: 10);

            await QueueDealing(1).EnqueueAsync(Request(attacker, target) with
            {
                Skill = MakeSkill() with { BCards = new[] { Card(BCardEffect.FourthGlacernonFamilyRaidAllInFieldReceiveDamage, 4, 70) } }
            });

            Assert.AreEqual(hpLeft, target.Hp);
        }

        [TestMethod]
        [DataRow(true, false)]
        [DataRow(false, true)]
        public async Task ABlowThatWouldKillLeavesOneHpWhenTheVictimCannotDieOrTheAttackerCannotKill(bool cannotKill, bool cannotDie)
        {
            var attacker = Fighter();
            var target = Fighter(50, maxHp: 1000);
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(attacker)).Returns(new CombatStats { CannotKill = cannotKill });
            stats.Setup(s => s.GetStats(target)).Returns(new CombatStats { CannotDie = cannotDie });

            var outcome = await QueueDealing(500, statsProvider: stats.Object).EnqueueAsync(Request(attacker, target));

            Assert.AreEqual(1, target.Hp);
            Assert.IsFalse(outcome.Killed);
            Assert.IsTrue(target.IsAlive);
            Assert.AreEqual(49, target.HitList.Values.Sum());
        }

        [TestMethod]
        public async Task ABlowOnATargetHeldAtOneHpEarnsNoCreditButStillCountsAsTheFirst()
        {
            var player = (await World.CreateSessionAsync()).Character;
            var target = World.SpawnMonster(1, player.PositionX, player.PositionY, maxHp: 1000, map: player.MapInstance);
            target.Hp = 1;
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(It.IsAny<IAliveEntity>())).Returns(new CombatStats { CannotDie = true });

            await QueueDealing(500, statsProvider: stats.Object).EnqueueAsync(Request(player, target));

            Assert.AreEqual((0, player.CharacterId), (target.HitList.Values.Sum(), target.FirstHitCharacterId));
        }

        [TestMethod]
        public async Task AMissStillCountsAsTheFirstStrike()
        {
            var missing = (await World.CreateSessionAsync()).Character;
            var landing = (await World.CreateSessionAsync()).Character;
            var target = World.SpawnMonster(1, missing.PositionX, missing.PositionY, maxHp: 1000, map: missing.MapInstance);

            await QueueDealing(0, hitMode: SuPacketHitMode.Miss).EnqueueAsync(Request(missing, target));
            await QueueDealing(10).EnqueueAsync(Request(landing, target));

            Assert.AreEqual(missing.CharacterId, target.FirstHitCharacterId);
            Assert.IsFalse(target.HitList.ContainsKey(missing.Entity));
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task ADebuffCountsAsTheFirstStrikeOnlyOnTheTargetItWasAimedAt(bool aimedAt)
        {
            var caster = (await World.CreateSessionAsync()).Character;
            var target = World.SpawnMonster(1, caster.PositionX, caster.PositionY, maxHp: 1000, map: caster.MapInstance);

            await QueueDealing(0).EnqueueAsync(Request(caster, target) with
            {
                Skill = MakeSkill() with { Kind = SkillKind.Debuff, BCards = [Card(BCardEffect.BuffChanceCausing, 100, 7)] },
                IsPrimaryTarget = aimedAt
            });

            Assert.AreEqual(aimedAt ? caster.CharacterId : null, target.FirstHitCharacterId);
        }

        [TestMethod]
        public async Task ASkillThatCannotKillLeavesOneHp()
        {
            var target = Fighter(50, maxHp: 1000);

            var outcome = await QueueDealing(500).EnqueueAsync(Request(Fighter(), target) with
            {
                Skill = MakeSkill() with { BCards = new[] { Card(BCardEffect.NoDefeatAndNoDamageDecreaseHpNoKill, 0, 0) } }
            });

            Assert.AreEqual(1, target.Hp);
            Assert.IsFalse(outcome.Killed);
        }

        [TestMethod]
        [DataRow(true, 200, SuPacketHitMode.Miss, 0)]
        [DataRow(false, 0, SuPacketHitMode.SuccessAttack, 200)]
        public async Task ABlockedBlowIsAMissCarryingItsDamageAndTakesNoHp(bool keepsHp, int hp, SuPacketHitMode hitMode, int credited)
        {
            var attacker = Fighter();
            var target = Fighter(200, maxHp: 200);
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(attacker)).Returns(new CombatStats());
            stats.Setup(s => s.GetStats(target)).Returns(new CombatStats { KeepsHp = keepsHp });

            var outcome = await QueueDealing(500, statsProvider: stats.Object).EnqueueAsync(Request(attacker, target));

            Assert.AreEqual((HitStatus.Landed, 500, hitMode), (outcome.Status, outcome.Damage, outcome.HitMode));
            Assert.AreEqual(hp, target.Hp);
            Assert.AreEqual(credited, target.HitList.Values.Sum());
        }

        [TestMethod]
        [DataRow(500, SuPacketHitMode.SuccessAttack, 1)]
        [DataRow(0, SuPacketHitMode.Miss, 0)]
        public async Task AnAbsorbedBlowTakesNoHpAndChargesItsTargetOnce(int damage, SuPacketHitMode rolled, int charges)
        {
            var attacker = Fighter();
            var target = Fighter(200, maxHp: 200);
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(attacker)).Returns(new CombatStats());
            stats.Setup(s => s.GetStats(target)).Returns(new CombatStats { AbsorbsBlows = true });
            var onHit = new Mock<IOnHitBuffService>();

            var outcome = await QueueDealing(damage, statsProvider: stats.Object, hitMode: rolled, onHit: onHit.Object)
                .EnqueueAsync(Request(attacker, target));

            Assert.AreEqual((damage, SuPacketHitMode.Miss, 200), (outcome.Damage, outcome.HitMode, target.Hp));
            onHit.Verify(o => o.AbsorbedAsync(target), Times.Exactly(charges));
        }

        [TestMethod]
        public async Task ABlowOnLockedHpShowsItsDamageAndTakesNoHp()
        {
            var attacker = Fighter();
            var target = Fighter(200, maxHp: 200);
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(attacker)).Returns(new CombatStats());
            stats.Setup(s => s.GetStats(target)).Returns(new CombatStats { HpLocked = true });

            var outcome = await QueueDealing(500, statsProvider: stats.Object).EnqueueAsync(Request(attacker, target));

            Assert.AreEqual((HitStatus.Landed, 500, SuPacketHitMode.SuccessAttack), (outcome.Status, outcome.Damage, outcome.HitMode));
            Assert.AreEqual((200, 0), (target.Hp, target.HitList.Values.Sum()));
        }

        [TestMethod]
        public async Task ABlockedCriticalIsStillReflectedAndHealsNoLifeStealer()
        {
            var attacker = Fighter();
            var target = Fighter(200, maxHp: 200);
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(attacker)).Returns(new CombatStats());
            stats.Setup(s => s.GetStats(target)).Returns(new CombatStats { KeepsHp = true });
            var reflection = new Mock<IDamageReflectionService>();
            var leech = new Mock<IDamageLeechService>();

            await QueueDealing(500, leech.Object, statsProvider: stats.Object, hitMode: SuPacketHitMode.CriticalAttack,
                reflection: reflection.Object).EnqueueAsync(Request(attacker, target));

            reflection.Verify(r => r.ReflectAsync(target, attacker, 500, true), Times.Once);
            leech.Verify(l => l.ApplyAsync(attacker, 0), Times.Once);
        }

        private static HitRequest Request(IAliveEntity attacker, IAliveEntity target, SkillInfo? skill = null) => new(
            Origin: attacker,
            Target: target,
            Skill: skill ?? MakeSkill(),
            IsPrimaryTarget: true,
            Completion: new TaskCompletionSource<HitOutcome>(TaskCreationOptions.RunContinuationsAsynchronously),
            Cancellation: CancellationToken.None);

        private static HitQueue BuildQueue(Action<MutableDamage> configure)
        {
            var damageTemplate = new MutableDamage { Damage = 0, HitMode = SuPacketHitMode.SuccessAttack };
            configure(damageTemplate);
            var calc = new Mock<IDamageCalculator>();
            calc.Setup(c => c.Calculate(It.IsAny<CombatStats>(), It.IsAny<CombatStats>(), It.IsAny<SkillInfo>()))
                .Returns(() => new DamageResult(damageTemplate.Damage, damageTemplate.HitMode));

            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(It.IsAny<IAliveEntity>())).Returns(new CombatStats());

            return new HitQueue(calc.Object, stats.Object, new Mock<IBuffService>().Object, new Mock<IRegenerationService>().Object, new Mock<IOnHitBuffService>().Object, new Mock<IDamageLeechService>().Object, new Mock<IDamageReflectionService>().Object, ManaShieldMock.Shieldless(), ManaShieldMock.Armourless(), new Mock<IDamageAbsorptionService>().Object, new Mock<IDamageTransferService>().Object, new Mock<NosCore.GameObject.Services.ExtraVitalsService.IExtraVitalsService>().Object, new Mock<ILimitedUseChanceService>().Object, new Mock<IAggroService>().Object, new RandomProvider(), new Mock<IRaidDamageService>().Object, RuneMock.Powerless(), new Mock<ILogger<HitQueue>>().Object, TestLocalizers.Log);
        }

        private class MutableDamage
        {
            public int Damage;
            public SuPacketHitMode HitMode;
        }

        private IAliveEntity Fighter(int hp = 100, int maxHp = 100, short x = 1, short y = 1) =>
            World.SpawnMonster(hp, x, y, maxHp: maxHp);
    }
}
