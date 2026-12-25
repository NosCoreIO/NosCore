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
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class CastInterruptionTests
    {
        private const long CastId = 4;
        private const short SkillVNum = 260;
        private const byte Melee = 0;
        private const byte Magic = 2;

        private TestWorld World;
        private ClientSession _caster;
        private MonsterComponentBundle _monster;
        private Mock<ISkillResolver> _skillResolver;
        private Mock<IHitQueue> _hitQueue;
        private Mock<IRandomProvider> _random;
        private Mock<ITargetResolver> _targetResolver;
        private Mock<ICastDelayService> _castDelay;
        private Mock<IEquipmentStatsService> _equipment;
        private GameObject.Services.BattleService.BattleService _battle;
        private byte _castType = Magic;
        private byte _blowType = Melee;
        private int _blowDamage = 30;
        private bool _accepted;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _caster = await World.CreateSessionAsync();
            _caster.Character.MapInstance = World.GetBaseMap(TestWorld.TestMapId);
            _monster = World.SpawnMonster(map: _caster.Character.MapInstance);
            _skillResolver = World.Freeze<Mock<ISkillResolver>>();
            _hitQueue = World.Freeze<Mock<IHitQueue>>();
            _random = World.Random;
            _targetResolver = World.Freeze<Mock<ITargetResolver>>();
            _targetResolver.Setup(r => r.Resolve(It.IsAny<PlayerComponentBundle>(), It.IsAny<IAliveEntity>(), It.IsAny<SkillInfo>()))
                .Returns(new IAliveEntity[] { _monster });
            _targetResolver.Setup(r => r.Resolve(It.IsAny<MonsterComponentBundle>(), It.IsAny<IAliveEntity>(), It.IsAny<SkillInfo>()))
                .Returns(new IAliveEntity[] { _caster.Character });
            _castDelay = World.Freeze<Mock<ICastDelayService>>();
            _castDelay.Setup(d => d.WaitAsync(It.IsAny<NodaTime.Duration>())).Returns(Task.CompletedTask);
            _equipment = World.Freeze<Mock<IEquipmentStatsService>>();
            _equipment.Setup(s => s.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            _battle = World.Create<GameObject.Services.BattleService.BattleService>();
        }

        [TestMethod]
        public async Task AMeleeBlowBreaksAMagicWindUp()
        {
            await new Spec("A monster's melee blow that does damage during a magic wind-up ends the cast with the client's interrupted line")
                .Given(AMonsterHitsTheCasterDuringTheWindUp)
                .WhenAsync(TheCasterCasts)
                .Then(TheCastShouldBeRefused)
                .And(TheInterruptedLineShouldBeSent)
                .And(TheCastShouldBeCancelledByItsSkill)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMeleeWindUpIsNotBroken()
        {
            await new Spec("A melee skill's wind-up goes on through a monster's blow")
                .Given(TheCastIsOfType_, Melee)
                .And(AMonsterHitsTheCasterDuringTheWindUp)
                .WhenAsync(TheCasterCasts)
                .Then(TheCastShouldGoAhead)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMagicBlowDoesNotBreakAWindUp()
        {
            await new Spec("A monster's magic blow does not break a magic wind-up")
                .Given(TheBlowIsOfType_, Magic)
                .And(AMonsterHitsTheCasterDuringTheWindUp)
                .WhenAsync(TheCasterCasts)
                .Then(TheCastShouldGoAhead)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABlowWithoutDamageDoesNotBreakAWindUp()
        {
            await new Spec("A blow that does no damage does not break a magic wind-up")
                .Given(TheBlowDoesNoDamage)
                .And(AMonsterHitsTheCasterDuringTheWindUp)
                .WhenAsync(TheCasterCasts)
                .Then(TheCastShouldGoAhead)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedRollDoesNotBreakAWindUp()
        {
            await new Spec("A damaging melee blow breaks a magic wind-up only one time in four")
                .Given(TheInterruptRollFails)
                .And(AMonsterHitsTheCasterDuringTheWindUp)
                .WhenAsync(TheCasterCasts)
                .Then(TheCastShouldGoAhead)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheUndisturbedShellKeepsAWindUpGoing()
        {
            await new Spec("A weapon shell that leaves casting undisturbed keeps a magic wind-up going through a monster's melee blow")
                .Given(TheCasterWearsTheUndisturbedShell)
                .And(AMonsterHitsTheCasterDuringTheWindUp)
                .WhenAsync(TheCasterCasts)
                .Then(TheCastShouldGoAhead)
                .ExecuteAsync();
        }

        private void TheCasterWearsTheUndisturbedShell() =>
            _equipment.Setup(s => s.Resolve(It.Is<IAliveEntity>(e => e is PlayerComponentBundle)))
                .Returns(EquipmentStats.None with { UninterruptedCasting = true });

        private static SkillInfo Skill(byte type, short castTime) => new(
            SkillVnum: SkillVNum, CastId: (short)CastId, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
            Type: type, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0, TargetType: 0,
            Element: 0, MpCost: 0, BCards: Array.Empty<BCardDto>()) { CastTime = castTime };

        private void TheCastIsOfType_(byte type) => _castType = type;

        private void TheBlowIsOfType_(byte type) => _blowType = type;

        private void TheBlowDoesNoDamage() => _blowDamage = 0;

        private void TheInterruptRollFails() =>
            _random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns(99);

        private void AMonsterHitsTheCasterDuringTheWindUp()
        {
            _skillResolver.Setup(r => r.Resolve(It.IsAny<PlayerComponentBundle>(), CastId)).Returns(Skill(_castType, castTime: 10));
            _skillResolver.Setup(r => r.Resolve(It.IsAny<MonsterComponentBundle>(), 0)).Returns(Skill(_blowType, castTime: 0) with { CastId = 0 });
            _hitQueue.Setup(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Target is PlayerComponentBundle)))
                .ReturnsAsync(new HitOutcome(HitStatus.Landed, _blowDamage, SuPacketHitMode.SuccessAttack, false));
            _hitQueue.Setup(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Target is MonsterComponentBundle)))
                .ReturnsAsync(new HitOutcome(HitStatus.Landed, 10, SuPacketHitMode.SuccessAttack, false));
            _castDelay.Setup(d => d.WaitAsync(It.IsAny<NodaTime.Duration>()))
                .Returns(async () => await _battle.Hit(_monster, _caster.Character, new HitArguments { SkillId = 0 }));
        }

        private async Task TheCasterCasts() =>
            _accepted = await _battle.Hit(_caster.Character, _monster, new HitArguments { SkillId = CastId });

        private void TheCastShouldBeRefused() => Assert.IsFalse(_accepted);

        private void TheCastShouldGoAhead() => Assert.IsTrue(_accepted);

        private void TheInterruptedLineShouldBeSent() =>
            PacketAssert.AreEqual(_caster.Character.GenerateSayi(SayColorType.Red, Game18NConstString.SkillInterrupted),
                _caster.LastPackets.OfType<SayiPacket>().Single());

        private void TheCastShouldBeCancelledByItsSkill() =>
            PacketAssert.AreEqual(new CancelPacket { Type = CancelPacketType.CancelCast, TargetId = SkillVNum },
                _caster.LastPackets.OfType<CancelPacket>().Single());
    }
}
