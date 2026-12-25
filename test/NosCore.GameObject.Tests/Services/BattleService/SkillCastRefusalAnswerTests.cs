//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // Reagents and ammunition are checked and spent by SkillCastService (SkillReagentTests,
    // SkillAmmunitionTests); these check how both cast handlers act on its answer.
    [TestClass]
    public class SkillCastRefusalAnswerTests
    {
        private const short Bandage = 2087;
        private const short CastId = 16;
        private const int MpCost = 15;

        private TestWorld World;
        private ClientSession _session;
        private ClientSession _ally;
        private Mock<IBattleService> _battleService;
        private Mock<ISkillCastService> _skillCast;
        private CharacterSkill _skill;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _ally = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(1);
            _ally.Character.MapInstance = World.GetBaseMap(1);
            _battleService = World.Freeze<Mock<IBattleService>>();
            _battleService.Setup(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()))
                .ReturnsAsync(true);
            _battleService.Setup(b => b.HitArea(It.IsAny<IAliveEntity>(), It.IsAny<short>(), It.IsAny<short>(), It.IsAny<HitArguments>()))
                .ReturnsAsync(true);
            _skill = new CharacterSkill
            {
                Skill = new SkillDto { SkillVNum = 238, CastId = CastId, Range = 3, MpCost = MpCost, SkillType = 1, ItemVNum = Bandage },
            };
            _skillCast = World.Freeze<Mock<ISkillCastService>>();
            _skillCast.Setup(s => s.FindLearned(It.IsAny<PlayerComponentBundle>(), CastId)).Returns(_skill);
            TheCastIs_(SkillCastRefusal.None);
        }

        [TestMethod]
        public async Task ATargetedCastMissingItsReagentIsRefusedWithTheClientsMessage()
        {
            await new Spec("A skill cast on a player that lacks its reagent is cancelled with the missing-item message and costs nothing")
                .Given(TheCastIs_, SkillCastRefusal.MissingItem)
                .WhenAsync(CastingOnTheAlly)
                .Then(TheMissingItemMessageShouldNameTheBandage)
                .And(TheCastShouldBeCancelledByItsSkill)
                .And(TheBattleServiceShouldBeAsked_Times, 0)
                .And(NothingShouldBeSpent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATargetedCastWithoutAmmunitionIsRefusedWithTheClientsMessage()
        {
            await new Spec("A shot with no ammunition is cancelled with the no-ammo message")
                .Given(TheCastIs_, SkillCastRefusal.NoAmmo)
                .WhenAsync(CastingOnTheAlly)
                .Then(TheNoAmmoMessageShouldBeSent)
                .And(TheCastShouldBeCancelledByItsSkill)
                .And(TheBattleServiceShouldBeAsked_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAcceptedTargetedCastIsSpent()
        {
            await new Spec("A skill cast on a player the battle service accepts is spent once")
                .WhenAsync(CastingOnTheAlly)
                .Then(TheBattleServiceShouldBeAsked_Times, 1)
                .And(TheCastShouldBeSpent)
                .And(NoMissingItemMessageShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACastTheBattleServiceRefusesIsNotSpent()
        {
            await new Spec("A skill cast the battle service refuses keeps its mana, reagent and ammunition")
                .Given(TheBattleServiceRefuses)
                .WhenAsync(CastingOnTheAlly)
                .Then(NothingShouldBeSpent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGroundCastMissingItsReagentIsRefusedWithTheClientsMessage()
        {
            await new Spec("A skill cast at a cell that lacks its reagent is cancelled with the missing-item message")
                .Given(TheCastIs_, SkillCastRefusal.MissingItem)
                .WhenAsync(CastingAtACell)
                .Then(TheMissingItemMessageShouldNameTheBandage)
                .And(TheCastShouldBeCancelledByItsSkill)
                .And(TheAreaShouldNotBeHit)
                .And(NothingShouldBeSpent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGroundCastWithoutAmmunitionIsRefusedWithTheClientsMessage()
        {
            await new Spec("A shot at a cell with no ammunition is cancelled with the no-ammo message")
                .Given(TheCastIs_, SkillCastRefusal.NoAmmo)
                .WhenAsync(CastingAtACell)
                .Then(TheNoAmmoMessageShouldBeSent)
                .And(TheCastShouldBeCancelledByItsSkill)
                .And(TheAreaShouldNotBeHit)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAcceptedGroundCastIsSpent()
        {
            await new Spec("A skill cast at a cell the battle service accepts is spent once")
                .WhenAsync(CastingAtACell)
                .Then(TheCastShouldBeSpent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATargetedCastOnAMountIsCancelled()
        {
            await new Spec("A skill cast on a player from a mount is cancelled and costs nothing")
                .Given(Riding)
                .WhenAsync(CastingOnTheAlly)
                .Then(TheCastShouldBeCancelled)
                .And(TheBattleServiceShouldBeAsked_Times, 0)
                .And(NothingShouldBeSpent)
                .ExecuteAsync();
        }

        private void Riding() => _session.Character.Mount();

        private void TheCastIs_(SkillCastRefusal refusal)
        {
            var mpCost = MpCost;
            _skillCast.Setup(s => s.Check(It.IsAny<PlayerComponentBundle>(), _skill, out mpCost)).Returns(refusal);
        }

        private void TheBattleServiceRefuses() =>
            _battleService.Setup(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()))
                .ReturnsAsync(false);

        private Task CastingOnTheAlly() =>
            World.Create<NosCore.GameObject.Services.BattleService.SkillUseService>().UseAsync(_session, new UseSkillPacket
            {
                CastId = CastId,
                TargetVisualType = VisualType.Player,
                TargetId = _ally.Character.VisualId,
            });

        private Task CastingAtACell() =>
            World.Create<NosCore.GameObject.Services.BattleService.SkillUseService>().UseAtAsync(_session, new UseAoeSkillPacket
            {
                CastId = CastId,
                MapX = (short)(_session.Character.PositionX + 1),
                MapY = _session.Character.PositionY,
            });

        private void TheMissingItemMessageShouldNameTheBandage() =>
            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = _session.Character.VisualId,
                Type = SayColorType.Yellow,
                Message = Game18NConstString.MissingItemForSkill,
                ArgumentType = 2,
                Game18NArguments = { Bandage.ToString() },
            }, _session.LastPackets.OfType<SayiPacket>().Single());

        private void NoMissingItemMessageShouldBeSent() =>
            Assert.IsFalse(_session.LastPackets.OfType<SayiPacket>().Any(p => p.Message == Game18NConstString.MissingItemForSkill));

        private void TheNoAmmoMessageShouldBeSent() =>
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.NoAmmo },
                _session.LastPackets.OfType<MsgiPacket>().Single());

        private void TheCastShouldBeCancelledByItsSkill() => ACancelOf_ShouldBeSent(_skill.Skill.SkillVNum);

        private void TheCastShouldBeCancelled() => ACancelOf_ShouldBeSent(CastId);

        private void ACancelOf_ShouldBeSent(long target) =>
            PacketAssert.AreEqual(new CancelPacket { Type = CancelPacketType.CancelCast, TargetId = target },
                _session.LastPackets.OfType<CancelPacket>().Single());

        private void TheBattleServiceShouldBeAsked_Times(int times) =>
            _battleService.Verify(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()),
                Times.Exactly(times));

        private void TheAreaShouldNotBeHit() =>
            _battleService.Verify(b => b.HitArea(It.IsAny<IAliveEntity>(), It.IsAny<short>(), It.IsAny<short>(), It.IsAny<HitArguments>()), Times.Never);

        private void TheCastShouldBeSpent() =>
            _skillCast.Verify(s => s.SpendAsync(It.IsAny<PlayerComponentBundle>(), _skill, MpCost, It.IsAny<Duration?>()), Times.Once);

        private void NothingShouldBeSpent() =>
            _skillCast.Verify(s => s.SpendAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<CharacterSkill>(), It.IsAny<int>(), It.IsAny<Duration?>()), Times.Never);
    }
}
