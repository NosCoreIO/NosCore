//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class HitOutcomeTests
    {
        private Mock<ISkillResolver> _skillResolver;
        private Mock<ITargetResolver> _targetResolver;
        private Mock<IHitQueue> _hitQueue;
        private Mock<IGameEventDispatcher> _gameEvents;
        private Mock<IBattleStatsProvider> _stats;
        private Mock<IOnyxDragonService> _onyx;
        private Mock<ISummonedStrikeService> _summonedStrikes;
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
            World.Freeze<Mock<ICastDelayService>>().Setup(d => d.WaitAsync(It.IsAny<NodaTime.Duration>())).Returns(Task.CompletedTask);
            _stats = World.Freeze<Mock<IBattleStatsProvider>>();
            _stats.Setup(s => s.GetStats(It.IsAny<IAliveEntity>())).Returns(new CombatStats());
            _summonedStrikes = World.Freeze<Mock<ISummonedStrikeService>>();
            _onyx = World.Freeze<Mock<IOnyxDragonService>>();
            World.Inject<IBuffService>(World.Create<BuffService>());
            _service = World.Create<GameObject.Services.BattleService.BattleService>();
        }

        private static SkillInfo Skill(short castId = 1, byte targetType = 0) => new(
            SkillVnum: 1, CastId: castId, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
            Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0, TargetType: targetType,
            Element: 0, MpCost: 0, BCards: Array.Empty<BCardDto>());

        private async Task<IAliveEntity> PlayerAsync()
        {
            var character = (await World.CreateSessionAsync()).Character;
            character.Hp = 100;
            character.IsAlive = true;
            return character;
        }

        private void Lands(IAliveEntity origin, IAliveEntity target, SkillInfo skill, HitOutcome outcome)
        {
            _skillResolver.Setup(r => r.Resolve(origin, 1L)).Returns(skill);
            _targetResolver.Setup(r => r.Resolve(origin, target, It.IsAny<SkillInfo>())).Returns(new[] { target });
            _hitQueue.Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>())).ReturnsAsync(outcome);
        }

        [TestMethod]
        public async Task APlayerKilledByAHitDiesWithoutADiePacket()
        {
            IAliveEntity killer = World.SpawnMonster(100);
            var victim = await PlayerAsync();
            Lands(killer, victim, Skill(), new HitOutcome(HitStatus.Landed, 100, SuPacketHitMode.SuccessAttack, true));
            var map = World.GetBaseMap(TestWorld.TestMapId);
            map.LastPackets.Clear();

            Assert.IsTrue(await _service.Hit(killer, victim, new HitArguments { SkillId = 1 }));

            Assert.IsFalse(map.LastPackets.OfType<DiePacket>().Any());
            _gameEvents.Verify(e => e.RaiseAsync(It.Is<EntityDiedEvent>(d => d.Victim == victim && d.Killer == killer)), Times.Once);
        }

        [TestMethod]
        [DataRow(BCardEffect.HpmpDecreaseRemainingHp, 70, SuPacketHitMode.SuccessAttack, 270, 1000)]
        [DataRow(BCardEffect.HpmpDecreaseRemainingMp, 20, SuPacketHitMode.SuccessAttack, 900, 800)]
        [DataRow(BCardEffect.HealingBurningAndCastingDecreaseHp, 500, SuPacketHitMode.SuccessAttack, 400, 1000)]
        [DataRow(BCardEffect.RecoveryAndDamagePercentHpReduced, 60, SuPacketHitMode.SuccessAttack, 300, 1000)]
        [DataRow(BCardEffect.HpmpDecreaseRemainingHp, 0, SuPacketHitMode.SuccessAttack, 900, 1000)]
        [DataRow(BCardEffect.HealingBurningAndCastingRestoreHp, 50, SuPacketHitMode.SuccessAttack, 900, 1000)]
        [DataRow(BCardEffect.HpmpDecreaseRemainingHp, 70, SuPacketHitMode.Miss, 900, 1000)]
        public async Task ASkillsOwnLineTakesFromTheBarsAfterItsBlowIsShown(BCardEffect effect, int first, SuPacketHitMode mode, int hp, int mp)
        {
            IAliveEntity boss = World.SpawnMonster(100);
            var victim = (await World.CreateSessionAsync()).Character;
            (victim.MaxHp, victim.Hp, victim.MaxMp, victim.Mp) = (1050, 900, 1000, 1000);
            var skill = Skill() with { BCards = [new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = first }] };
            Lands(boss, victim, skill, new HitOutcome(HitStatus.Landed, 100, mode, false, HpLeft: 900, HpBefore: 1000));
            var map = World.GetBaseMap(TestWorld.TestMapId);
            map.LastPackets.Clear();

            await _service.Hit(boss, victim, new HitArguments { SkillId = 1 });

            Assert.AreEqual((hp, mp), (victim.Hp, victim.Mp));
            var shown = map.LastPackets.Where(p => p is SuPacket or DmPacket).ToList();
            Assert.AreEqual(900, ((SuPacket)shown[0]).TargetCurrentHp);
            Assert.AreEqual(hp < 900 ? 900 - hp : 0, shown.OfType<DmPacket>().Sum(p => p.Damages));
        }

        [TestMethod]
        public async Task AMonsterThatFellWithHpLeftIsStruckAliveThenDies()
        {
            var killer = await PlayerAsync();
            var monster = World.SpawnMonster(60);
            var fell = new HitOutcome(HitStatus.Landed, 40, SuPacketHitMode.SuccessAttack, true, HpLeft: 60, FellEarly: true);
            Lands(killer, monster, Skill(), fell);
            _hitQueue.Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>())).Callback(() => monster.IsAlive = false).ReturnsAsync(fell);
            var map = World.GetBaseMap(TestWorld.TestMapId);
            map.LastPackets.Clear();

            await _service.Hit(killer, monster, new HitArguments { SkillId = 1 });

            var hit = map.LastPackets.OfType<SuPacket>().Single();
            Assert.IsTrue(hit.TargetIsAlive);
            Assert.AreEqual(60, hit.HpPercentage);
            PacketAssert.AreEqual(new DiePacket
            {
                VisualType = VisualType.Monster,
                VisualId = monster.VisualId,
                TargetVisualType = VisualType.Player,
                TargetId = killer.VisualId,
            }, map.LastPackets.OfType<DiePacket>().Single());
        }

        [TestMethod]
        public async Task AMonsterKilledByAHitDiesWithoutADiePacket()
        {
            var killer = await PlayerAsync();
            IAliveEntity monster = World.SpawnMonster(100);
            Lands(killer, monster, Skill(), new HitOutcome(HitStatus.Landed, 100, SuPacketHitMode.SuccessAttack, true));
            var map = World.GetBaseMap(TestWorld.TestMapId);
            map.LastPackets.Clear();

            await _service.Hit(killer, monster, new HitArguments { SkillId = 1 });

            Assert.IsFalse(map.LastPackets.OfType<DiePacket>().Any());
            _gameEvents.Verify(e => e.RaiseAsync(It.Is<EntityDiedEvent>(d => d.Victim == monster)), Times.Once);
        }

        [TestMethod]
        public async Task ACancelledHitShowsNothingAndDamagesNobody()
        {
            var origin = await PlayerAsync();
            IAliveEntity monster = World.SpawnMonster(100);
            Lands(origin, monster, Skill(), new HitOutcome(HitStatus.Cancelled, 0, SuPacketHitMode.SuccessAttack, false));
            var map = World.GetBaseMap(TestWorld.TestMapId);
            map.LastPackets.Clear();

            await _service.Hit(origin, monster, new HitArguments { SkillId = 1 });

            Assert.IsFalse(map.LastPackets.OfType<SuPacket>().Any());
            _gameEvents.Verify(e => e.RaiseAsync(It.IsAny<EntityDamagedEvent>()), Times.Never);
        }

        [TestMethod]
        public async Task AnOnyxBlowIsShownOnlyWhenTheHitCarriedOne()
        {
            var origin = await PlayerAsync();
            IAliveEntity monster = World.SpawnMonster(1000);
            var skill = Skill();
            Lands(origin, monster, skill, new HitOutcome(HitStatus.Landed, 100, SuPacketHitMode.SuccessAttack, false, OnyxDamage: 50));

            await _service.Hit(origin, monster, new HitArguments { SkillId = 1 });
            _onyx.Verify(o => o.StrikeAsync(origin, monster, It.IsAny<SkillInfo>(), 50), Times.Once);

            _hitQueue.Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>()))
                .ReturnsAsync(new HitOutcome(HitStatus.Landed, 100, SuPacketHitMode.SuccessAttack, false));
            await _service.Hit(origin, monster, new HitArguments { SkillId = 1 });
            _onyx.Verify(o => o.StrikeAsync(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<SkillInfo>(), It.IsAny<int>()), Times.Once);
        }

        [TestMethod]
        public async Task AHitThatFailsToProcessIsLoggedAndTheCastStillEnds()
        {
            var origin = await PlayerAsync();
            IAliveEntity monster = World.SpawnMonster(100);
            Lands(origin, monster, Skill(), new HitOutcome(HitStatus.Landed, 0, SuPacketHitMode.SuccessAttack, false));
            _hitQueue.Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>())).ThrowsAsync(new InvalidOperationException());
            var map = World.GetBaseMap(TestWorld.TestMapId);
            map.LastPackets.Clear();

            Assert.IsTrue(await _service.Hit(origin, monster, new HitArguments { SkillId = 1 }));

            Assert.IsFalse(map.LastPackets.OfType<SuPacket>().Any());
        }

        private async Task<(IAliveEntity Origin, IAliveEntity Monster)> SecondAttackSceneAsync(int roll, short castId = 0, int chance = 20)
        {
            var origin = await PlayerAsync();
            IAliveEntity monster = World.SpawnMonster(10_000);
            Lands(origin, monster, Skill(castId), new HitOutcome(HitStatus.Landed, 10, SuPacketHitMode.SuccessAttack, false));
            _stats.Setup(s => s.GetStats(origin)).Returns(new CombatStats { SecondBasicAttackChance = chance, SecondBasicAttackPercent = 50 });
            World.Random.Setup(r => r.Next(0, 100)).Returns(roll);
            return (origin, monster);
        }

        [TestMethod]
        public async Task ASuccessfulRollStrikesASecondBasicAttackAtItsShareOfTheDamage()
        {
            var (origin, monster) = await SecondAttackSceneAsync(roll: 19);

            await _service.Hit(origin, monster, new HitArguments { SkillId = 1 });

            _hitQueue.Verify(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Skill.DamagePercent == 100)), Times.Once);
            _hitQueue.Verify(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Skill.DamagePercent == 50 && h.IsPrimaryTarget && h.Target == monster)), Times.Once);
        }

        [TestMethod]
        public async Task AFailedRollStrikesOnce()
        {
            var (origin, monster) = await SecondAttackSceneAsync(roll: 20);

            await _service.Hit(origin, monster, new HitArguments { SkillId = 1 });

            _hitQueue.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Once);
        }

        [TestMethod]
        public async Task OnlyABasicAttackCanStrikeTwice()
        {
            var (origin, monster) = await SecondAttackSceneAsync(roll: 0, castId: 3);

            await _service.Hit(origin, monster, new HitArguments { SkillId = 1 });

            _hitQueue.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Once);
        }

        [TestMethod]
        public async Task AMissedBasicAttackDoesNotStrikeTwice()
        {
            var (origin, monster) = await SecondAttackSceneAsync(roll: 0);
            _hitQueue.Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>()))
                .ReturnsAsync(new HitOutcome(HitStatus.Missed, 0, SuPacketHitMode.Miss, false));

            await _service.Hit(origin, monster, new HitArguments { SkillId = 1 });

            _hitQueue.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Once);
        }

        [TestMethod]
        public async Task TheSecondBasicAttackDoesNotChainIntoAThird()
        {
            var (origin, monster) = await SecondAttackSceneAsync(roll: 0);

            await _service.Hit(origin, monster, new HitArguments { SkillId = 1 });

            _hitQueue.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Exactly(2));
        }

        [TestMethod]
        public async Task AHeroIsOfferedEveryoneTheSkillLeftStandingAndADragonEachBlow()
        {
            var origin = await PlayerAsync();
            IAliveEntity struck = World.SpawnMonster(10_000);
            IAliveEntity killed = World.SpawnMonster(100);
            IAliveEntity neighbour = World.SpawnMonster(10_000);
            var skill = Skill() with { HitType = TargetHitType.SingleAoeTargetHit, TargetRange = 2 };
            Lands(origin, struck, skill, new HitOutcome(HitStatus.Landed, 200, SuPacketHitMode.SuccessAttack, false));
            _hitQueue.Setup(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Target == killed)))
                .ReturnsAsync(new HitOutcome(HitStatus.Landed, 100, SuPacketHitMode.SuccessAttack, true));
            _targetResolver.Setup(r => r.Resolve(origin, struck, It.IsAny<SkillInfo>())).Returns(new[] { struck, killed, neighbour });

            await _service.Hit(origin, struck, new HitArguments { SkillId = 1 });

            _summonedStrikes.Verify(s => s.CallHeroAsync(origin, It.IsAny<SkillInfo>(), It.Is<IReadOnlyList<SummonedBlow>>(blows =>
                blows.SequenceEqual(new[] { new SummonedBlow(struck, 200), new SummonedBlow(neighbour, 200) }))), Times.Once);
            _summonedStrikes.Verify(s => s.StrikeWithDragonsAsync(origin, It.IsAny<IAliveEntity>(), It.IsAny<SkillInfo>(), It.IsAny<HitOutcome>()), Times.Exactly(3));
        }

        [TestMethod]
        public async Task AMissOnTheGroundIsDrawnAsAMissInTheArea()
        {
            var origin = await PlayerAsync();
            IAliveEntity monster = World.SpawnMonster(100);
            var ground = Skill(targetType: SkillReach.GroundSkill) with { Range = 8, TargetRange = 2, HitType = TargetHitType.ZoneHit };
            _skillResolver.Setup(r => r.Resolve(origin, 1L)).Returns(ground);
            _targetResolver.Setup(r => r.ResolveArea(origin, World.GetBaseMap(TestWorld.TestMapId), 5, 5, It.IsAny<SkillInfo>())).Returns(new[] { monster });
            _hitQueue.Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>()))
                .ReturnsAsync(new HitOutcome(HitStatus.Missed, 0, SuPacketHitMode.Miss, false));
            var map = World.GetBaseMap(TestWorld.TestMapId);
            map.LastPackets.Clear();

            Assert.IsTrue(await _service.HitArea(origin, 5, 5, new HitArguments { SkillId = 1 }));

            Assert.AreEqual(SuPacketHitMode.MeleeMissAoe, map.LastPackets.OfType<SuPacket>().Single(p => p.TargetId == monster.VisualId).HitMode);
        }

        [TestMethod]
        [DataRow(SuPacketHitMode.SuccessAttack, (byte)0, SuPacketHitMode.SuccessAttack, SuPacketHitMode.AttackedInAoe)]
        [DataRow(SuPacketHitMode.CriticalAttack, (byte)0, SuPacketHitMode.CriticalAttack, SuPacketHitMode.AttackedInAoeCrit)]
        [DataRow(SuPacketHitMode.NoDamageSuccess, (byte)0, SuPacketHitMode.NoDamageSuccess, SuPacketHitMode.AttackedInAoe)]
        [DataRow(SuPacketHitMode.Miss, (byte)0, SuPacketHitMode.Miss, SuPacketHitMode.MeleeMissAoe)]
        [DataRow(SuPacketHitMode.Miss, (byte)1, SuPacketHitMode.RangedMiss, SuPacketHitMode.RangedMiss)]
        public async Task OnlyTheMainTargetIsDrawnAsStruck(SuPacketHitMode rolled, byte skillType, SuPacketHitMode main, SuPacketHitMode other)
        {
            var origin = await PlayerAsync();
            IAliveEntity monster = World.SpawnMonster(100);
            IAliveEntity neighbour = World.SpawnMonster(100);
            var skill = Skill() with { Type = skillType, HitType = TargetHitType.SingleAoeTargetHit, TargetRange = 2 };
            Lands(origin, monster, skill, new HitOutcome(rolled == SuPacketHitMode.Miss ? HitStatus.Missed : HitStatus.Landed, 0, rolled, false));
            _targetResolver.Setup(r => r.Resolve(origin, monster, skill)).Returns(new[] { monster, neighbour });
            var map = World.GetBaseMap(TestWorld.TestMapId);
            map.LastPackets.Clear();

            await _service.Hit(origin, monster, new HitArguments { SkillId = 1 });

            var shown = map.LastPackets.OfType<SuPacket>().ToDictionary(p => p.TargetId, p => p.HitMode);
            Assert.AreEqual((main, other), (shown[monster.VisualId], shown[neighbour.VisualId]));
        }
    }
}
