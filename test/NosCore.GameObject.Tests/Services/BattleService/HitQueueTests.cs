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
        private static SkillInfo MakeSkill() => new(
            SkillVnum: 1, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
            Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0, TargetType: 0,
            Element: 0, Duration: 0, MpCost: 0, BCards: Array.Empty<BCardDto>());

        [TestMethod]
        public async Task EnqueueLandedHitSubtractsDamage()
        {
            var target = new FakeBattleEntity { Hp = 100, MaxHp = 100 };
            var attacker = new FakeBattleEntity();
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
            var target = new FakeBattleEntity { Hp = 200, MaxHp = 200 };
            var a = new FakeBattleEntity { VisualId = 1, Entity = Entity.Null };
            var b = new FakeBattleEntity { VisualId = 2, Entity = Entity.Null };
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
            var target = new FakeBattleEntity { Hp = 0, MaxHp = 100 };
            var attacker = new FakeBattleEntity();
            var queue = BuildQueue(d => d.Damage = 50);

            var outcome = await queue.EnqueueAsync(Request(attacker, target));

            Assert.AreEqual(HitStatus.Cancelled, outcome.Status);
            Assert.AreEqual(0, outcome.Damage);
        }

        [TestMethod]
        public async Task LandedHitAppliesSkillBuffsWhenSkillHasDuration()
        {
            var target = new FakeBattleEntity { Hp = 100, MaxHp = 100 };
            var attacker = new FakeBattleEntity();
            var buffs = new Mock<IBuffService>();
            var calc = new Mock<IDamageCalculator>();
            calc.Setup(c => c.Calculate(It.IsAny<CombatStats>(), It.IsAny<CombatStats>(), It.IsAny<SkillInfo>()))
                .Returns(new DamageResult(10, SuPacketHitMode.SuccessAttack));
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(It.IsAny<IAliveEntity>())).Returns(new CombatStats());

            var queue = new HitQueue(calc.Object, stats.Object, buffs.Object, new Mock<IRegenerationService>().Object, new Mock<IVitalityService>().Object, new Mock<IOnHitBuffService>().Object, new Mock<IDamageLeechService>().Object, new Mock<IDamageReflectionService>().Object, ManaShieldMock.Shieldless(), ManaShieldMock.Armourless(), new Mock<IDamageAbsorptionService>().Object, new Mock<ILimitedUseChanceService>().Object, new Mock<IAggroService>().Object, new RandomProvider(), new Mock<IRaidDamageService>().Object, new Mock<ILogger<HitQueue>>().Object, new Mock<ILogLanguageLocalizer<LogLanguageKey>>().Object);
            var skill = MakeSkill() with
            {
                SkillVnum = 7,
                Duration = 100,
                BCards = new[] { new BCardDto { Type = BCardType.CardType.AttackPower /*AttackPower*/, FirstData = 10 } },
            };
            var request = Request(attacker, target) with { Skill = skill };

            await queue.EnqueueAsync(request);

            buffs.Verify(b => b.ApplySkillBuffAsync(target, (short)7, (short)100, skill.BCards, attacker), Times.Once);

            buffs.Verify(b => b.InflictCardsAsync(target, attacker, skill.BCards), Times.Once);
        }

        [TestMethod]
        public async Task ALandedHitDoesNotFinishBeforeTheCardIsApplied()
        {
            var target = new FakeBattleEntity { Hp = 100, MaxHp = 100 };
            var attacker = new FakeBattleEntity();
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
                new Mock<IRegenerationService>().Object, new Mock<IVitalityService>().Object, new Mock<IOnHitBuffService>().Object, new Mock<IDamageLeechService>().Object, new Mock<IDamageReflectionService>().Object, ManaShieldMock.Shieldless(), ManaShieldMock.Armourless(),
                new Mock<IDamageAbsorptionService>().Object,
                new Mock<ILimitedUseChanceService>().Object, new Mock<IAggroService>().Object, new RandomProvider(), new Mock<IRaidDamageService>().Object, new Mock<ILogger<HitQueue>>().Object, new Mock<ILogLanguageLocalizer<LogLanguageKey>>().Object);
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
            var target = new FakeBattleEntity { Hp = 5, MaxHp = 100 };
            var attacker = new FakeBattleEntity();
            var buffs = new Mock<IBuffService>();
            var calc = new Mock<IDamageCalculator>();
            calc.Setup(c => c.Calculate(It.IsAny<CombatStats>(), It.IsAny<CombatStats>(), It.IsAny<SkillInfo>()))
                .Returns(new DamageResult(50, SuPacketHitMode.SuccessAttack));
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(It.IsAny<IAliveEntity>())).Returns(new CombatStats());

            var queue = new HitQueue(calc.Object, stats.Object, buffs.Object, new Mock<IRegenerationService>().Object, new Mock<IVitalityService>().Object, new Mock<IOnHitBuffService>().Object, new Mock<IDamageLeechService>().Object, new Mock<IDamageReflectionService>().Object, ManaShieldMock.Shieldless(), ManaShieldMock.Armourless(), new Mock<IDamageAbsorptionService>().Object, new Mock<ILimitedUseChanceService>().Object, new Mock<IAggroService>().Object, new RandomProvider(), new Mock<IRaidDamageService>().Object, new Mock<ILogger<HitQueue>>().Object, new Mock<ILogLanguageLocalizer<LogLanguageKey>>().Object);
            var skill = MakeSkill() with { Duration = 100, BCards = new[] { new BCardDto { Type = BCardType.CardType.AttackPower } } };

            await queue.EnqueueAsync(Request(attacker, target) with { Skill = skill });

            buffs.Verify(b => b.ApplySkillBuffAsync(It.IsAny<IAliveEntity>(), It.IsAny<short>(), It.IsAny<short>(), It.IsAny<System.Collections.Generic.IReadOnlyList<BCardDto>>(), It.IsAny<IAliveEntity>()), Times.Never);

            buffs.Verify(b => b.InflictCardsAsync(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(),
                It.IsAny<System.Collections.Generic.IReadOnlyList<BCardDto>>()), Times.Never);
        }

        [TestMethod]
        public async Task AFixedDamageBlowTakesExactlyItsDamageWhateverTheRoll()
        {
            var target = new FakeBattleEntity { Hp = 1000, MaxHp = 1000 };
            var attacker = new FakeBattleEntity();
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
            var target = new FakeBattleEntity { Hp = 100, MaxHp = 100 };
            var attacker = new FakeBattleEntity();
            var queue = BuildQueue(d => { d.Damage = 0; d.HitMode = SuPacketHitMode.Miss; });

            var outcome = await queue.EnqueueAsync(Request(attacker, target));

            Assert.AreEqual(HitStatus.Missed, outcome.Status);
            Assert.AreEqual(100, target.Hp);
            Assert.AreEqual(0, target.HitList.Count);
        }

        // --- Type 37 subtype 31, "Decreases the opponent's HP by %s%%" ----------------------
        //
        // 112 of the 122 declarations on skills are this subtype, and the case was not read at
        // all. The percentage comes off MAXIMUM HP - our assumption, stated in the code, because
        // the file says only "HP by %s%%". These pin it: read off current HP every number below
        // changes, and nothing would raise.

        private BCardDto PercentOfHp(short percent) => new()
        {
            Type = BCardEffect.RecoveryAndDamagePercentDecreaseEnemyHp.Type(),
            SubType = BCardEffect.RecoveryAndDamagePercentDecreaseEnemyHp.SubType(),
            FirstData = percent
        };

        private HitQueue QueueDealing(int ordinaryDamage, IDamageLeechService? leech = null, IManaShieldService? shield = null,
            bool onyxDragon = false, IBattleStatsProvider? statsProvider = null, IRaidDamageService? raidDamage = null,
            IDamageAbsorptionService? absorption = null, IBuffService? buffs = null)
        {
            var calc = new Mock<IDamageCalculator>();
            calc.Setup(c => c.Calculate(It.IsAny<CombatStats>(), It.IsAny<CombatStats>(), It.IsAny<SkillInfo>()))
                .Returns(new DamageResult(ordinaryDamage, SuPacketHitMode.SuccessAttack, onyxDragon));
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(It.IsAny<IAliveEntity>())).Returns(new CombatStats());
            return new HitQueue(calc.Object, statsProvider ?? stats.Object, buffs ?? new Mock<IBuffService>().Object,
                new Mock<IRegenerationService>().Object, new Mock<IVitalityService>().Object, new Mock<IOnHitBuffService>().Object,
                leech ?? new Mock<IDamageLeechService>().Object, new Mock<IDamageReflectionService>().Object, shield ?? ManaShieldMock.Shieldless(), ManaShieldMock.Armourless(),
                absorption ?? new Mock<IDamageAbsorptionService>().Object,
                new Mock<ILimitedUseChanceService>().Object, new Mock<IAggroService>().Object, new RandomProvider(), raidDamage ?? new Mock<IRaidDamageService>().Object, new Mock<ILogger<HitQueue>>().Object, new Mock<ILogLanguageLocalizer<LogLanguageKey>>().Object);
        }

        [TestMethod]
        public async Task ALimitedDodgeThatLandsMakesTheDefenderDodgeAndALimitedHitBeatsIt()
        {
            var target = new FakeBattleEntity { Hp = 500, MaxHp = 1000 };
            var attacker = new FakeBattleEntity();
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
                new Mock<IRegenerationService>().Object, new Mock<IVitalityService>().Object, new Mock<IOnHitBuffService>().Object,
                new Mock<IDamageLeechService>().Object, new Mock<IDamageReflectionService>().Object, ManaShieldMock.Shieldless(), ManaShieldMock.Armourless(),
                new Mock<IDamageAbsorptionService>().Object, limited.Object, new Mock<IAggroService>().Object, new RandomProvider(),
                new Mock<IRaidDamageService>().Object, new Mock<ILogger<HitQueue>>().Object, new Mock<ILogLanguageLocalizer<LogLanguageKey>>().Object);

            await queue.EnqueueAsync(Request(attacker, target));
            limited.Setup(l => l.TryGuaranteeHit(attacker)).Returns(true);
            await queue.EnqueueAsync(Request(attacker, target));

            Assert.AreEqual(100, seen[0].Defender.GuaranteedDodgeChance);
            Assert.AreEqual(0, seen[1].Defender.GuaranteedDodgeChance);
            Assert.AreEqual(100, seen[1].Attacker.GuaranteedHitChance);
        }

        [TestMethod]
        public async Task ALandedBlowIsReportedForTheRaidRankingBeforeTheHitCompletes()
        {
            var target = new FakeBattleEntity { Hp = 50, MaxHp = 1000 };
            var attacker = new FakeBattleEntity();
            var raidDamage = new Mock<IRaidDamageService>();
            var request = Request(attacker, target);
            raidDamage.Setup(r => r.Landed(attacker, target, 100))
                .Callback(() => Assert.IsFalse(request.Completion.Task.IsCompleted));

            var outcome = await QueueDealing(100, raidDamage: raidDamage.Object).EnqueueAsync(request);

            Assert.IsTrue(outcome.Killed);
            raidDamage.Verify(r => r.Landed(attacker, target, 100), Times.Once);
        }

        [TestMethod]
        public async Task ABlowFromAnEnemyEndsTheEffectsThatStopOnDamage()
        {
            var target = new FakeBattleEntity { Hp = 500, MaxHp = 1000 };
            var buffs = new Mock<IBuffService>();

            await QueueDealing(100, buffs: buffs.Object).EnqueueAsync(Request(new FakeBattleEntity(), target));

            buffs.Verify(b => b.RemoveEffectAsync(target, BCardEffect.SeSpecialistEndsOnDamageTaken), Times.Once);
        }

        [TestMethod]
        public async Task AMissIsNotReportedForTheRaidRanking()
        {
            var target = new FakeBattleEntity { Hp = 500, MaxHp = 1000 };
            var raidDamage = new Mock<IRaidDamageService>();

            await QueueDealing(0, raidDamage: raidDamage.Object).EnqueueAsync(Request(new FakeBattleEntity(), target));

            raidDamage.Verify(r => r.Landed(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<int>()), Times.Never);
        }

        [TestMethod]
        public async Task EveryHitOnAMonsterThatLosesAFixedShareTakesThatShareOfItsMaximumHp()
        {
            var target = new FakeBattleEntity { Hp = 400, MaxHp = 400 };
            var attacker = new FakeBattleEntity();
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(target)).Returns(new CombatStats { MaxHpPercentPerHit = 25 });
            var queue = QueueDealing(9999, statsProvider: stats.Object);

            var outcome = await queue.EnqueueAsync(Request(attacker, target));

            Assert.AreEqual(100, outcome.Damage);
            Assert.AreEqual(300, target.Hp);
        }

        [TestMethod]
        public async Task ADebuffOnlySkillLandsItsCardsWithoutDamage()
        {
            var target = new FakeBattleEntity { Hp = 600, MaxHp = 1000 };
            var attacker = new FakeBattleEntity();
            var buffs = new Mock<IBuffService>();
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(It.IsAny<IAliveEntity>())).Returns(new CombatStats());
            var calc = new Mock<IDamageCalculator>();
            calc.Setup(c => c.Calculate(It.IsAny<CombatStats>(), It.IsAny<CombatStats>(), It.IsAny<SkillInfo>()))
                .Returns(new DamageResult(300, SuPacketHitMode.SuccessAttack));
            var queue = new HitQueue(calc.Object, stats.Object, buffs.Object, new Mock<IRegenerationService>().Object,
                new Mock<IVitalityService>().Object, new Mock<IOnHitBuffService>().Object, new Mock<IDamageLeechService>().Object, new Mock<IDamageReflectionService>().Object,
                ManaShieldMock.Shieldless(), ManaShieldMock.Armourless(), new Mock<IDamageAbsorptionService>().Object, new Mock<ILimitedUseChanceService>().Object, new Mock<IAggroService>().Object, new RandomProvider(), new Mock<IRaidDamageService>().Object, new Mock<ILogger<HitQueue>>().Object, new Mock<ILogLanguageLocalizer<LogLanguageKey>>().Object);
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
            var target = new FakeBattleEntity { Hp = 600, MaxHp = 1000 };
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(It.IsAny<IAliveEntity>())).Returns(new CombatStats());
            var calc = new Mock<IDamageCalculator>();
            calc.Setup(c => c.Calculate(It.IsAny<CombatStats>(), It.IsAny<CombatStats>(), It.IsAny<SkillInfo>()))
                .Returns(new DamageResult(0, SuPacketHitMode.Miss));
            var leech = new Mock<IDamageLeechService>();
            var queue = new HitQueue(calc.Object, stats.Object, new Mock<IBuffService>().Object, new Mock<IRegenerationService>().Object,
                new Mock<IVitalityService>().Object, new Mock<IOnHitBuffService>().Object, leech.Object, new Mock<IDamageReflectionService>().Object,
                ManaShieldMock.Shieldless(), ManaShieldMock.Armourless(), new Mock<IDamageAbsorptionService>().Object, new Mock<ILimitedUseChanceService>().Object, new Mock<IAggroService>().Object, new RandomProvider(), new Mock<IRaidDamageService>().Object, new Mock<ILogger<HitQueue>>().Object, new Mock<ILogLanguageLocalizer<LogLanguageKey>>().Object);

            var outcome = await queue.EnqueueAsync(Request(new FakeBattleEntity(), target));

            Assert.AreEqual(HitStatus.Missed, outcome.Status);
            leech.Verify(l => l.DodgedAsync(target), Times.Once);
        }

        [TestMethod]
        public async Task TheOnyxDragonTakesHalfTheHitAgain()
        {
            var target = new FakeBattleEntity { Hp = 600, MaxHp = 1000 };
            var attacker = new FakeBattleEntity();

            var outcome = await QueueDealing(100, onyxDragon: true).EnqueueAsync(Request(attacker, target));

            Assert.AreEqual(100, outcome.Damage);
            Assert.AreEqual(50, outcome.OnyxDamage);
            Assert.AreEqual(450, target.Hp);
            Assert.AreEqual(150, target.HitList[attacker.Entity]);
        }

        [TestMethod]
        public async Task TheOnyxDragonsShareCanKill()
        {
            var target = new FakeBattleEntity { Hp = 120, MaxHp = 1000 };

            var outcome = await QueueDealing(100, onyxDragon: true).EnqueueAsync(Request(new FakeBattleEntity(), target));

            Assert.IsTrue(outcome.Killed);
            Assert.AreEqual(0, target.Hp);
        }

        [TestMethod]
        public async Task WithoutTheDragonTheHitIsAlone()
        {
            var target = new FakeBattleEntity { Hp = 600, MaxHp = 1000 };

            var outcome = await QueueDealing(100).EnqueueAsync(Request(new FakeBattleEntity(), target));

            Assert.AreEqual(0, outcome.OnyxDamage);
            Assert.AreEqual(500, target.Hp);
        }

        [TestMethod]
        public async Task WhatTheManaShieldPaysNeverReachesHp()
        {
            var target = new FakeBattleEntity { Hp = 600, MaxHp = 1000 };
            var shield = new Mock<IManaShieldService>();
            shield.Setup(s => s.AbsorbAsync(target, 100)).ReturnsAsync(75);

            await QueueDealing(100, shield: shield.Object).EnqueueAsync(Request(new FakeBattleEntity(), target));

            Assert.AreEqual(525, target.Hp);
        }

        [TestMethod]
        public async Task AShareTakenFromHpInsteadOfTheBlowIsWhatTheAttackerDealt()
        {
            var target = new FakeBattleEntity { Hp = 600, MaxHp = 1000 };
            var attacker = new FakeBattleEntity();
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
            var target = new FakeBattleEntity { Hp = 100, MaxHp = 1000 };
            var attacker = new FakeBattleEntity();
            var absorption = new Mock<IDamageAbsorptionService>();
            absorption.Setup(a => a.Absorb(target, 400)).Returns(120);

            var outcome = await QueueDealing(400, absorption: absorption.Object).EnqueueAsync(Request(attacker, target));

            Assert.IsTrue(outcome.Killed);
            Assert.AreEqual(100, target.HitList[attacker.Entity]);
        }

        [TestMethod]
        public async Task AnAbsorbedBlowThatHealsShowsNoDamage()
        {
            var target = new FakeBattleEntity { Hp = 600, MaxHp = 1000 };
            var absorption = new Mock<IDamageAbsorptionService>();
            absorption.Setup(a => a.Absorb(target, 400)).Returns(-120);

            var outcome = await QueueDealing(400, absorption: absorption.Object).EnqueueAsync(Request(new FakeBattleEntity(), target));

            Assert.AreEqual(720, target.Hp);
            Assert.AreEqual(0, outcome.Damage);
        }

        [TestMethod]
        public async Task TheAttackerLeechesOnWhatTheTargetActuallyLost()
        {
            var target = new FakeBattleEntity { Hp = 600, MaxHp = 1000 };
            var attacker = new FakeBattleEntity();
            var leech = new Mock<IDamageLeechService>();

            await QueueDealing(10, leech.Object).EnqueueAsync(Request(attacker, target) with
            {
                Skill = MakeSkill() with { BCards = new[] { PercentOfHp(50) } }
            });

            leech.Verify(l => l.ApplyAsync(attacker, 510), Times.Once);
        }

        [TestMethod]
        public async Task AKillingBlowLeechesOnlyOnTheHpThatWasLeft()
        {
            var target = new FakeBattleEntity { Hp = 200, MaxHp = 1000 };
            var attacker = new FakeBattleEntity();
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
            World = await TestWorld.CreateAsync();
            var attacker = (await World.CreateSessionAsync()).Character;
            var target = (await World.CreateSessionAsync()).Character;
            target.MaxHp = 1000;
            target.Hp = 1000;
            return (attacker, target);
        }

        [TestMethod]
        public async Task AKnockedOutMateIsNoLongerAlive()
        {
            World = await TestWorld.CreateAsync();
            var session = await World.CreateSessionAsync();
            var pet = TestMates.Pet(session.Character.CharacterId);
            session.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(session.Character, session.Character.MapInstance, 5, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            var mate = pet.Entity.NotNull();
            mate.Hp = 50;

            var outcome = await QueueDealing(100).EnqueueAsync(Request(new FakeBattleEntity(), mate));

            Assert.IsTrue(outcome.Killed);
            Assert.IsFalse(mate.IsAlive);
        }

        [TestMethod]
        public async Task ThePercentageComesOffTheMaximumAndNotTheCurrentHp()
        {
            // Half of the maximum is 500. Off the current 600 it would be 300, and the target
            // would end at 290 instead of 90.
            var target = new FakeBattleEntity { Hp = 600, MaxHp = 1000 };
            var attacker = new FakeBattleEntity();

            await QueueDealing(10).EnqueueAsync(Request(attacker, target) with
            {
                Skill = MakeSkill() with { BCards = new[] { PercentOfHp(50) } }
            });

            Assert.AreEqual(90, target.Hp);
        }

        [TestMethod]
        public async Task WithoutTheEffectOnlyTheOrdinaryDamageLands()
        {
            var target = new FakeBattleEntity { Hp = 600, MaxHp = 1000 };
            var attacker = new FakeBattleEntity();

            await QueueDealing(10).EnqueueAsync(Request(attacker, target) with { Skill = MakeSkill() });

            Assert.AreEqual(590, target.Hp);
        }

        // Two slots on one skill add up: the loop must not stop at the first.
        [TestMethod]
        public async Task TwoDeclarationsOnOneSkillBothCount()
        {
            var target = new FakeBattleEntity { Hp = 1000, MaxHp = 1000 };
            var attacker = new FakeBattleEntity();

            // One point of ordinary damage, not zero: a blow that rolls zero is already a miss
            // by the guard above, and the percentage rides along with a blow that landed.
            await QueueDealing(1).EnqueueAsync(Request(attacker, target) with
            {
                Skill = MakeSkill() with { BCards = new[] { PercentOfHp(20), PercentOfHp(30) } }
            });

            Assert.AreEqual(499, target.Hp);
        }

        // It goes through the ordinary death rather than being floored short of it.
        [TestMethod]
        public async Task ThePercentageDamageCanKillAndTheDeathIsTheOrdinaryOne()
        {
            var target = new FakeBattleEntity { Hp = 200, MaxHp = 1000 };
            var attacker = new FakeBattleEntity();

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
            var target = new FakeBattleEntity { Hp = 1000, MaxHp = 1000 };
            var attacker = new FakeBattleEntity();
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
            var attacker = new FakeBattleEntity { PositionX = 10, PositionY = 10 };
            var target = new FakeBattleEntity { Hp = 1000, MaxHp = 1000, PositionX = 10, PositionY = (short)(10 + distance) };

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
            var attacker = new FakeBattleEntity { PositionX = 10, PositionY = 10 };
            var target = new FakeBattleEntity { Hp = 1000, MaxHp = 1000, PositionX = (short)(10 + distance), PositionY = 10 };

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
            var attacker = new FakeBattleEntity();
            var target = new FakeBattleEntity { Hp = 50, MaxHp = 1000 };
            var stats = new Mock<IBattleStatsProvider>();
            stats.Setup(s => s.GetStats(attacker)).Returns(new CombatStats { CannotKill = cannotKill });
            stats.Setup(s => s.GetStats(target)).Returns(new CombatStats { CannotDie = cannotDie });

            var outcome = await QueueDealing(500, statsProvider: stats.Object).EnqueueAsync(Request(attacker, target));

            Assert.AreEqual(1, target.Hp);
            Assert.IsFalse(outcome.Killed);
            Assert.IsTrue(target.IsAlive);
        }

        private static HitRequest Request(IAliveEntity attacker, IAliveEntity target) => new(
            Origin: attacker,
            Target: target,
            Skill: MakeSkill(),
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

            return new HitQueue(calc.Object, stats.Object, new Mock<IBuffService>().Object, new Mock<IRegenerationService>().Object, new Mock<IVitalityService>().Object, new Mock<IOnHitBuffService>().Object, new Mock<IDamageLeechService>().Object, new Mock<IDamageReflectionService>().Object, ManaShieldMock.Shieldless(), ManaShieldMock.Armourless(), new Mock<IDamageAbsorptionService>().Object, new Mock<ILimitedUseChanceService>().Object, new Mock<IAggroService>().Object, new RandomProvider(), new Mock<IRaidDamageService>().Object, new Mock<ILogger<HitQueue>>().Object, new Mock<ILogLanguageLocalizer<LogLanguageKey>>().Object);
        }

        private class MutableDamage
        {
            public int Damage;
            public SuPacketHitMode HitMode;
        }

        // Minimal in-memory IAliveEntity double: tracks only what HitQueue actually reads
        // (Hp / IsAlive / HitList / Entity) plus a VisualId for disambiguation.
        private class FakeBattleEntity : IAliveEntity
        {
            public Entity Entity { get; set; }
            public bool IsSitting { get; set; }
            public byte Speed { get; set; }
            public byte Size { get; set; }
            public int Mp { get; set; } = 100;
            public int Hp { get; set; }
            public short Morph => 0;
            public byte MorphUpgrade => 0;
            public short MorphDesign => 0;
            public byte MorphBonus => 0;
            public bool NoAttack => false;
            public bool NoMove => false;
            public bool IsAlive => Hp > 0;
            public int MaxHp { get; set; }
            public int MaxMp { get; set; } = 100;
            public byte Level { get; set; } = 1;
            public byte HeroLevel => 0;
            public short Race => 0;
            public NosCore.GameObject.Services.ShopService.Shop? Shop { get; set; }
            public ConcurrentDictionary<Entity, int> HitList { get; } = new();
            public long? FirstHitCharacterId { get; set; }
            public VisualType VisualType => VisualType.Player;
            public short VNum => 0;
            public long VisualId { get; set; }
            public byte Direction { get; set; }
            public Guid MapInstanceId { get; }
            // Off any map, which the services handle although the interface does not say so.
#nullable disable
            public NosCore.GameObject.Services.MapInstanceGenerationService.MapInstance MapInstance { get; set; }
#nullable restore
            public short PositionX { get; set; }
            public short PositionY { get; set; }
        }
    }
}
