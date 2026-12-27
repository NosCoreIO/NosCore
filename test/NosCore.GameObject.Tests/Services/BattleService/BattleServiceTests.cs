//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Shared.Enumerations;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class BattleServiceTests
    {
        private Mock<ISkillResolver> _skillResolver;
        private Mock<ITargetResolver> _targetResolver;
        private const int LandedDamage = 50;
        private Mock<IHitQueue> _hitQueue;
        private Mock<IGameEventDispatcher> _gameEvents;
        private Mock<ICastDelayService> _castDelay;
        private Mock<IBuffService> _buffs;
        private Mock<ISummonService> _summons;
        private Mock<IBattleStatsProvider> _stats;
        private Mock<IRandomProvider> _random;
        private Mock<IEquipmentStatsService> _equipment;
        private GameObject.Services.BattleService.BattleService _service;

        private TestWorld World;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _skillResolver = World.Freeze<Mock<ISkillResolver>>();
            _targetResolver = World.Freeze<Mock<ITargetResolver>>();
            _hitQueue = World.Freeze<Mock<IHitQueue>>();
            _gameEvents = World.Freeze<Mock<IGameEventDispatcher>>();
            _castDelay = World.Freeze<Mock<ICastDelayService>>();
            _castDelay.Setup(d => d.WaitAsync(It.IsAny<NodaTime.Duration>())).Returns(Task.CompletedTask);
            _buffs = World.Freeze<Mock<IBuffService>>();
            _summons = World.Freeze<Mock<ISummonService>>();
            _stats = World.Freeze<Mock<IBattleStatsProvider>>();
            _stats.Setup(s => s.GetStats(It.IsAny<IAliveEntity>())).Returns(new CombatStats());
            _random = World.Random;
            _equipment = World.Freeze<Mock<IEquipmentStatsService>>();
            _equipment.Setup(g => g.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            _service = World.Create<GameObject.Services.BattleService.BattleService>();
        }

        private async Task<(IAliveEntity Origin, IAliveEntity Target, IAliveEntity Bystander)> SurroundedAsync(int chance, int roll, byte skillArea = 0)
        {
            var map = World.GetBaseMap(TestWorld.TestMapId);
            var origin = await PlayerAsync(100);
            var target = Monster(100);
            var bystander = Monster(100);
            var skill = MakeSkill(TargetHitType.SingleTargetHit) with { TargetRange = skillArea };
            SetupLanding(origin, target, skill);
            _stats.Setup(s => s.GetStats(origin))
                .Returns(new CombatStats { SurroundingDamageChance = chance, SurroundingDamageRadius = 2 });
            _random.Setup(r => r.Next(0, 100)).Returns(roll);
            _targetResolver.Setup(r => r.ResolveArea(origin, map, target.PositionX, target.PositionY,
                    It.Is<SkillInfo>(s => s.TargetRange == 2)))
                .Returns(new IAliveEntity[] { target, bystander });
            return (origin, target, bystander);
        }

        [TestMethod]
        public async Task ASurroundingDamageRollAlsoHitsWhoeverStandsAroundTheTarget()
        {
            var (origin, target, bystander) = await SurroundedAsync(chance: 30, roll: 29);

            await _service.Hit(origin, target, new HitArguments { SkillId = 1 });

            _hitQueue.Verify(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Target == target && h.IsPrimaryTarget)), Times.Once);
            _hitQueue.Verify(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Target == bystander && !h.IsPrimaryTarget)), Times.Once);
        }

        [TestMethod]
        public async Task ABlowThatTakesAPetOffTheMapStillHitsWhoeverStandsAroundIt()
        {
            var map = World.GetBaseMap(TestWorld.TestMapId);
            var origin = Monster(100);
            var pet = TestMates.Pet(1);
            var target = new MateComponentBundle(map.EcsWorld.CreateMate((int)pet.MateTransportId, pet, map, 1, 1, 2), map.EcsWorld);
            var bystander = Monster(100);
            SetupLanding(origin, target, MakeSkill(TargetHitType.SingleTargetHit) with { TargetRange = 0 });
            _stats.Setup(s => s.GetStats(origin)).Returns(new CombatStats { SurroundingDamageChance = 100, SurroundingDamageRadius = 2 });
            _targetResolver.Setup(r => r.ResolveArea(origin, map, 1, 1, It.IsAny<SkillInfo>())).Returns(new IAliveEntity[] { target, bystander });
            _hitQueue.Setup(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.IsPrimaryTarget)))
                .Callback(() => map.EcsWorld.DestroyEntity(target.Entity))
                .ReturnsAsync(new HitOutcome(HitStatus.Landed, LandedDamage, SuPacketHitMode.SuccessAttack, false));

            await _service.Hit(origin, target, new HitArguments { SkillId = 1 });

            _hitQueue.Verify(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Target == bystander && !h.IsPrimaryTarget)), Times.Once);
        }

        [TestMethod]
        public async Task AFailedSurroundingDamageRollHitsOnlyTheTarget()
        {
            var (origin, target, bystander) = await SurroundedAsync(chance: 30, roll: 30);

            await _service.Hit(origin, target, new HitArguments { SkillId = 1 });

            _hitQueue.Verify(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Target == bystander)), Times.Never);
        }

        [TestMethod]
        public async Task ASkillThatAlreadyHitsSeveralTargetsDoesNotSplash()
        {
            var (origin, target, bystander) = await SurroundedAsync(chance: 100, roll: 0);
            var other = Monster(100);
            _targetResolver.Setup(r => r.Resolve(origin, target, It.IsAny<SkillInfo>())).Returns(new IAliveEntity[] { target, other });

            await _service.Hit(origin, target, new HitArguments { SkillId = 1 });

            _hitQueue.Verify(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Target == bystander)), Times.Never);
        }

        private async Task<(IAliveEntity Origin, IAliveEntity Target, IAliveEntity Bystander)> SurroundedInASplashingSetAsync(int roll)
        {
            const short card = 4460;
            var (origin, target, bystander) = await SurroundedAsync(chance: 0, roll);
            _equipment.Setup(g => g.Resolve(origin)).Returns(EquipmentStats.None with
            {
                Sets = [new EquipmentSetDto { SplashChance = 5, SplashCardId = card, SplashPercent = 50, SplashRadius = 2 }],
            });
            return (origin, target, bystander);
        }

        [TestMethod]
        public async Task ASplashingSetPassesHalfTheDamageAroundTheTargetOnce()
        {
            var (origin, target, bystander) = await SurroundedInASplashingSetAsync(roll: 4);

            await _service.Hit(origin, target, new HitArguments { SkillId = 1 });

            _hitQueue.Verify(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Target == bystander && h.Skill.FixedDamage == LandedDamage / 2)), Times.Once);
            _hitQueue.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Exactly(2));
        }

        [TestMethod]
        public async Task ASplashingSetThatFailsItsRollHitsOnlyTheTarget()
        {
            var (origin, target, _) = await SurroundedInASplashingSetAsync(roll: 5);

            await _service.Hit(origin, target, new HitArguments { SkillId = 1 });

            _hitQueue.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Once);
        }

        [TestMethod]
        public async Task AnAreaSkillThatFoundOneTargetDoesNotSplash()
        {
            var (origin, target, bystander) = await SurroundedAsync(chance: 100, roll: 0, skillArea: 1);

            await _service.Hit(origin, target, new HitArguments { SkillId = 1 });

            _hitQueue.Verify(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Target == bystander)), Times.Never);
        }

        [TestMethod]
        [DataRow(1, SkillKind.Attack, 3)]
        [DataRow(0, SkillKind.Attack, 0)]
        [DataRow(1, SkillKind.Debuff, 1)]
        public async Task AWiderAreaCardOnlyWidensAreaAttacks(int area, SkillKind kind, int widened)
        {
            var origin = await PlayerAsync(100);
            var target = Monster(100);
            SetupLanding(origin, target, MakeSkill(TargetHitType.SingleTargetHit) with { TargetRange = (short)area, Kind = kind });
            _targetResolver.Setup(r => r.Resolve(origin, target, It.IsAny<SkillInfo>())).Returns(new[] { target });
            _buffs.Setup(b => b.GetActiveBuffs(origin)).Returns([new BuffInstance(507, BuffType.Good, origin, default, default,
                [new BCardDto { Type = BCardEffect.FireCannoneerRangeBuffAoeIncreased.Type(), SubType = BCardEffect.FireCannoneerRangeBuffAoeIncreased.SubType(), FirstData = 2 }])]);

            await _service.Hit(origin, target, new HitArguments { SkillId = 1 });

            _hitQueue.Verify(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Skill.TargetRange == widened)), Times.Once);
        }

        [TestMethod]
        public async Task TheAttackerIsNeverCaughtInItsOwnSplash()
        {
            var (origin, target, _) = await SurroundedAsync(chance: 100, roll: 0);
            _targetResolver.Setup(r => r.ResolveArea(origin, target.MapInstance, target.PositionX, target.PositionY,
                    It.Is<SkillInfo>(s => s.TargetRange == 2)))
                .Returns(new IAliveEntity[] { target, origin });

            await _service.Hit(origin, target, new HitArguments { SkillId = 1 });

            _hitQueue.Verify(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Target == origin)), Times.Never);
        }

        [TestMethod]
        public async Task ASkillWithACastTimeHitsOnlyOnceTheCastEnds()
        {
            var origin = await PlayerAsync(100);
            var target = Monster(100);
            SetupLanding(origin, target, MakeSkill(TargetHitType.SingleTargetHit) with { CastTime = 11 });
            var cast = new TaskCompletionSource();
            _castDelay.Setup(d => d.WaitAsync(NodaTime.Duration.FromSeconds(1))).Returns(cast.Task);

            var hit = _service.Hit(origin, target, new HitArguments { SkillId = 1 });
            _hitQueue.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Never);

            cast.SetResult();
            Assert.IsTrue(await hit);
            _hitQueue.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Once);
        }

        [TestMethod]
        public async Task ATargetThatLeavesTheMapDuringTheCastWastesIt()
        {
            var session = await World.CreateSessionAsync();
            IAliveEntity origin = session.Character;
            var target = Monster(100);
            SetupLanding(origin, target, MakeSkill(TargetHitType.SingleTargetHit) with { CastTime = 11 });
            _castDelay.Setup(d => d.WaitAsync(It.IsAny<NodaTime.Duration>()))
                .Callback(() => target.MapInstance.EcsWorld.DestroyEntity(target.Entity))
                .Returns(Task.CompletedTask);
            session.LastPackets.Clear();

            Assert.IsTrue(await _service.Hit(origin, target, new HitArguments { SkillId = 1 }));

            Assert.IsFalse(session.LastPackets.OfType<CancelPacket>().Any());
            AssertWasted(session.Character.MapInstance.LastPackets.OfType<SuPacket>().Single(), origin);
            _hitQueue.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Never);
        }

        [TestMethod]
        public async Task APlayerIsCastingUntilTheWindUpEnds()
        {
            var origin = await PlayerAsync(100);
            var target = Monster(100);
            SetupLanding(origin, target, MakeSkill(TargetHitType.SingleTargetHit) with { CastTime = 11 });
            var cast = new TaskCompletionSource();
            _castDelay.Setup(d => d.WaitAsync(NodaTime.Duration.FromSeconds(1))).Returns(cast.Task);

            var hit = _service.Hit(origin, target, new HitArguments { SkillId = 1 });

            Assert.AreEqual(World.Clock.GetCurrentInstant().Plus(NodaTime.Duration.FromSeconds(1)), ((PlayerComponentBundle)origin).CastEndsAt);
            cast.SetResult();
            await hit;
        }

        [TestMethod]
        public async Task AnAttackRevealsAHiddenAttacker()
        {
            var origin = await PlayerAsync(100);
            var target = Monster(100);
            SetupLanding(origin, target, MakeSkill(TargetHitType.SingleTargetHit));

            Assert.IsTrue(await _service.Hit(origin, target, new HitArguments { SkillId = 1 }));

            _buffs.Verify(b => b.RemoveEffectAsync(origin, NosCore.Data.Enumerations.Buff.BCardEffect.SpecialActionsHide), Times.Once);
            _buffs.Verify(b => b.RemoveEffectAsync(origin, NosCore.Data.Enumerations.Buff.BCardEffect.FalconSkillHide), Times.Once);
        }

        [TestMethod]
        public async Task AnAttackFromHidingCarriesTheAmbushDamageOfTheSkillAndTheCaster()
        {
            var (origin, target) = await AmbushSceneAsync(hidden: true);

            Assert.IsTrue(await _service.Hit(origin, target, new HitArguments { SkillId = 1 }));

            _hitQueue.Verify(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Skill.AmbushDamage == 320)), Times.Once);
        }

        [TestMethod]
        public async Task AnAttackInTheOpenCarriesNoAmbushDamage()
        {
            var (origin, target) = await AmbushSceneAsync(hidden: false);

            Assert.IsTrue(await _service.Hit(origin, target, new HitArguments { SkillId = 1 }));

            _hitQueue.Verify(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Skill.AmbushDamage == 0)), Times.Once);
        }

        [TestMethod]
        public async Task AnAreaAttackFromHidingCarriesTheAmbushToEveryBlow()
        {
            var map = World.GetBaseMap(TestWorld.TestMapId);
            var (origin, target) = await AmbushSceneAsync(hidden: true);
            var ground = MakeSkill(TargetHitType.ZoneHit, range: 8, targetType: SkillReach.GroundSkill) with
            {
                BCards = AmbushCards,
            };
            _skillResolver.Setup(r => r.Resolve(origin, 1L)).Returns(ground);
            _targetResolver.Setup(r => r.ResolveArea(origin, map, 5, 5, It.IsAny<SkillInfo>())).Returns(new IAliveEntity[] { target });

            Assert.IsTrue(await _service.HitArea(origin, 5, 5, new HitArguments { SkillId = 1 }));

            _hitQueue.Verify(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Skill.AmbushDamage == 320)), Times.Once);
        }

        [TestMethod]
        public async Task ASkillAimedAtACellSetsItsTrapsThere()
        {
            var origin = await PlayerAsync(100);
            var ground = MakeSkill(TargetHitType.SingleTargetHit, range: 8, targetType: SkillReach.GroundSkill);
            _skillResolver.Setup(r => r.Resolve(origin, 1L)).Returns(ground);
            _targetResolver.Setup(r => r.ResolveArea(origin, It.IsAny<GameObject.Services.MapInstanceGenerationService.MapInstance>(), 5, 6, It.IsAny<SkillInfo>())).Returns([]);

            Assert.IsTrue(await _service.HitArea(origin, 5, 6, new HitArguments { SkillId = 1 }));

            _summons.Verify(s => s.SetTrapsAsync(origin, It.IsAny<IEnumerable<BCardDto>>(), 5, 6), Times.Once);
            _summons.Verify(s => s.SetTrapsAsync(It.IsAny<IAliveEntity>(), It.IsAny<IEnumerable<BCardDto>>(), It.IsAny<short>(), It.IsAny<short>()), Times.Once);
        }

        private static readonly BCardDto[] AmbushCards =
        {
            new()
            {
                Type = BCardEffect.LightAndShadowAdditionalDamageWhenHidden.Type(),
                SubType = BCardEffect.LightAndShadowAdditionalDamageWhenHidden.SubType(),
                FirstData = 300,
            },
        };

        private async Task<(IAliveEntity Origin, IAliveEntity Target)> AmbushSceneAsync(bool hidden)
        {
            var origin = await PlayerAsync(100);
            var target = Monster(100);
            var skill = MakeSkill(TargetHitType.SingleTargetHit) with { BCards = AmbushCards };
            SetupLanding(origin, target, skill);
            _targetResolver.Setup(r => r.Resolve(origin, target, It.IsAny<SkillInfo>())).Returns(new[] { target });
            _stats.Setup(s => s.GetStats(origin)).Returns(new CombatStats { AmbushDamage = 20 });
            _buffs.Setup(b => b.HasEffect(origin, NosCore.Data.Enumerations.Buff.BCardEffect.SpecialActionsHide)).Returns(hidden);
            return (origin, target);
        }

        [TestMethod]
        public async Task ACastSummonsItsAddsOnlyAfterItsHitsLanded()
        {
            var origin = await PlayerAsync(100);
            var target = Monster(100);
            var skill = MakeSkill(TargetHitType.SingleTargetHit);
            SetupLanding(origin, target, skill);
            var order = new List<string>();
            _hitQueue.Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>())).Callback(() => order.Add("hit"))
                .ReturnsAsync(new HitOutcome(HitStatus.Landed, LandedDamage, SuPacketHitMode.SuccessAttack, false));
            _summons.Setup(s => s.SummonAsync(origin, skill.BCards)).Callback(() => order.Add("summon")).Returns(Task.CompletedTask);

            Assert.IsTrue(await _service.Hit(origin, target, new HitArguments { SkillId = 1 }));

            CollectionAssert.AreEqual(new[] { "hit", "summon" }, order);
        }

        [TestMethod]
        public async Task AMonstersSupportSkillWithoutARangeCallsItsHelpersAndStrikesNobody()
        {
            var origin = Monster(100);
            var target = await PlayerAsync(100);
            var skill = MakeSkill(TargetHitType.SingleTargetHit) with { Kind = SkillKind.Support, Range = 0 };
            SetupLanding(origin, target, skill);

            Assert.IsTrue(await _service.Hit(origin, target, new HitArguments { SkillId = 1 }));

            _summons.Verify(s => s.SummonAsync(origin, skill.BCards), Times.Once);
            _hitQueue.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Never);
        }

        [TestMethod]
        [DataRow(false, 1)]
        [DataRow(true, 2)]
        public async Task ALineThatWaitsForACardOnlyCountsWhileItsCasterHoldsIt(bool held, int expected)
        {
            const short waitedFor = 703;
            var origin = await PlayerAsync(100);
            var target = Monster(100);
            SetupLanding(origin, target, MakeSkill(TargetHitType.SingleTargetHit) with { BCards = [Summons(0), Summons(waitedFor)] });
            _buffs.Setup(b => b.HasBuff(origin, waitedFor)).Returns(held);

            Assert.IsTrue(await _service.Hit(origin, target, new HitArguments { SkillId = 1 }));

            _summons.Verify(s => s.SummonAsync(origin, It.Is<IEnumerable<BCardDto>>(lines => lines.Count() == expected)), Times.Once);

            static BCardDto Summons(short heldCard) => new()
            {
                SkillVNum = 1, Type = BCardEffect.SummonsSummons.Type(), SubType = BCardEffect.SummonsSummons.SubType(),
                FirstData = 2, SecondData = 974, ThirdData = heldCard,
            };
        }

        [TestMethod]
        public async Task ACastGivesItsCasterItsOwnCardsOnceItsHitsLanded()
        {
            var origin = await PlayerAsync(100);
            var target = Monster(100);
            var skill = MakeSkill(TargetHitType.SingleTargetHit);
            SetupLanding(origin, target, skill);
            var order = new List<string>();
            _hitQueue.Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>())).Callback(() => order.Add("hit"))
                .ReturnsAsync(new HitOutcome(HitStatus.Landed, LandedDamage, SuPacketHitMode.SuccessAttack, false));
            _buffs.Setup(b => b.InflictCasterCardsAsync(origin, skill.BCards)).Callback(() => order.Add("caster"))
                .Returns(Task.CompletedTask);

            Assert.IsTrue(await _service.Hit(origin, target, new HitArguments { SkillId = 1 }));

            CollectionAssert.AreEqual(new[] { "hit", "caster" }, order);
        }

        [TestMethod]
        public async Task ACastWhoseTargetDiesMeanwhileIsWasted()
        {
            var session = await World.CreateSessionAsync();
            IAliveEntity origin = session.Character;
            var target = Monster(100);
            SetupLanding(origin, target, MakeSkill(TargetHitType.SingleTargetHit) with { CastTime = 11 });
            _castDelay.Setup(d => d.WaitAsync(It.IsAny<NodaTime.Duration>()))
                .Callback(() => Kill(target))
                .Returns(Task.CompletedTask);
            session.LastPackets.Clear();

            Assert.IsTrue(await _service.Hit(origin, target, new HitArguments { SkillId = 1 }));
            AssertWasted(session.Character.MapInstance.LastPackets.OfType<SuPacket>().Single(), origin);
            Assert.IsTrue(session.Character.PendingResets.ContainsKey(1));
            _hitQueue.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Never);
        }

        private static void AssertWasted(SuPacket packet, IAliveEntity origin)
        {
            Assert.AreEqual((origin.VisualType, origin.VisualId), (packet.TargetVisualType, packet.TargetId));
            Assert.AreEqual((SuPacketHitMode.OutOfRange, 0u, true), (packet.HitMode, packet.Damage, packet.TargetIsAlive));
        }

        [TestMethod]
        public async Task AStunnedAttackerLandsNothing()
        {
            var origin = await PlayerAsync(100);
            var target = Monster(100);
            SetupLanding(origin, target, MakeSkill(TargetHitType.SingleTargetHit));
            _buffs.Setup(b => b.HasEffect(origin, NosCore.Data.Enumerations.Buff.BCardEffect.SpecialAttackNoAttack)).Returns(true);

            Assert.IsFalse(await _service.Hit(origin, target, new HitArguments { SkillId = 1 }));
            _hitQueue.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Never);
        }

        [TestMethod]
        public async Task AStunLandingDuringTheWindUpCancelsTheCast()
        {
            var origin = await PlayerAsync(100);
            var target = Monster(100);
            SetupLanding(origin, target, MakeSkill(TargetHitType.SingleTargetHit) with { CastTime = 11 });
            var stunned = false;
            _buffs.Setup(b => b.HasEffect(origin, NosCore.Data.Enumerations.Buff.BCardEffect.SpecialAttackNoAttack)).Returns(() => stunned);
            _castDelay.Setup(d => d.WaitAsync(It.IsAny<NodaTime.Duration>()))
                .Callback(() => stunned = true)
                .Returns(Task.CompletedTask);

            Assert.IsFalse(await _service.Hit(origin, target, new HitArguments { SkillId = 1 }));
            _hitQueue.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Never);
        }

        [TestMethod]
        public async Task ASkillWithoutACastTimeDoesNotWait()
        {
            var origin = await PlayerAsync(100);
            var target = Monster(100);
            SetupLanding(origin, target, MakeSkill(TargetHitType.SingleTargetHit));

            await _service.Hit(origin, target, new HitArguments { SkillId = 1 });

            _castDelay.Verify(d => d.WaitAsync(It.IsAny<NodaTime.Duration>()), Times.Never);
        }

        [TestMethod]
        public async Task CannotAttackWhenAttackerIsDead()
        {
            var origin = await PlayerAsync(0);
            var target = await PlayerAsync(100);

            await _service.Hit(origin, target, new HitArguments { SkillId = 1 });

            _hitQueue.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Never);
        }

        [TestMethod]
        public async Task CannotAttackNoAttackTarget()
        {
            // NPCs expose NoAttack=true — attempting to damage them must cancel the
            // cast without dispatching anything to the hit queue.
            var origin = await PlayerAsync(100);
            var target = Monster(100, noAttack: true);

            await _service.Hit(origin, target, new HitArguments { SkillId = 1 });

            _hitQueue.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Never);
        }

        [TestMethod]
        public async Task SingleTargetSkillEnqueuesOneHit()
        {
            var origin = await PlayerAsync(100);
            var target = Monster(100);
            var skill = MakeSkill(TargetHitType.SingleTargetHit);

            _skillResolver.Setup(r => r.Resolve(origin, 1L)).Returns(skill);
            _targetResolver.Setup(r => r.Resolve(origin, target, skill)).Returns(new[] { (IAliveEntity)target });
            _hitQueue.Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>()))
                .ReturnsAsync(new HitOutcome(HitStatus.Landed, LandedDamage, SuPacketHitMode.SuccessAttack, false));

            await _service.Hit(origin, target, new HitArguments { SkillId = 1 });

            _hitQueue.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Once);
        }

        [TestMethod]
        public async Task AoeSkillEnqueuesPerTarget()
        {
            var origin = await PlayerAsync(100);
            var t1 = Monster(100);
            var t2 = Monster(100);
            var t3 = Monster(100);
            var skill = MakeSkill(TargetHitType.AoeTargetHit);

            _skillResolver.Setup(r => r.Resolve(origin, 1L)).Returns(skill);
            _targetResolver.Setup(r => r.Resolve(origin, t1, skill))
                .Returns(new[] { (IAliveEntity)t1, t2, t3 });
            _hitQueue.Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>()))
                .ReturnsAsync(new HitOutcome(HitStatus.Landed, 20, SuPacketHitMode.SuccessAttack, false));

            await _service.Hit(origin, t1, new HitArguments { SkillId = 1 });

            _hitQueue.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Exactly(3));
        }

        [TestMethod]
        public async Task AKillRaisesEntityDiedEvent()
        {
            var origin = await PlayerAsync(100);
            var target = Monster(1);
            var skill = MakeSkill(TargetHitType.SingleTargetHit);

            _skillResolver.Setup(r => r.Resolve(origin, 1L)).Returns(skill);
            _targetResolver.Setup(r => r.Resolve(origin, target, skill)).Returns(new[] { (IAliveEntity)target });
            _hitQueue.Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>()))
                .ReturnsAsync(new HitOutcome(HitStatus.Landed, 100, SuPacketHitMode.SuccessAttack, true));

            await _service.Hit(origin, target, new HitArguments { SkillId = 1 });

            _gameEvents.Verify(b => b.RaiseAsync(It.Is<EntityDiedEvent>(e => e.Victim == target && e.Killer == origin)), Times.Once);
        }

        [TestMethod]
        public async Task AHitFromOutsideTheMapRaisesItsEventInTheSameHoldOfTheMap()
        {
            var map = World.GetBaseMap(TestWorld.TestMapId);
            var origin = await PlayerAsync(100);
            var target = Monster(100);
            SetupLanding(origin, target, MakeSkill(TargetHitType.SingleTargetHit));
            var appliedOnMap = false;
            var raisedOnMap = false;
            _hitQueue.Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>()))
                .Callback(() => appliedOnMap = map.Executor.IsCurrent)
                .ReturnsAsync(new HitOutcome(HitStatus.Landed, 50, SuPacketHitMode.SuccessAttack, false, 0, 50));
            _gameEvents.Setup(e => e.RaiseAsync(It.IsAny<EntityDamagedEvent>()))
                .Callback(() => raisedOnMap = map.Executor.IsCurrent)
                .Returns(Task.CompletedTask);

            await _service.Hit(origin, target, new HitArguments { SkillId = 1 });

            Assert.IsTrue(appliedOnMap);
            Assert.IsTrue(raisedOnMap);
        }

        [TestMethod]
        public async Task HitsFromOutsideTheMapRaiseTheirEventsInTheOrderTheyLanded()
        {
            var map = World.GetBaseMap(TestWorld.TestMapId);
            var origin = await PlayerAsync(100);
            var other = await PlayerAsync(100);
            var target = Monster(100);
            SetupLanding(origin, target, MakeSkill(TargetHitType.SingleTargetHit));
            SetupLanding(other, target, MakeSkill(TargetHitType.SingleTargetHit));
            var hpLeft = 100;
            _hitQueue.Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>()))
                .Returns(() => Task.FromResult(new HitOutcome(HitStatus.Landed, 10, SuPacketHitMode.SuccessAttack, false, 0, hpLeft -= 10)));
            var firstEventHeld = new TaskCompletionSource();
            var firstEventRaised = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var raised = new List<int>();
            _gameEvents.Setup(e => e.RaiseAsync(It.IsAny<EntityDamagedEvent>()))
                .Returns((EntityDamagedEvent evt) =>
                {
                    raised.Add(evt.HpLeft);
                    if (raised.Count > 1)
                    {
                        return Task.CompletedTask;
                    }

                    firstEventRaised.SetResult();
                    return firstEventHeld.Task;
                });

            var first = Task.Run(() => _service.Hit(origin, target, new HitArguments { SkillId = 1 }));
            await firstEventRaised.Task;
            var second = Task.Run(() => _service.Hit(other, target, new HitArguments { SkillId = 1 }));
            await Task.Delay(100);
            _hitQueue.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Once);

            firstEventHeld.SetResult();
            await Task.WhenAll(first, second);

            CollectionAssert.AreEqual(new List<int> { 90, 80 }, raised);
        }

        [TestMethod]
        public async Task UnresolvedSkillSkipsQueue()
        {
            var origin = await PlayerAsync(100);
            var target = await PlayerAsync(100);
            _skillResolver.Setup(r => r.Resolve(It.IsAny<IAliveEntity>(), It.IsAny<long>())).Returns((SkillInfo?)null);

            await _service.Hit(origin, target, new HitArguments { SkillId = 42 });

            _hitQueue.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Never);
        }

        [TestMethod]
        public async Task RefusedCastsReportFalse()
        {
            var dead = await PlayerAsync(0);
            var target = await PlayerAsync(100);
            _skillResolver.Setup(r => r.Resolve(It.IsAny<IAliveEntity>(), It.IsAny<long>())).Returns((SkillInfo?)null);

            Assert.IsFalse(await _service.Hit(dead, target, new HitArguments { SkillId = 1 }));
            Assert.IsFalse(await _service.Hit(await PlayerAsync(100), target, new HitArguments { SkillId = 1 }));
        }

        [TestMethod]
        public async Task AcceptedCastReportsTrue()
        {
            var origin = await PlayerAsync(100);
            var target = Monster(100);
            SetupLanding(origin, target, MakeSkill(TargetHitType.SingleTargetHit));

            Assert.IsTrue(await _service.Hit(origin, target, new HitArguments { SkillId = 1 }));
        }

        [TestMethod]
        public async Task CastingBomberAgainStrikesWithTheStandingBombInsteadOfPlantingAnother()
        {
            var origin = await PlayerAsync(100);
            var bomb = Monster(100);
            var map = bomb.MapInstance;
            var bomber = MakeSkill(TargetHitType.SingleTargetHit) with { TargetType = SkillReach.SelfSkill };
            var blast = MakeSkill(TargetHitType.ZoneHit) with { SkillVnum = 515 };
            var dto = new SkillDto { SkillVNum = 515 };
            _skillResolver.Setup(r => r.Resolve(origin, 1)).Returns(bomber);
            _skillResolver.Setup(r => r.Describe(dto, It.IsAny<SpPartnerRank>())).Returns(blast);
            _summons.Setup(s => s.LightBombAsync(origin, It.IsAny<SkillInfo>())).ReturnsAsync(new BombBlast((MonsterComponentBundle)bomb, dto));
            map.LastPackets.Clear();

            Assert.IsTrue(await _service.Hit(origin, origin, new HitArguments { SkillId = 1 }));

            Assert.AreEqual(blast.SkillVnum, map.LastPackets.OfType<SuPacket>().Single().SkillVnum);
            _summons.Verify(s => s.PlantBombAsync(origin, It.IsAny<IEnumerable<BCardDto>>()), Times.Never);
        }

        [TestMethod]
        public async Task AFallingMeteoriteMarksItselfThenHitsEveryoneAroundIt()
        {
            var meteorite = Monster(100);
            var map = meteorite.MapInstance;
            var near = await PlayerAsync(100);
            var other = await PlayerAsync(100);
            var skill = MakeSkill(TargetHitType.ZoneHit);
            var dto = new SkillDto { SkillVNum = 1 };
            _skillResolver.Setup(r => r.Describe(dto, It.IsAny<SpPartnerRank>())).Returns(skill);
            _targetResolver.Setup(r => r.ResolveArea(meteorite, map, meteorite.PositionX, meteorite.PositionY, skill))
                .Returns(new[] { near, other });
            _hitQueue.Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>()))
                .ReturnsAsync(new HitOutcome(HitStatus.Landed, LandedDamage, SuPacketHitMode.SuccessAttack, false));
            map.LastPackets.Clear();

            Assert.IsTrue(await _service.StrikeAroundItselfAsync(meteorite, new HitArguments { Skill = dto }));

            var mark = map.LastPackets.OfType<SuPacket>().First();
            Assert.AreEqual(meteorite.VisualId, mark.VisualId);
            Assert.AreEqual(meteorite.VisualId, mark.TargetId);
            Assert.AreEqual(SuPacketHitMode.NoDamageFail, mark.HitMode);
            Assert.AreEqual(0U, mark.Damage);
            _hitQueue.Verify(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Target == near && h.IsPrimaryTarget)), Times.Once);
            _hitQueue.Verify(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Target == other && !h.IsPrimaryTarget)), Times.Once);
        }

        [TestMethod]
        public async Task AMeteoriteThatCannotAttackDoesNotFall()
        {
            var meteorite = Monster(100, noAttack: true);
            var dto = new SkillDto { SkillVNum = 1 };
            _skillResolver.Setup(r => r.Describe(dto, It.IsAny<SpPartnerRank>())).Returns(MakeSkill(TargetHitType.ZoneHit));

            Assert.IsFalse(await _service.StrikeAroundItselfAsync(meteorite, new HitArguments { Skill = dto }));

            _hitQueue.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Never);
        }

        private async Task<IAliveEntity> PlayerAsync(int hp)
        {
            var character = (await World.CreateSessionAsync()).Character;
            character.Hp = hp;
            character.IsAlive = hp > 0;
            return character;
        }

        private static void Kill(IAliveEntity monster)
        {
            var bundle = (MonsterComponentBundle)monster;
            bundle.Hp = 0;
            bundle.IsAlive = false;
        }

        private IAliveEntity Monster(int hp, bool noAttack = false)
        {
            var monster = World.SpawnMonster(hp);
            monster.NoAttack = noAttack;
            return monster;
        }

        [TestMethod]
        [DataRow(HitStatus.Landed, false, (short)11)]
        [DataRow(HitStatus.Landed, true, (short)13)]
        [DataRow(HitStatus.Missed, false, (short)13)]
        public async Task AChargeEndsBesideTheTargetAtItsOwnSpeedWhateverTheHitDoes(HitStatus status, bool killed, short speed)
        {
            var (origin, target) = await ChargingAsync(status, killed, speed, distance: 4);

            await _service.Hit(origin, target, new HitArguments { SkillId = 1 });

            Assert.AreEqual(target.PositionX - 1, origin.PositionX);
            TheMapShouldSeeTheCharge(origin, speed);
        }

        [TestMethod]
        public async Task AChargeIsShownEvenFromBesideTheTarget()
        {
            var (origin, target) = await ChargingAsync(HitStatus.Landed, false, 13, distance: 1);

            await _service.Hit(origin, target, new HitArguments { SkillId = 1 });

            TheMapShouldSeeTheCharge(origin, 13);
        }

        private async Task<(IAliveEntity Origin, IAliveEntity Target)> ChargingAsync(HitStatus status, bool killed, short speed, short distance)
        {
            var origin = await PlayerAsync(100);
            var target = Monster(100);
            origin.PositionX = 2;
            origin.PositionY = target.PositionY = 5;
            target.PositionX = (short)(2 + distance);
            var charge = BCardEffect.SpecialActionsCharge;
            SetupLanding(origin, target, MakeSkill(TargetHitType.SingleTargetHit) with
            {
                BCards = [new BCardDto { Type = charge.Type(), SubType = charge.SubType(), FirstData = 6, SecondData = speed }],
            });
            _hitQueue.Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>()))
                .ReturnsAsync(new HitOutcome(status, 0, status == HitStatus.Missed ? SuPacketHitMode.Miss : SuPacketHitMode.SuccessAttack, killed));
            return (origin, target);
        }

        private static void TheMapShouldSeeTheCharge(IAliveEntity origin, short speed)
        {
            var map = origin.MapInstance;
            Assert.IsNotNull(map);
            PacketAssert.AreEqual(new GuriForcedMovePacket
            {
                VisualType = origin.VisualType,
                VisualId = origin.VisualId,
                X = origin.PositionX,
                Y = origin.PositionY,
                Unknown6 = 2,
                Unknown8 = speed,
                IsPlayer = true,
            }, map.LastPackets.OfType<GuriForcedMovePacket>().Single());
        }

        private void SetupLanding(IAliveEntity origin, IAliveEntity target, SkillInfo skill)
        {
            _skillResolver.Setup(r => r.Resolve(origin, 1L)).Returns(skill);
            _targetResolver.Setup(r => r.Resolve(origin, target, skill)).Returns(new[] { target });
            _hitQueue.Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>()))
                .ReturnsAsync(new HitOutcome(HitStatus.Landed, LandedDamage, SuPacketHitMode.SuccessAttack, false));
        }

        private static SkillInfo MakeSkill(TargetHitType hitType, byte range = 0, byte targetType = 0) => new(
            SkillVnum: 1, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
            Type: 0, HitType: hitType, Range: range, TargetRange: 2, TargetType: targetType,
            Element: 0, MpCost: 0, BCards: Array.Empty<BCardDto>());
    }
}
