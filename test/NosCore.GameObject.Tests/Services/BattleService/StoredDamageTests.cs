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
using NodaTime;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class StoredDamageTests
    {
        private const long StoringSkillId = 1649;
        private const long OtherStoringSkillId = 1994;
        private const long AttackSkillId = 200;
        private const long DebuffSkillId = 230;

        private TestWorld World;
        private ClientSession _session;
        private MonsterComponentBundle _monster;
        private Mock<IBuffService> _buffs;
        private List<BuffInstance> _active;
        private readonly List<HitRequest> _hits = new();

        private PlayerComponentBundle Caster => _session.Character;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _monster = World.GetBaseMap(TestWorld.TestMapId)
                .SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 1000 }, 5, 5, false);

            var skills = World.Freeze<Mock<ISkillResolver>>();
            skills.Setup(s => s.Resolve(It.IsAny<IAliveEntity>(), StoringSkillId))
                .Returns(Skill(1649, Card(BCardEffect.FireCannoneerRangeBuffStoresDamage, 30, 3000)));
            skills.Setup(s => s.Resolve(It.IsAny<IAliveEntity>(), OtherStoringSkillId))
                .Returns(Skill(1994, Card(BCardEffect.FireCannoneerRangeBuffStoresDamageNegated, 30, 3000)));
            skills.Setup(s => s.Resolve(It.IsAny<IAliveEntity>(), AttackSkillId)).Returns(Skill(200));
            skills.Setup(s => s.Resolve(It.IsAny<IAliveEntity>(), DebuffSkillId)).Returns(Skill(230) with { Kind = SkillKind.Debuff });
            _active = [];
            _buffs = World.Freeze<Mock<IBuffService>>();
            _buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(() => _active);
            _buffs.Setup(b => b.RemoveEffectAsync(It.IsAny<IAliveEntity>(), It.IsAny<BCardEffect>()))
                .Callback((IAliveEntity _, BCardEffect effect) => _active.RemoveAll(buff => buff.BCards.Any(card => card.Effect() == effect)))
                .Returns(Task.CompletedTask);
        }

        private static SkillInfo Skill(short vnum, params BCardDto[] cards) =>
            new(vnum, vnum, 0, 0, 0, 0, 0, TargetHitType.SingleTargetHit, 1, 0, SkillReach.TargetedSkill, 0, 0, cards);

        private static BCardDto Card(BCardEffect effect, int first, int second) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second };

        [TestMethod]
        [DataRow(2000, 600, DisplayName = "30% of the damage")]
        [DataRow(100, 300, DisplayName = "no less than 300")]
        [DataRow(50000, 3000, DisplayName = "no more than 3000 for one target")]
        public async Task TheNextAttackCarriesTheStoredDamage(int dealt, int carried)
        {
            await new Spec("The attack after a storing skill carries what the skill stored")
                .Given(EveryHitDeals_, dealt)
                .AndAsync(TheCasterStoresDamage)
                .WhenAsync(TheCasterUses_, AttackSkillId)
                .Then(TheLastHitShouldCarry_, carried)
                .And(TheCardShouldBeGone_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task IcebergWarningStoresDamageForItsOwnCard()
        {
            await new Spec("The attack after Iceberg Warning carries what that skill stored and ends Ice Cold")
                .Given(EveryHitDeals_, 2000)
                .AndAsync(TheCasterUses_, OtherStoringSkillId)
                .And(TheCasterGetsCard_With_, (short)4421, BCardEffect.BearSpiritNextSkillDamageFromStoredNegated)
                .WhenAsync(TheCasterUses_, AttackSkillId)
                .Then(TheLastHitShouldCarry_, 600)
                .And(TheCardShouldBeGone_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheAttackAfterThatOneIsPlain()
        {
            await new Spec("The stored damage is spent by one attack")
                .Given(EveryHitDeals_, 2000)
                .AndAsync(TheCasterStoresDamage)
                .AndAsync(TheCasterUses_, AttackSkillId)
                .WhenAsync(TheCasterUses_, AttackSkillId)
                .Then(TheLastHitShouldCarry_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DamageStoredEarlierIsNotAddedToTheNextCard()
        {
            await new Spec("A storing skill starts again from nothing")
                .Given(EveryHitDeals_, 2000)
                .AndAsync(TheCasterUses_, StoringSkillId)
                .AndAsync(TheCasterStoresDamage)
                .WhenAsync(TheCasterUses_, AttackSkillId)
                .Then(TheLastHitShouldCarry_, 600)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADebuffLeavesTheStoredDamage()
        {
            await new Spec("A skill that only inflicts a debuff leaves the stored damage for the next blow")
                .Given(EveryHitDeals_, 2000)
                .AndAsync(TheCasterStoresDamage)
                .WhenAsync(TheCasterUses_, DebuffSkillId)
                .Then(TheLastHitShouldCarry_, 0)
                .And(TheCardShouldBeGone_, false)
                .ExecuteAsync();
        }

        private void EveryHitDeals_(int damage) => World.EveryHitLands(_hits.Add, damage);

        private async Task TheCasterStoresDamage()
        {
            await TheCasterUses_(StoringSkillId);
            TheCasterGetsCard_With_(860, BCardEffect.BearSpiritNextSkillDamageFromStored);
        }

        private void TheCasterGetsCard_With_(short cardId, BCardEffect effect) => _active.Add(new BuffInstance(cardId, BuffType.Good,
            null, Instant.MinValue, Instant.MaxValue, [Card(effect, 300, 30000)]));

        private async Task TheCasterUses_(long skillId) =>
            Assert.IsTrue(await World.Create<GameObject.Services.BattleService.BattleService>()
                .Hit(Caster, _monster, new HitArguments { SkillId = skillId }));

        private void TheLastHitShouldCarry_(int damage) => Assert.AreEqual(damage, _hits[^1].Skill.StoredDamage);

        private void TheCardShouldBeGone_(bool gone) => Assert.AreEqual(gone, _active.Count == 0);
    }
}
