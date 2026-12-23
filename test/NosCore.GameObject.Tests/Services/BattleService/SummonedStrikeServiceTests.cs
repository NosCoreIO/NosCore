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
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class SummonedStrikeServiceTests
    {
        private const short HeroCard = 4360;
        private const short Hero = 2398;
        private const short HeroEffect = 8682;

        private TestWorld World;
        private ClientSession _session;
        private MapInstance _map;
        private MonsterComponentBundle _first;
        private MonsterComponentBundle _second;
        private Mock<IRandomProvider> _random;
        private Mock<IHitQueue> _hitQueue;
        private CombatStats _stats = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _map = _session.Character.MapInstance;
            _session.Character.PositionX = 10;
            _session.Character.PositionY = 10;
            var target = new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 1000, Level = 10 };
            _first = _map.SpawnMonster(target, 11, 11, false);
            _second = _map.SpawnMonster(target, 12, 11, false);
            World.Inject(new List<NpcMonsterDto>
            {
                target,
                new()
                {
                    NpcMonsterVNum = Hero, MaxHp = 10, Level = 1, IsHostile = true, BasicSkill = HeroEffect,
                    DisappearAfterHitting = true, DisappearAfterSeconds = true, LosesHpOverTime = true,
                },
            });
            World.UseReal<INpcMonsterCatalog, NpcMonsterCatalog>();
            World.Freeze<Mock<ICardCatalog>>().Setup(c => c.GetCard(HeroCard))
                .Returns(new CardDto { CardId = HeroCard, SummonedHeroVNum = Hero });
            World.Freeze<Mock<IBattleStatsProvider>>().Setup(s => s.GetStats(It.IsAny<NosCore.GameObject.Ecs.Interfaces.IAliveEntity>())).Returns(() => _stats);
            _random = World.Freeze<Mock<IRandomProvider>>();
            _random.Setup(r => r.Next(2, 5)).Returns(3);
            _hitQueue = World.Freeze<Mock<IHitQueue>>();
            _hitQueue.Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>())).ReturnsAsync((HitRequest h) =>
                new HitOutcome(HitStatus.Landed, h.Skill.FixedDamage ?? 0, SuPacketHitMode.SuccessAttack, false));
            World.UseReal<ISummonService, SummonService>();
            _map.LastPackets.Clear();
        }

        [TestMethod]
        public async Task AHeroAppearsNearItsCallerAndStrikesEveryTarget()
        {
            await new Spec("A hero appears a few cells away, never fights on its own, and strikes each target for its share of whole hundreds")
                .Given(TheHeroComesFor_Percent, 30)
                .WhenAsync(ASkillDeals_And_Async, 1099, 250)
                .Then(TheHeroShouldStandPeacefullyAt_And_, (short)7, (short)7)
                .AndAsync(TheHeroShouldHaveStruckFor_And_Async, 300, 60)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHeroLeavesATargetItsCallerMayNoLongerAttack()
        {
            await new Spec("A target that stops being attackable before the hero's blow lands is left alone")
                .Given(TheHeroComesFor_Percent, 30)
                .WhenAsync(ASkillDeals_And_Async, 1000, 1000)
                .And(TheSecondTargetCanNoLongerBeAttacked)
                .ThenAsync(OnlyTheFirstShouldBeStruckAsync)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(20, (short)1)]
        [DataRow(0, (short)0)]
        public async Task NoHeroComesOnAFailedRollOrABasicAttack(int roll, short castId)
        {
            await new Spec("A hero only comes when its chance rolls, and only for a skill")
                .Given(TheHeroComesFor_Percent, 30)
                .And(TheRollIs_, roll)
                .WhenAsync(TheAttackOf_Deals_And_Async, castId, 1000, 1000)
                .Then(NothingShouldBeSeen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADragonStrikesAtOnceFromTheAttacker()
        {
            await new Spec("A dragon's blow follows the hit at once, is drawn from the attacker and never kills")
                .Given(ADragonComesFor_Percent, 70)
                .WhenAsync(ABlowDeals_Async, 1001)
                .Then(TheDragonShouldHaveStruckFor_, 700)
                .ExecuteAsync();
        }

        private void TheHeroComesFor_Percent(int percent) => _stats = new CombatStats { HeroStrike = new HeroStrike(20, percent, HeroCard) };

        private void ADragonComesFor_Percent(int percent) => _stats = new CombatStats { DragonStrikes = [new DragonStrike(5, percent)] };

        private void TheRollIs_(int roll) => _random.Setup(r => r.Next(0, 100)).Returns(roll);

        private Task ASkillDeals_And_Async(int first, int second) => TheAttackOf_Deals_And_Async(1, first, second);

        private Task TheAttackOf_Deals_And_Async(short castId, int first, int second) => World.Create<SummonedStrikeService>()
            .CallHeroAsync(_session.Character, Skill(castId), [new SummonedBlow(_first, first), new SummonedBlow(_second, second)]);

        private Task ABlowDeals_Async(int damage) => World.Create<SummonedStrikeService>().StrikeWithDragonsAsync(_session.Character, _first,
            Skill(0), new HitOutcome(HitStatus.Landed, damage, SuPacketHitMode.SuccessAttack, false));

        private static SkillInfo Skill(short castId) => new(SkillVnum: 1, CastId: castId, Cooldown: 0, AttackAnimation: 0, CastEffect: 0,
            Effect: 0, Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0, TargetType: 0, Element: 0, MpCost: 0,
            BCards: Array.Empty<BCardDto>());

        private void TheSecondTargetCanNoLongerBeAttacked() => _second.NoAttack = true;

        private async Task OnlyTheFirstShouldBeStruckAsync()
        {
            World.Clock.AdvanceSeconds(1);
            await Eventually.TrueAsync(() => _map.LastPackets.OfType<SuPacket>().Any());
            await _map.Executor.RunAsync(() => Task.CompletedTask);
            Assert.AreEqual(_first.VisualId, _map.LastPackets.OfType<SuPacket>().Single().TargetId);
        }

        private MonsterComponentBundle SummonedHero() => _map.EnumerateMonsters().Single(m => m.VNum == Hero);

        private void TheHeroShouldStandPeacefullyAt_And_(short x, short y)
        {
            var hero = SummonedHero();
            Assert.AreEqual((x, y, (byte)2, false), (hero.PositionX, hero.PositionY, hero.Direction, hero.IsHostile));
        }

        private async Task TheHeroShouldHaveStruckFor_And_Async(int first, int second)
        {
            World.Clock.AdvanceSeconds(1);
            await Eventually.TrueAsync(() => _map.LastPackets.OfType<SuPacket>().Count() == 2);
            PacketAssert.AreEqual(Strike(VisualType.Monster, SummonedHero().VisualId, _first, first, 11, HeroEffect), _map.LastPackets.OfType<SuPacket>().First());
            PacketAssert.AreEqual(Strike(VisualType.Monster, SummonedHero().VisualId, _second, second, 11, 1047), _map.LastPackets.OfType<SuPacket>().Last());
            _hitQueue.Verify(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Skill.SparesTarget && h.Origin.VisualType == VisualType.Player)), Times.Exactly(2));
        }

        private void TheDragonShouldHaveStruckFor_(int damage)
        {
            PacketAssert.AreEqual(Strike(VisualType.Player, _session.Character.VisualId, _first, damage, null, 7922), _map.LastPackets.OfType<SuPacket>().Single());
            _hitQueue.Verify(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Skill.SparesTarget)), Times.Once);
        }

        private void NothingShouldBeSeen() => Assert.AreEqual(0, _map.LastPackets.Count);

        private static SuPacket Strike(VisualType type, long id, MonsterComponentBundle target, int damage, short? animation, short effect) => new()
        {
            VisualType = type, VisualId = id, TargetVisualType = VisualType.Monster, TargetId = target.VisualId,
            SkillVnum = null, AttackAnimation = animation, SkillEffect = effect, PositionX = -1, PositionY = -1,
            TargetIsAlive = true, HpPercentage = 100, Damage = (uint)damage, HitMode = SuPacketHitMode.SuccessAttack, SkillTypeMinusOne = 1,
        };
    }
}
