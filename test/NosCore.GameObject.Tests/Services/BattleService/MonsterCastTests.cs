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
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class MonsterCastTests
    {
        private const long CastId = 4;
        private const short SkillVNum = 1223;
        private const byte OnItself = 1;

        private TestWorld World;
        private ClientSession _player;
        private MonsterComponentBundle _monster;
        private Mock<ISkillResolver> _skillResolver;
        private Mock<ICastDelayService> _castDelay;
        private GameObject.Services.BattleService.BattleService _battle;
        private Mock<IHitQueue> _hits;
        private Mock<ITargetResolver> _targets;
        private readonly List<Duration> _waits = [];

        private MapInstance Map => _player.Character.MapInstance;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _player = await World.CreateSessionAsync();
            _player.Character.MapInstance = World.GetBaseMap(TestWorld.TestMapId);
            _monster = World.SpawnMonster(map: _player.Character.MapInstance);
            _skillResolver = World.Freeze<Mock<ISkillResolver>>();
            _hits = World.Freeze<Mock<IHitQueue>>();
            _hits.Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>()))
                .ReturnsAsync(new HitOutcome(HitStatus.Landed, 10, SuPacketHitMode.SuccessAttack, false));
            _targets = World.Freeze<Mock<ITargetResolver>>();
            var targets = _targets;
            targets.Setup(r => r.Resolve(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<SkillInfo>()))
                .Returns((IAliveEntity _, IAliveEntity target, SkillInfo _) => new[] { target });
            targets.Setup(r => r.ResolveArea(It.IsAny<IAliveEntity>(), It.IsAny<MapInstance>(),
                It.IsAny<short>(), It.IsAny<short>(), It.IsAny<SkillInfo>())).Returns(Array.Empty<IAliveEntity>());
            _castDelay = World.Freeze<Mock<ICastDelayService>>();
            _castDelay.Setup(d => d.WaitAsync(It.IsAny<Duration>())).Callback<Duration>(_waits.Add).Returns(Task.CompletedTask);
            _battle = World.Create<GameObject.Services.BattleService.BattleService>();
        }

        [TestMethod]
        [DataRow(10, 1800)]
        [DataRow(15, 2800)]
        [DataRow(45, 8800)]
        public async Task AMonsterWindsUpOneFifthOfASecondLessThanItsCastTimeInFifths(int castTime, int milliseconds)
        {
            Resolves(Skill((short)castTime));

            await _battle.Hit(_monster, _player.Character, new HitArguments { SkillId = CastId });

            Assert.AreEqual(Duration.FromMilliseconds(milliseconds), _waits.Single());
        }

        [TestMethod]
        public async Task ASkillOfCastTimeOneLandsAtOnce()
        {
            Resolves(Skill(1));

            await _battle.Hit(_monster, _player.Character, new HitArguments { SkillId = CastId });

            Assert.IsEmpty(_waits);
        }

        [TestMethod]
        public async Task APlayerWindsUpOneTenthOfASecondLessThanItsCastTimeInTenths()
        {
            Resolves(Skill(10));

            await _battle.Hit(_player.Character, _monster, new HitArguments { SkillId = CastId });

            Assert.AreEqual(Duration.FromMilliseconds(900), _waits.Single());
        }

        [TestMethod]
        public async Task ABlowShowsWhatTheCastersCardsLeaveOfTheCooldown()
        {
            World.Freeze<Mock<ISkillCastService>>()
                .Setup(s => s.Cooldown(It.IsAny<PlayerComponentBundle>(), It.IsAny<short>(), 20, It.IsAny<byte>(), CastId))
                .Returns(Duration.FromMilliseconds(1600));
            Resolves(Skill(0) with { Cooldown = 20 });
            Map.LastPackets.Clear();

            await World.Create<GameObject.Services.BattleService.BattleService>()
                .Hit(_player.Character, _monster, new HitArguments { SkillId = CastId });

            Assert.AreEqual((short)16, Map.LastPackets.OfType<SuPacket>().Single().SkillCooldown);
        }

        [TestMethod]
        public async Task ASkillAMonsterCastsOnItselfIsAimedAtItsTargetButStrikesOnlyAroundTheMonster()
        {
            Resolves(Skill(10) with { TargetType = OnItself, HitType = TargetHitType.SingleTargetHitCombo, TargetRange = 4, CastAnimation = 14, CastEffect = 4424 });
            Map.LastPackets.Clear();

            await _battle.Hit(_monster, _player.Character, new HitArguments { SkillId = CastId });

            PacketAssert.AreEqual(new CtPacket
            {
                VisualType = VisualType.Monster, VisualId = _monster.VisualId, TargetVisualType = VisualType.Player,
                TargetId = _player.Character.VisualId, CastAnimationId = 14, CastEffect = 4424, SkillId = SkillVNum
            }, Map.LastPackets.OfType<CtPacket>().Single());
            var shown = Map.LastPackets.OfType<SuPacket>().Single();
            Assert.AreEqual((VisualType.Monster, _monster.VisualId), (shown.TargetVisualType, shown.TargetId));
            Assert.AreEqual(SuPacketHitMode.NoDamageFail, shown.HitMode);
            _hits.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Never);
        }

        [TestMethod]
        public async Task ASkillAMonsterCastsOnItselfStrikesWhoeverStandsInItsArea()
        {
            Resolves(Skill(10) with { TargetType = OnItself, HitType = TargetHitType.SingleTargetHitCombo, TargetRange = 4 });
            _targets.Setup(r => r.ResolveArea(_monster, Map, _monster.PositionX, _monster.PositionY, It.Is<SkillInfo>(s => s.TargetRange == 4)))
                .Returns(new IAliveEntity[] { _player.Character });

            await _battle.Hit(_monster, _player.Character, new HitArguments { SkillId = CastId });

            _hits.Verify(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Target is PlayerComponentBundle)), Times.Once);
        }

        [TestMethod]
        public async Task ASupportSkillAMonsterCastsOnItselfStrikesNobodyInItsArea()
        {
            Resolves(Skill(0) with { TargetType = OnItself, TargetRange = 20, Kind = SkillKind.Support });
            _targets.Setup(r => r.ResolveArea(It.IsAny<IAliveEntity>(), It.IsAny<MapInstance>(), It.IsAny<short>(), It.IsAny<short>(), It.IsAny<SkillInfo>()))
                .Returns(new IAliveEntity[] { _player.Character });

            await _battle.Hit(_monster, _player.Character, new HitArguments { SkillId = CastId });

            Assert.AreEqual(_monster.VisualId, Map.LastPackets.OfType<SuPacket>().Single().TargetId);
            _hits.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Never);
        }

        [TestMethod]
        public async Task ASkillAMonsterCastsOnItselfWithoutAnAreaStrikesNobody()
        {
            Resolves(Skill(42) with { TargetType = OnItself });
            _targets.Setup(r => r.ResolveArea(It.IsAny<IAliveEntity>(), It.IsAny<MapInstance>(), It.IsAny<short>(), It.IsAny<short>(), It.IsAny<SkillInfo>()))
                .Returns(new IAliveEntity[] { _player.Character });

            await _battle.Hit(_monster, _player.Character, new HitArguments { SkillId = CastId });

            Assert.AreEqual(_monster.VisualId, Map.LastPackets.OfType<SuPacket>().Single().TargetId);
            _hits.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Never);
        }

        [TestMethod]
        public async Task AStrikeOnTheFarLandsAsFarAsItIsCast()
        {
            var far = new BCardDto
            {
                Type = BCardEffect.BossMonstersSkillInflictDamageAfter.Type(),
                SubType = BCardEffect.BossMonstersSkillInflictDamageAfter.SubType(),
                FirstData = 7,
                SecondData = 70,
            };
            Resolves(Skill(10) with { TargetType = OnItself, HitType = TargetHitType.SingleTargetHitCombo, Range = 25, BCards = [far] });
            _targets.Setup(r => r.ResolveArea(_monster, Map, _monster.PositionX, _monster.PositionY, It.Is<SkillInfo>(s => s.TargetRange == 25)))
                .Returns(new IAliveEntity[] { _player.Character });

            await _battle.Hit(_monster, _player.Character, new HitArguments { SkillId = CastId });

            _hits.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Once);
        }

        [TestMethod]
        public async Task ASkillWithSoundsPlaysOneAsItsCastBeginsAndOneAsItsBlowLands()
        {
            Resolves(Skill(10));
            var monster = _monster;
            monster.SkillSounds = new Dictionary<short, SkillSounds> { [SkillVNum] = new(1719, 1720) };
            Map.LastPackets.Clear();

            await _battle.Hit(_monster, _player.Character, new HitArguments { SkillId = CastId });

            var heard = Map.LastPackets.Where(p => p is GuriPacket or CtPacket or SuPacket).ToList();
            PacketAssert.AreEqual(Sound(1719), heard[0]);
            Assert.IsInstanceOfType<CtPacket>(heard[1]);
            PacketAssert.AreEqual(Sound(1720), heard[2]);
            Assert.IsInstanceOfType<SuPacket>(heard[3]);
        }

        [TestMethod]
        public async Task ASkillWithoutSoundsPlaysNone()
        {
            Resolves(Skill(10));
            var monster = _monster;
            monster.SkillSounds = new Dictionary<short, SkillSounds> { [1224] = new(1722, 1723) };
            Map.LastPackets.Clear();

            await _battle.Hit(_monster, _player.Character, new HitArguments { SkillId = CastId });

            Assert.IsFalse(Map.LastPackets.OfType<GuriPacket>().Any());
        }

        private GuriPacket Sound(uint sound) => new()
        {
            Type = GuriPacketType.AfterSumming, Argument = (uint)VisualType.Monster, EntityId = _monster.VisualId, Value = sound, SecondValue = 0
        };

        private void Resolves(SkillInfo skill) =>
            _skillResolver.Setup(r => r.Resolve(It.IsAny<IAliveEntity>(), CastId)).Returns(skill);

        private static SkillInfo Skill(short castTime) => new(
            SkillVnum: SkillVNum, CastId: (short)CastId, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
            Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0, TargetType: 0,
            Element: 0, MpCost: 0, BCards: Array.Empty<BCardDto>()) { CastTime = castTime };
    }
}
