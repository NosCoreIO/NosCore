//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class CastRefusalTests
    {
        private const long CastId = 4;
        private const short SkillVNum = 260;

        private TestWorld World;
        private ClientSession _caster;
        private Mock<ISkillResolver> _skillResolver;
        private Mock<IBuffService> _buffs;
        private Mock<ICastDelayService> _castDelay;
        private MonsterComponentBundle _monster;
        private IAliveEntity _target;
        private bool _accepted;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _caster = await World.CreateSessionAsync();
            _caster.Character.MapInstance = World.GetBaseMap(TestWorld.TestMapId);
            _monster = World.SpawnMonster(map: _caster.Character.MapInstance);
            _target = _monster;
            _skillResolver = World.Freeze<Mock<ISkillResolver>>();
            _skillResolver.Setup(r => r.Resolve(It.IsAny<IAliveEntity>(), CastId)).Returns(Skill(castTime: 0));
            _buffs = World.Freeze<Mock<IBuffService>>();
            _castDelay = World.Freeze<Mock<ICastDelayService>>();
            _castDelay.Setup(d => d.WaitAsync(It.IsAny<NodaTime.Duration>())).Returns(Task.CompletedTask);
        }

        [TestMethod]
        [DataRow(BCardEffect.HeatAndGravityGainGravity, false)]
        [DataRow(BCardEffect.HeatAndGravityGainAntiGravity, true)]
        public async Task AnOverloadedGravitationFieldLocksGravitationSkills(BCardEffect gain, bool accepted)
        {
            await new Spec("Too much gravitation makes the skills that add more of it unavailable, and only those")
                .Given(TheSkillCarries_, gain)
                .And(TheCasterCannotUse_, BCardEffect.SquadAndGravityGravitationSkillsDisabled)
                .WhenAsync(TheCasterCasts)
                .Then(TheCastShouldBeAccepted_, accepted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACastAtADeadMonsterOnlyEndsTheCast()
        {
            await new Spec("A cast at a monster that is already dead is refused with a cast cancel carrying its cast id")
                .Given(TheMonsterIsDead)
                .WhenAsync(TheCasterCasts)
                .Then(TheCastShouldBeRefused)
                .And(TheCancelShouldBe_, CancelPacketType.CancelCast)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACastWhoseTargetDiesDuringTheWindUpIsSpentOnNobody()
        {
            await new Spec("A cast whose monster dies before the wind-up ends goes through without a cancel")
                .Given(TheSkillHasACastTime)
                .And(TheMonsterDiesDuringTheWindUp)
                .WhenAsync(TheCasterCasts)
                .Then(TheCastShouldBeAccepted_, true)
                .And(NoCancelShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AStunnedCasterOnlyEndsTheCast()
        {
            await new Spec("A cast by a stunned caster is refused with a cast cancel")
                .Given(TheCasterIsStunned)
                .WhenAsync(TheCasterCasts)
                .Then(TheCastShouldBeRefused)
                .And(TheCancelShouldBe_, CancelPacketType.CancelCast)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMagicAttackUnderAMagicBanEndsTheCastWithTheClientLine()
        {
            await new Spec("A magic skill cast under a card that forbids magic attacks ends the cast and says the skill cannot be used here")
                .Given(TheSkillIsOfType_, (byte)2)
                .And(TheCasterCannotUse_, BCardEffect.SpecialAttackMagicDisabled)
                .WhenAsync(TheCasterCasts)
                .Then(TheCastShouldBeRefused)
                .And(TheCastShouldBeCancelledByItsSkill)
                .And(TheCannotUseSkillHereLineShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMagicAttackAroundTheCasterUnderAMagicBanEndsTheCastWithTheClientLine()
        {
            await new Spec("A magic skill that strikes everyone around its caster is refused under a card that forbids magic attacks")
                .Given(TheSkillIsAMagicAttackAroundTheCaster)
                .And(TheCasterCannotUse_, BCardEffect.SpecialAttackMagicDisabled)
                .WhenAsync(TheCasterCasts)
                .Then(TheCastShouldBeRefused)
                .And(TheCastShouldBeCancelledByItsSkill)
                .And(TheCannotUseSkillHereLineShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASelfBuffUnderAMagicBanGoesAhead()
        {
            await new Spec("A magic self buff attacks nobody, so a card that forbids magic attacks leaves it alone")
                .Given(TheSkillIsAMagicSelfBuff)
                .And(TheCasterCannotUse_, BCardEffect.SpecialAttackMagicDisabled)
                .WhenAsync(TheCasterCasts)
                .Then(TheCastShouldBeAccepted_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMeleeAttackUnderARangedBanIsNotRefusedForIt()
        {
            await new Spec("A melee skill cast under a card that forbids ranged attacks goes ahead")
                .Given(TheCasterCannotUse_, BCardEffect.SpecialAttackRangedDisabled)
                .WhenAsync(TheCasterCasts)
                .Then(NoAutoAttackCancelShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillUnderAngerStopsTheAutoAttack()
        {
            await new Spec("A skill cast under a card that allows only basic attacks is refused and stops the auto attack")
                .Given(TheCasterCannotUse_, BCardEffect.AngerSkillOnlyNormalAttacks)
                .WhenAsync(TheCasterCasts)
                .Then(TheCastShouldBeRefused)
                .And(TheCancelShouldBe_, CancelPacketType.CancelAutoAttack)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABasicAttackUnderAngerGoesAhead()
        {
            await new Spec("A basic attack under a card that allows only basic attacks goes ahead")
                .Given(TheCasterCannotUse_, BCardEffect.AngerSkillOnlyNormalAttacks)
                .And(TheSkillIsTheBasicAttack)
                .WhenAsync(TheCasterCasts)
                .Then(NoAutoAttackCancelShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(BCardEffect.CastingCastingSkillFailed)]
        [DataRow(BCardEffect.CastingCastingSkillFailedNegated)]
        public async Task ASkillUnderCastingFailedIsRefused(BCardEffect effect)
        {
            await new Spec("A skill cast under a card that makes skill casting fail is refused")
                .Given(TheCasterCannotUse_, effect)
                .WhenAsync(TheCasterCasts)
                .Then(TheCastShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABasicAttackUnderCastingFailedGoesAhead()
        {
            await new Spec("A basic attack under a card that makes skill casting fail goes ahead")
                .Given(TheCasterCannotUse_, BCardEffect.CastingCastingSkillFailed)
                .And(TheSkillIsTheBasicAttack)
                .WhenAsync(TheCasterCasts)
                .Then(NoAutoAttackCancelShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASelfBuffUnderCastingFailedOnlyEndsTheCast()
        {
            await new Spec("A self buff cast under a card that makes skill casting fail is refused with a cast cancel")
                .Given(TheCasterCannotUse_, BCardEffect.CastingCastingSkillFailed)
                .And(TheSkillIsASelfBuff)
                .WhenAsync(TheCasterCasts)
                .Then(TheCastShouldBeRefused)
                .And(TheCancelShouldBe_, CancelPacketType.CancelCast)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACasterThatCannotAttackOnlyEndsTheCast()
        {
            await new Spec("A cast by a caster under a card that forbids attacking is refused with a cast cancel")
                .Given(TheCasterCannotUse_, BCardEffect.AngerSkillCannotAttack)
                .WhenAsync(TheCasterCasts)
                .Then(TheCastShouldBeRefused)
                .And(TheCancelShouldBe_, CancelPacketType.CancelCast)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAttackAimedAtTheCasterItselfOnlyEndsTheCast()
        {
            await new Spec("An attack skill aimed at the caster itself is refused with a cast cancel")
                .Given(TheTargetIsTheCaster)
                .WhenAsync(TheCasterCasts)
                .Then(TheCastShouldBeRefused)
                .And(TheCancelShouldBe_, CancelPacketType.CancelCast)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAttackOnAnNpcStopsTheAutoAttack()
        {
            await new Spec("An attack on an NPC, which can never be hit, is refused and stops the auto attack")
                .Given(TheTargetIsAnNpc)
                .WhenAsync(TheCasterCasts)
                .Then(TheCastShouldBeRefused)
                .And(TheCancelShouldBe_, CancelPacketType.CancelAutoAttack)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnknownSkillStopsTheAutoAttack()
        {
            await new Spec("A cast id that resolves to no skill is refused and stops the auto attack")
                .Given(TheCastIdResolvesToNoSkill)
                .WhenAsync(TheCasterCasts)
                .Then(TheCastShouldBeRefused)
                .And(TheCancelShouldBe_, CancelPacketType.CancelAutoAttack)
                .ExecuteAsync();
        }

        private static SkillInfo Skill(short castTime) => new(
            SkillVnum: SkillVNum, CastId: (short)CastId, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
            Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0, TargetType: 0,
            Element: 0, MpCost: 0, BCards: Array.Empty<BCardDto>()) { CastTime = castTime };

        private void TheSkillCarries_(BCardEffect effect) => _skillResolver.Setup(r => r.Resolve(It.IsAny<IAliveEntity>(), CastId))
            .Returns(Skill(castTime: 0) with { BCards = [new BCardDto { Type = effect.Type(), SubType = effect.SubType() }] });

        private void TheCastShouldBeAccepted_(bool accepted) => Assert.AreEqual(accepted, _accepted);

        private void TheMonsterIsDead()
        {
            _monster.Hp = 0;
            _monster.IsAlive = false;
        }

        private void TheSkillHasACastTime() =>
            _skillResolver.Setup(r => r.Resolve(It.IsAny<IAliveEntity>(), CastId)).Returns(Skill(castTime: 10));

        private void TheMonsterDiesDuringTheWindUp() =>
            _castDelay.Setup(d => d.WaitAsync(It.IsAny<NodaTime.Duration>()))
                .Callback(TheMonsterIsDead)
                .Returns(Task.CompletedTask);

        private void TheCasterIsStunned() =>
            _buffs.Setup(b => b.HasEffect(It.IsAny<IAliveEntity>(), BCardEffect.SpecialAttackNoAttack)).Returns(true);

        private void TheSkillIsOfType_(byte type) =>
            _skillResolver.Setup(r => r.Resolve(It.IsAny<IAliveEntity>(), CastId)).Returns(Skill(castTime: 0) with { Type = type });

        private void TheCasterCannotUse_(BCardEffect effect) =>
            _buffs.Setup(b => b.HasEffect(It.IsAny<IAliveEntity>(), effect)).Returns(true);

        private void TheSkillIsTheBasicAttack() =>
            _skillResolver.Setup(r => r.Resolve(It.IsAny<IAliveEntity>(), CastId)).Returns(Skill(castTime: 0) with { CastId = 0 });

        private void TheSkillIsASelfBuff() =>
            _skillResolver.Setup(r => r.Resolve(It.IsAny<IAliveEntity>(), CastId)).Returns(Skill(castTime: 0) with { TargetType = SkillReach.SelfSkill });

        private void TheSkillIsAMagicSelfBuff() =>
            _skillResolver.Setup(r => r.Resolve(It.IsAny<IAliveEntity>(), CastId))
                .Returns(Skill(castTime: 0) with { Type = 2, TargetType = SkillReach.SelfSkill });

        private void TheSkillIsAMagicAttackAroundTheCaster() =>
            _skillResolver.Setup(r => r.Resolve(It.IsAny<IAliveEntity>(), CastId))
                .Returns(Skill(castTime: 0) with { Type = 2, TargetType = SkillReach.SelfSkill, HitType = TargetHitType.SingleTargetHitCombo });

        private void TheTargetIsTheCaster() => _target = _caster.Character;

        private void TheTargetIsAnNpc() =>
            _target = World.SpawnNpc(map: _caster.Character.MapInstance);

        private void TheCastIdResolvesToNoSkill() =>
            _skillResolver.Setup(r => r.Resolve(It.IsAny<IAliveEntity>(), CastId)).Returns((SkillInfo?)null);

        private async Task TheCasterCasts() =>
            _accepted = await World.Create<GameObject.Services.BattleService.BattleService>()
                .Hit(_caster.Character, _target, new HitArguments { SkillId = CastId });

        private void TheCastShouldBeRefused() => Assert.IsFalse(_accepted);

        private void NoAutoAttackCancelShouldBeSent() =>
            Assert.IsFalse(_caster.LastPackets.OfType<CancelPacket>().Any(p => p.Type == CancelPacketType.CancelAutoAttack));

        private void TheCannotUseSkillHereLineShouldBeSent() =>
            PacketAssert.AreEqual(_caster.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CannotSkillHere),
                _caster.LastPackets.OfType<SayiPacket>().Single());

        private void NoCancelShouldBeSent() => Assert.IsFalse(_caster.LastPackets.OfType<CancelPacket>().Any());

        private void TheCancelShouldBe_(CancelPacketType type) => ACancelOf_ShouldBeSent(type, CastId);

        private void TheCastShouldBeCancelledByItsSkill() => ACancelOf_ShouldBeSent(CancelPacketType.CancelCast, SkillVNum);

        private void ACancelOf_ShouldBeSent(CancelPacketType type, long target) =>
            PacketAssert.AreEqual(new CancelPacket { Type = type, TargetId = target },
                _caster.LastPackets.OfType<CancelPacket>().Single());
    }
}
