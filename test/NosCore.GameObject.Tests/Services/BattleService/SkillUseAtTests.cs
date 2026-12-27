//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Services.MovementService;
using Moq;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class SkillUseAtTests
    {
        private TestWorld World;
        private NosCore.GameObject.Services.BattleService.SkillUseService _skills;
        private ClientSession _session;
        private Mock<IBattleService> _battleService;
        private readonly Mock<IEquipmentStatsService> _gear = new();
        private CharacterSkill _skill;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(1);
            _session.Character.PositionX = 0;
            _session.Character.PositionY = 0;
            _gear.Setup(g => g.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            _battleService = new Mock<IBattleService>();
            _battleService.Setup(b => b.HitArea(It.IsAny<IAliveEntity>(), It.IsAny<short>(), It.IsAny<short>(), It.IsAny<HitArguments>()))
                .ReturnsAsync(true);
            _skills = new NosCore.GameObject.Services.BattleService.SkillUseService(
                NullLogger<NosCore.GameObject.Services.BattleService.SkillUseService>.Instance,
                World.LogLanguageLocalizer,
                _battleService.Object,
                World.SessionRegistry,
                new SkillCastService(World.InventoryService, World.Clock, Effects.Lasting(_gear.Object), Effects.Held(World.Create<BuffService>(), _gear.Object), World.Create<BuffService>(), new Mock<NosCore.GameObject.Services.BattleService.IRandomProvider>().Object, Mock.Of<NosCore.GameObject.Services.BattleService.INpcCombatCatalog>(c => c.GetSkillBCards(It.IsAny<short>()) == System.Array.Empty<NosCore.Data.StaticEntities.BCardDto>()),
                    World.Create<NosCore.GameObject.Services.SpecialistGaugeService.ISpecialistGaugeService>(), new Mock<NosCore.GameObject.Services.ExtraVitalsService.IExtraVitalsService>().Object, Effects.Terms(World.Create<BuffService>(), _gear.Object)),
                World.DistanceCalculator,
                World.Create<WalkService>(),
                World.Create<NosCore.GameObject.Services.RainbowBattleService.RainbowBattleFieldService>(),
                World.Create<NosCore.GameObject.Services.FishingService.IFishingService>(),
                Effects.Terms(World.Create<BuffService>(), _gear.Object));
        }

        [TestMethod]
        public async Task ACastWithinRangeHitsTheCellAndCostsManaAndCooldown()
        {
            await new Spec("A ground skill cast within its range goes to the battle service at that cell and spends its mana and cooldown")
                .Given(TheCharacterKnowsAGroundSkillOfRange_MpCost_Cooldown_, (byte)5, (short)20, (short)50)
                .And(TheCharacterHas_Mp, 50)
                .WhenAsync(CastingAt_, (short)4)
                .Then(TheAreaShouldBeHitAt_, (short)4)
                .And(TheCharacterShouldHave_Mp, 30)
                .And(TheSkillShouldBeOnCooldown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACellOneBeyondTheSkillsRangeIsStillInReach()
        {
            await new Spec("A cell at exactly the skill's range plus one cell is still accepted")
                .Given(TheCharacterKnowsAGroundSkillOfRange_MpCost_Cooldown_, (byte)5, (short)20, (short)50)
                .And(TheCharacterHas_Mp, 50)
                .WhenAsync(CastingAt_, (short)6)
                .Then(TheAreaShouldBeHitAt_, (short)6)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACellBeyondTheSkillsRangeIsRefused()
        {
            await new Spec("A cell further than the skill's range plus one cell is cancelled and costs nothing")
                .Given(TheCharacterKnowsAGroundSkillOfRange_MpCost_Cooldown_, (byte)5, (short)20, (short)50)
                .And(TheCharacterHas_Mp, 50)
                .WhenAsync(CastingAt_, (short)7)
                .Then(TheAutoAttackShouldBeStopped)
                .And(TheAreaShouldNotBeHit)
                .And(TheCharacterShouldHave_Mp, 50)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillOnCooldownIsRefused()
        {
            await new Spec("A ground skill still on cooldown is cancelled")
                .Given(TheCharacterKnowsAGroundSkillOfRange_MpCost_Cooldown_, (byte)5, (short)20, (short)50)
                .And(TheCharacterHas_Mp, 50)
                .And(TheSkillWasJustUsed)
                .WhenAsync(CastingAt_, (short)4)
                .Then(TheCastShouldBeCancelled)
                .And(TheAreaShouldNotBeHit)
                .And(TheCharacterShouldHave_Mp, 50)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NotEnoughManaIsRefusedWithTheClientsMessage()
        {
            await new Spec("A ground skill the character cannot pay for is cancelled with the not-enough-MP message")
                .Given(TheCharacterKnowsAGroundSkillOfRange_MpCost_Cooldown_, (byte)5, (short)80, (short)50)
                .And(TheCharacterHas_Mp, 50)
                .WhenAsync(CastingAt_, (short)4)
                .Then(TheCastShouldBeCancelledByItsSkill)
                .And(TheNotEnoughMpMessageShouldBeSent)
                .And(TheAreaShouldNotBeHit)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnknownSkillIsRefused()
        {
            await new Spec("A cast id the character has not learned is cancelled")
                .Given(TheCharacterKnowsNoSkill)
                .WhenAsync(CastingAt_, (short)4)
                .Then(TheAutoAttackShouldBeStopped)
                .And(TheAreaShouldNotBeHit)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACastTheBattleServiceRefusesCostsNothing()
        {
            await new Spec("A cast the battle service refuses spends neither mana nor cooldown")
                .Given(TheCharacterKnowsAGroundSkillOfRange_MpCost_Cooldown_, (byte)5, (short)20, (short)50)
                .And(TheCharacterHas_Mp, 50)
                .And(TheBattleServiceRefuses)
                .WhenAsync(CastingAt_, (short)4)
                .Then(TheCharacterShouldHave_Mp, 50)
                .And(TheSkillShouldNotBeOnCooldown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AVehicledCharacterCannotCast()
        {
            await new Spec("A character on a vehicle is cancelled")
                .Given(TheCharacterKnowsAGroundSkillOfRange_MpCost_Cooldown_, (byte)5, (short)20, (short)50)
                .And(TheCharacterIsVehicled)
                .WhenAsync(CastingAt_, (short)4)
                .Then(TheCastShouldBeCancelled)
                .And(TheAreaShouldNotBeHit)
                .ExecuteAsync();
        }

        private void TheCharacterKnowsAGroundSkillOfRange_MpCost_Cooldown_(byte range, short mpCost, short cooldown)
        {
            _skill = new CharacterSkill
            {
                Skill = new SkillDto { SkillVNum = 260, CastId = 3, Range = range, MpCost = mpCost, Cooldown = cooldown, HitType = 4, SkillType = 1 },
            };
            _session.Character.Skills = new ConcurrentDictionary<short, CharacterSkill> { [1] = _skill };
        }

        private void TheCharacterKnowsNoSkill()
        {
            _session.Character.Skills = new ConcurrentDictionary<short, CharacterSkill>();
        }

        private void TheCharacterHas_Mp(int mp) => _session.Character.Mp = mp;

        private void TheSkillWasJustUsed() => _skill.LastUse = World.Clock.GetCurrentInstant();

        private void TheCharacterIsVehicled() => _session.Character.Mount();

        private void TheBattleServiceRefuses() =>
            _battleService.Setup(b => b.HitArea(It.IsAny<IAliveEntity>(), It.IsAny<short>(), It.IsAny<short>(), It.IsAny<HitArguments>()))
                .ReturnsAsync(false);

        private Task CastingAt_(short x) =>
            _skills.UseAtAsync(_session, new UseAoeSkillPacket { CastId = 3, MapX = x, MapY = 0 });

        private void TheAreaShouldBeHitAt_(short x)
        {
            var character = _session.Character;
            _battleService.Verify(b => b.HitArea(character, x, 0, It.Is<HitArguments>(a => a.SkillId == 3)), Times.Once);
        }

        private void TheAreaShouldNotBeHit() =>
            _battleService.Verify(b => b.HitArea(It.IsAny<IAliveEntity>(), It.IsAny<short>(), It.IsAny<short>(), It.IsAny<HitArguments>()), Times.Never);

        private void TheCastShouldBeCancelled() =>
            PacketAssert.AreEqual(new CancelPacket { Type = CancelPacketType.CancelCast, TargetId = 3 },
                _session.LastPackets.OfType<CancelPacket>().Single());

        private void TheCastShouldBeCancelledByItsSkill() =>
            PacketAssert.AreEqual(new CancelPacket { Type = CancelPacketType.CancelCast, TargetId = 260 },
                _session.LastPackets.OfType<CancelPacket>().Single());

        private void TheAutoAttackShouldBeStopped() =>
            PacketAssert.AreEqual(new CancelPacket { Type = CancelPacketType.CancelAutoAttack, TargetId = 3 },
                _session.LastPackets.OfType<CancelPacket>().Single());

        private void TheNotEnoughMpMessageShouldBeSent() =>
            Assert.IsTrue(_session.LastPackets.OfType<SayiPacket>().Any(p => p.Message == Game18NConstString.NotEnoughMpForSpell));

        private void TheCharacterShouldHave_Mp(int mp) => Assert.AreEqual(mp, _session.Character.Mp);

        private void TheSkillShouldBeOnCooldown() => Assert.AreEqual(World.Clock.GetCurrentInstant(), _skill.LastUse);

        private void TheSkillShouldNotBeOnCooldown() => Assert.IsNull(_skill.LastUse);
    }
}
