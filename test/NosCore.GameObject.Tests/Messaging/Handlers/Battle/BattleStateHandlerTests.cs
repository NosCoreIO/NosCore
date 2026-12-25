//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.SpeedCalculationService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Battle
{
    [TestClass]
    public class BattleStateHandlerTests
    {
        private TestWorld World;
        private ClientSession _session;
        private PlayerComponentBundle Player => _session.Character;
        private MapInstance _map;
        private Mock<ISpeedCalculationService> _speed;
        private Mock<IBuffService> _buffs;
        private Mock<IMateLoyaltyService> _loyalty;
        private Mate _pet;
        private MonsterComponentBundle _monster;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _map = Player.MapInstance;
            _speed = World.Freeze<Mock<ISpeedCalculationService>>();
            _buffs = World.Freeze<Mock<IBuffService>>();
            _loyalty = World.Freeze<Mock<IMateLoyaltyService>>();
            _pet = TestMates.Pet(Player.CharacterId);
            Player.Mates[_pet.MateTransportId] = _pet;
            await _pet.SpawnAsync(Player, _map, 5, 5, World.Create<PartnerSkillCatalog>());
            _monster = _map.SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 2, MaxHp = 1000, IsHostile = true }, 6, 5, false);
            _session.LastPackets.Clear();
            _map.LastPackets.Clear();
        }

        private MateComponentBundle Pet => _pet.Entity.NotNull();

        [TestMethod]
        public async Task ACharactersSpeedIsRecalculatedAndSentToThem()
        {
            _speed.Setup(s => s.CalculateSpeed(It.IsAny<PlayerComponentBundle>())).Returns(17);

            await World.Create<MovementConditionHandler>().Handle(new MovementConditionChangedEvent(Player));

            Assert.AreEqual(17, Player.Speed);
            var cond = _session.LastPackets.OfType<CondPacket>().Single();
            Assert.AreEqual(17, cond.Speed);
            Assert.IsFalse(cond.NoMove);
            Assert.IsFalse(cond.NoAttack);
        }

        [TestMethod]
        public async Task AHoldingOrSilencingBuffIsCarriedOnTheCondition()
        {
            _buffs.Setup(b => b.HasEffect(Player, BCardEffect.MoveMovementImpossible)).Returns(true);
            _buffs.Setup(b => b.HasEffect(Player, BCardEffect.SpecialAttackNoAttack)).Returns(true);

            await World.Create<MovementConditionHandler>().Handle(new MovementConditionChangedEvent(Player));

            var cond = _session.LastPackets.OfType<CondPacket>().Single();
            Assert.IsTrue(cond.NoMove);
            Assert.IsTrue(cond.NoAttack);
        }

        [TestMethod]
        public async Task AMatesSpeedIsRecalculatedAndSentToItsOwner()
        {
            _speed.Setup(s => s.CalculateSpeed(It.IsAny<INonPlayableEntity>())).Returns(11);

            await World.Create<MovementConditionHandler>().Handle(new MovementConditionChangedEvent(Pet));

            Assert.AreEqual(11, Pet.Speed);
            var cond = _session.LastPackets.OfType<CondPacket>().Single();
            Assert.AreEqual(VisualType.Npc, cond.VisualType);
            Assert.AreEqual(_pet.MateTransportId, cond.VisualId);
            Assert.AreEqual(11, cond.Speed);
            Assert.IsFalse(cond.NoMove);
            Assert.IsFalse(cond.NoAttack);
        }

        [TestMethod]
        public async Task AStunnedMatesOwnerIsToldItCannotMoveOrStrike()
        {
            _buffs.Setup(b => b.HasEffect(Pet, BCardEffect.MoveMovementImpossible)).Returns(true);
            _buffs.Setup(b => b.HasEffect(Pet, BCardEffect.SpecialAttackNoAttack)).Returns(true);

            await World.Create<MovementConditionHandler>().Handle(new MovementConditionChangedEvent(Pet));

            var cond = _session.LastPackets.OfType<CondPacket>().Single();
            Assert.IsTrue(cond.NoMove);
            Assert.IsTrue(cond.NoAttack);
        }

        [TestMethod]
        public async Task AMateLeftInTheMinilandIsRecalculatedWithoutAnyPacket()
        {
            _pet.IsTeamMember = false;

            await World.Create<MovementConditionHandler>().Handle(new MovementConditionChangedEvent(Pet));

            Assert.IsFalse(_session.LastPackets.OfType<CondPacket>().Any());
        }

        [TestMethod]
        public async Task AMonstersSpeedIsRecalculatedWithoutAnyPacket()
        {
            _speed.Setup(s => s.CalculateSpeed(It.IsAny<INonPlayableEntity>())).Returns(3);

            await World.Create<MovementConditionHandler>().Handle(new MovementConditionChangedEvent(_monster));

            Assert.AreEqual(3, _monster.Speed);
            Assert.IsFalse(_map.LastPackets.OfType<CondPacket>().Any());
            Assert.IsFalse(_session.LastPackets.OfType<CondPacket>().Any());
        }

        [TestMethod]
        public async Task AKnockedOutMateLosesLoyaltyToItsOwner()
        {
            await World.Create<MateLoyaltyHandler>().Handle(new EntityDiedEvent(Pet, _monster));

            _loyalty.Verify(l => l.KnockedOutAsync(Player, _pet), Times.Once);
        }

        [TestMethod]
        public async Task OnlyMatesHaveLoyalty()
        {
            var handler = World.Create<MateLoyaltyHandler>();

            await handler.Handle(new EntityDiedEvent(_monster, Pet));
            await handler.Handle(new EntityDiedEvent(Player, _monster));

            _loyalty.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task AWornFairysNewLookIsShownToTheMap()
        {
            WearFairy();

            await new FairyLookHandler().Handle(new FairyLookChangedEvent(Player));

            Assert.AreEqual(12, _map.LastPackets.OfType<PairyPacket>().Single().Morph);
        }

        [TestMethod]
        public async Task WithoutAFairyNothingIsShown()
        {
            await new FairyLookHandler().Handle(new FairyLookChangedEvent(Player));
            await new FairyLookHandler().Handle(new FairyLookChangedEvent(_monster));

            Assert.IsFalse(_map.LastPackets.OfType<PairyPacket>().Any());
        }

        [TestMethod]
        [DataRow(BCardEffect.FearSkillAttackRangedIncreased, (short)2, true)]
        [DataRow(BCardEffect.FearSkillAttackRangedDecreased, (short)-2, true)]
        [DataRow(BCardEffect.FearSkillTimesUsed, (short)0, false)]
        public async Task APlayersClientIsToldHowMuchFurtherItsAttacksReach(BCardEffect effect, short cells, bool active)
        {
            _buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(
            [
                new BuffInstance(74, BuffType.Good, null, World.Clock.GetCurrentInstant(), Instant.MaxValue,
                    [new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = 2 }]),
            ]);

            await World.Create<AttackRangeHandler>().Handle(new AttackRangeChangedEvent(Player));

            PacketAssert.AreEqual(new BfdPacket { RangeBonus = cells, IsActive = active }, _session.LastPackets.OfType<BfdPacket>().Single());
        }

        private void WearFairy()
        {
            var fairy = new WearableInstance(new Item
            {
                VNum = 274,
                Type = NoscorePocketType.Equipment,
                ItemType = ItemType.Jewelery,
                EquipmentSlot = EquipmentType.Fairy,
                Element = ElementType.Fire,
                ElementRate = 20,
                Morph = 12,
            }, new Mock<ILogger<WearableInstance>>().Object, World.LogLanguageLocalizer);
            Player.Hold(fairy, NoscorePocketType.Wear, (short)EquipmentType.Fairy);
        }
    }
}
