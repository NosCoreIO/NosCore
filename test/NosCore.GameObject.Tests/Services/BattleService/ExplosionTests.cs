//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class ExplosionTests
    {
        private const short SmallWiggler = 229;
        private const int Radius = 2;
        private const int ExplosionDamage = 500;
        private const int FullHp = 5000;
        private const int CaughtEffect = 194;

        private TestWorld World;
        private MapInstance _map;
        private ClientSession _target;
        private ClientSession _nearby;
        private ClientSession _farAway;
        private Mock<IGameEventDispatcher> _gameEvents;
        private Mock<ISkillResolver> _skills;
        private readonly List<HitRequest> _hits = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _map = World.GetBaseMap(TestWorld.TestMapId);
            _target = await PlayerAtAsync(10, 10);
            _nearby = await PlayerAtAsync(10, 13);
            _farAway = await PlayerAtAsync(10, 14);

            World.UseReal<ITargetResolver, TargetResolver>();
            World.UseReal<IExplosionService, ExplosionService>();
            _skills = World.Freeze<Mock<ISkillResolver>>();
            CastsASkillCarrying();
            World.Freeze<Mock<IHitQueue>>()
                .Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>()))
                .Callback<HitRequest>(_hits.Add)
                .Returns<HitRequest>(h => Task.FromResult(new HitOutcome(HitStatus.Landed, h.Skill.FixedDamage ?? 10,
                    SuPacketHitMode.SuccessAttack, false)));
            _gameEvents = World.Freeze<Mock<IGameEventDispatcher>>();
            foreach (var session in new[] { _target, _nearby, _farAway })
            {
                session.Character.MaxHp = FullHp;
                session.Character.Hp = FullHp;
            }
        }

        private async Task<ClientSession> PlayerAtAsync(short x, short y)
        {
            var session = await World.CreateSessionAsync();
            session.Character.MapInstance = _map;
            session.Character.PositionX = x;
            session.Character.PositionY = y;
            return session;
        }

        private MonsterComponentBundle Spawn(short x, short y, bool disappearsAfterHitting = false) =>
            _map.SpawnMonster(new NpcMonsterDto
            {
                NpcMonsterVNum = SmallWiggler, MaxHp = 100, BasicRange = 1, BasicCooldown = 12,
                DisappearAfterHitting = disappearsAfterHitting,
            }, x, y, false);

        private void CastsASkillCarrying(params BCardDto[] cards) =>
            _skills.Setup(r => r.ResolveBasic(It.IsAny<IAliveEntity>()))
                .Returns(new SkillInfo(0, 0, 12, 11, -1, 0, 0, Data.Enumerations.Battle.TargetHitType.SingleTargetHit,
                    1, 0, 0, 0, 0, cards));

        private static BCardDto SkillExplosion(short radius, short damage) => new()
        {
            Type = BCardEffect.SpecialDamageAndExplosionsExplosionCauses.Type(),
            SubType = BCardEffect.SpecialDamageAndExplosionsExplosionCauses.SubType(),
            FirstData = radius,
            SecondData = damage,
        };

        private void Explodes(MonsterComponentBundle monster) =>
            World.Freeze<Mock<IBattleStatsProvider>>()
                .Setup(s => s.GetStats(It.IsAny<IAliveEntity>()))
                .Returns<IAliveEntity>(e => e.VisualType == VisualType.Monster && e.VisualId == monster.VisualId
                    ? new CombatStats { ExplosionRadius = Radius, ExplosionDamage = ExplosionDamage }
                    : new CombatStats());

        private Task<bool> SwingsAtTheTargetAsync(MonsterComponentBundle monster) =>
            World.Create<GameObject.Services.BattleService.BattleService>()
                .Hit(monster, _target.Character, new HitArguments { BasicAttack = true });

        [TestMethod]
        public async Task ABlowThatLandsTakesTheExplosionOffEveryPlayerWithinItsRadius()
        {
            var wiggler = Spawn(10, 11);
            Explodes(wiggler);

            await SwingsAtTheTargetAsync(wiggler);

            TheExplosionTook(ExplosionDamage);
            Assert.AreEqual(1, _hits.Count, "only the blow is a hit, the explosion is not one");
            PacketAssert.AreEqual(new EffectPacket
            {
                EffectType = VisualType.Player,
                VisualEntityId = _nearby.Character.VisualId,
                Id = CaughtEffect,
            }, _map.LastPackets.OfType<EffectPacket>().Single(e => e.VisualEntityId == _nearby.Character.VisualId));
        }

        [TestMethod]
        public async Task ABlowThatMissesSetsOffNoExplosion()
        {
            var wiggler = Spawn(10, 11);
            Explodes(wiggler);
            World.Freeze<Mock<IHitQueue>>().Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>()))
                .ReturnsAsync(new HitOutcome(HitStatus.Missed, 0, SuPacketHitMode.Miss, false));

            await SwingsAtTheTargetAsync(wiggler);

            TheExplosionTook(0);
        }

        [TestMethod]
        public async Task AnExplosionLeavesItsVictimsAtOneHp()
        {
            var wiggler = Spawn(10, 11);
            Explodes(wiggler);
            _nearby.Character.Hp = 100;

            await SwingsAtTheTargetAsync(wiggler);

            Assert.AreEqual(1, _nearby.Character.Hp);
        }

        [TestMethod]
        public async Task AnExplosionTakesNothingFromSomeoneWhoseHpCannotBeLost()
        {
            var wiggler = Spawn(10, 11);
            Explodes(wiggler);
            var spared = _nearby.Character.VisualId;
            World.Freeze<Mock<IBuffService>>()
                .Setup(b => b.HasEffect(It.Is<IAliveEntity>(e => e.VisualId == spared),
                    BCardEffect.TimeCircleSkillsDisableHpConsumption))
                .Returns(true);

            await SwingsAtTheTargetAsync(wiggler);

            Assert.AreEqual(FullHp, _nearby.Character.Hp);
            Assert.AreEqual(FullHp - ExplosionDamage, _target.Character.Hp);
        }

        private void TheExplosionTook(int damage)
        {
            Assert.AreEqual(FullHp - damage, _target.Character.Hp);
            Assert.AreEqual(FullHp - damage, _nearby.Character.Hp);
            Assert.AreEqual(FullHp, _farAway.Character.Hp);
        }

        [TestMethod]
        public async Task AnExplosionSparesTheMonstersAroundIt()
        {
            var wiggler = Spawn(10, 11);
            var neighbour = Spawn(11, 11);
            neighbour.MaxHp = FullHp;
            neighbour.Hp = FullHp;
            Explodes(wiggler);

            await SwingsAtTheTargetAsync(wiggler);

            Assert.AreEqual(FullHp, neighbour.Hp);
        }

        [TestMethod]
        public async Task AMonsterWithoutAnExplosionOnlyHitsItsTarget()
        {
            var monster = Spawn(10, 11);
            Explodes(Spawn(30, 30));

            await SwingsAtTheTargetAsync(monster);

            Assert.AreEqual(_target.Character.VisualId, _hits.Single().Target.VisualId);
        }

        [TestMethod]
        public async Task ASkillCarryingAnExplosionTakesItsDamageOffEveryPlayerWithinItsRadius()
        {
            var monster = Spawn(10, 11);
            CastsASkillCarrying(SkillExplosion(Radius, ExplosionDamage));

            await SwingsAtTheTargetAsync(monster);

            TheExplosionTook(ExplosionDamage);
        }

        [TestMethod]
        public async Task AnExplosionCatchesWhoeverStoodInItsRadiusWhenTheCastLanded()
        {
            var monster = Spawn(10, 11);
            CastsASkillCarrying(SkillExplosion(Radius, ExplosionDamage));
            TheBlowPushesItsTargetTo(10, 30);

            await SwingsAtTheTargetAsync(monster);

            TheExplosionTook(ExplosionDamage);
        }

        // Flame Explosion (skill 374) carries 60 and 4, the 4 times the caster's level.
        [TestMethod]
        [DataRow(59, 4 * 50)]
        [DataRow(60, 0)]
        public async Task ASkillWithAChanceOfAnExplosionCatchesItsTargetAlone(int rolled, int taken)
        {
            var monster = Spawn(10, 11);
            monster.Level = 50;
            CastsASkillCarrying(ChanceOfExplosion(60, 4));
            Rolls(rolled);

            await SwingsAtTheTargetAsync(monster);

            Assert.AreEqual((FullHp - taken, FullHp), (_target.Character.Hp, _nearby.Character.Hp));
        }

        [TestMethod]
        public async Task ASkillWithAChanceOfAnExplosionSetsOffNoneWhenItMisses()
        {
            CastsASkillCarrying(ChanceOfExplosion(60, 4));
            Rolls(0);
            World.Freeze<Mock<IHitQueue>>().Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>()))
                .ReturnsAsync(new HitOutcome(HitStatus.Missed, 0, SuPacketHitMode.Miss, false));

            await SwingsAtTheTargetAsync(Spawn(10, 11));

            Assert.AreEqual(FullHp, _target.Character.Hp);
        }

        private static BCardDto ChanceOfExplosion(short chance, short perLevel) => new()
        {
            Type = BCardEffect.SpecialDamageAndExplosionsChanceExplosion.Type(),
            SubType = BCardEffect.SpecialDamageAndExplosionsChanceExplosion.SubType(),
            FirstData = chance,
            SecondData = perLevel,
            IsSecondLevelScaled = true,
        };

        private void Rolls(int roll) => World.Freeze<Mock<IRandomProvider>>()
            .Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns(roll);

        private void TheBlowPushesItsTargetTo(short x, short y) =>
            World.Freeze<Mock<IHitQueue>>()
                .Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>()))
                .Callback<HitRequest>(h =>
                {
                    _hits.Add(h);
                    h.Target.PositionX = x;
                    h.Target.PositionY = y;
                })
                .Returns<HitRequest>(h => Task.FromResult(new HitOutcome(HitStatus.Landed, h.Skill.FixedDamage ?? 10,
                    SuPacketHitMode.SuccessAttack, false)));

        [TestMethod]
        public async Task ASkillExplosionAddsItsDamageToTheAttackersOwnAndKeepsTheWiderRadius()
        {
            var wiggler = Spawn(10, 11);
            Explodes(wiggler);
            CastsASkillCarrying(SkillExplosion(1, 200));

            await SwingsAtTheTargetAsync(wiggler);

            TheExplosionTook(ExplosionDamage + 200);
        }

        [TestMethod]
        public async Task AMonsterThatDisappearsAfterHittingDiesByItsOwnHand()
        {
            var wiggler = Spawn(10, 11, disappearsAfterHitting: true);
            Explodes(wiggler);

            await SwingsAtTheTargetAsync(wiggler);

            Assert.IsFalse(wiggler.IsAlive);
            Assert.AreEqual(0, wiggler.Hp);
            PacketAssert.AreEqual(new DiePacket
            {
                VisualType = VisualType.Monster,
                VisualId = wiggler.VisualId,
                TargetVisualType = VisualType.Monster,
                TargetId = wiggler.VisualId,
            }, _map.LastPackets.OfType<DiePacket>().Single());
            _gameEvents.Verify(e => e.RaiseAsync(It.Is<EntityDiedEvent>(d =>
                d.Victim.VisualId == wiggler.VisualId && d.HitSnapshot.Count == 0)), Times.Once);
        }

        [TestMethod]
        public async Task AMonsterThatDoesNotDisappearAfterHittingStaysStanding()
        {
            var monster = Spawn(10, 11);

            await SwingsAtTheTargetAsync(monster);

            Assert.IsTrue(monster.IsAlive);
            Assert.IsFalse(_map.LastPackets.OfType<DiePacket>().Any());
        }

        [TestMethod]
        public async Task TheBodyOfAFallenMonsterExplodesOnEveryoneWithinItsRadius()
        {
            var lanetan = Spawn(10, 11);
            Explodes(lanetan);
            lanetan.Hp = 0;
            lanetan.IsAlive = false;

            var exploding = World.Create<ExplosionService>().ExplodeAfterDeathAsync(lanetan, Radius, ExplosionDamage);
            TheExplosionTook(0);
            World.Clock.Advance(Duration.FromSeconds(1));
            await exploding;

            TheExplosionTook(ExplosionDamage);
        }
    }
}
