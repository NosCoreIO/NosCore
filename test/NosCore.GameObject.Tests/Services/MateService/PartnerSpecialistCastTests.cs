//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using Item = NosCore.GameObject.Services.ItemGenerationService.Item.Item;

namespace NosCore.GameObject.Tests.Services.MateService
{
    [TestClass]
    public class PartnerSpecialistCastTests
    {
        private TestWorld World;
        private const short PartnerSpecialist = 900;
        private const byte SkillSet = 9;
        private const short AttackSkill = 1315;
        private const short CostlySkill = 1316;
        private const short SkillOnItself = 1317;
        private const int NearMonsterId = 200;
        private const int FarMonsterId = 201;

        private ClientSession _session;
        private MapInstance _map;
        private Mock<IBattleService> _battleService;
        private ItemGenerationService _items;
        private PartnerSpecialistService _specialists;
        private Mate _partner;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _map = World.GetBaseMap(0);
            _session.Character.MapInstance = _map;

            var monster = new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 100, MaxMp = 50, Level = 5 };
            _map.LoadMonsters(new List<MapMonsterDto>
            {
                new() { MapMonsterId = NearMonsterId, MapId = 0, MapX = 8, MapY = 5, VNum = 1 },
                new() { MapMonsterId = FarMonsterId, MapId = 0, MapX = 40, MapY = 40, VNum = 1 },
            }, new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { monster }));

            _battleService = World.Freeze<Mock<IBattleService>>();
            _battleService.Setup(s => s.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()))
                .ReturnsAsync(true);
            World.Inject(new List<SkillDto>
            {
                new() { SkillVNum = AttackSkill, CastId = 0, SkillType = 5, UpgradeType = SkillSet, Range = 12, TargetRange = 3, Cooldown = 60, MpCost = 4 },
                new() { SkillVNum = CostlySkill, CastId = 1, SkillType = 5, UpgradeType = SkillSet, Range = 12, Cooldown = 600, MpCost = 50 },
                new() { SkillVNum = SkillOnItself, CastId = 2, SkillType = 5, UpgradeType = SkillSet, TargetType = 1, Cooldown = 300, MpCost = 3 }
            });
            _items = World.CreateItemGenerator(new List<ItemDto>
            {
                new Item
                {
                    Type = NoscorePocketType.Equipment, VNum = PartnerSpecialist, ItemType = ItemType.Specialist,
                    EquipmentSlot = EquipmentType.Sp, ItemSubType = 4, Morph = 2333, PartnerSkillSet = SkillSet
                }
            });
            _specialists = World.UseReal<IMateSkillCastService, MateSkillCastService>().Create<PartnerSpecialistService>();
        }

        [TestMethod]
        public async Task ATransformedPartnerCastsTheSkillInTheSlot()
        {
            await new Spec("A transformed partner hits a monster with the skill in the slot it was told to use, and spends its mana")
                .GivenAsync(APartnerWearingItsCardIsOut)
                .AndAsync(ThePartnerIsTransformed)
                .WhenAsync(TheOwnerCastsSlot_OnMonster_, 0, NearMonsterId)
                .Then(ThePartnerShouldHitMonster_With_, NearMonsterId, AttackSkill)
                .And(ThePartnerShouldHave_Mp, 6)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillNotLearnedYetCannotBeCast()
        {
            await new Spec("A transformed partner cannot use a skill of its card it has not learned yet")
                .GivenAsync(APartnerWearingItsCardIsOut)
                .And(TheSkillInSlot_WasLearnedAtRank_, 0, SpPartnerRank.NotIdentifiedYet)
                .AndAsync(ThePartnerIsTransformed)
                .WhenAsync(TheOwnerCastsSlot_OnMonster_, 0, NearMonsterId)
                .Then(ThePartnerShouldNotHitAnything)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillIsCastAtTheRankThePartnerLearnedIt()
        {
            await new Spec("A partner casts a skill at the rank it learned that skill at")
                .GivenAsync(APartnerWearingItsCardIsOut)
                .And(TheSkillInSlot_WasLearnedAtRank_, 0, SpPartnerRank.B)
                .AndAsync(ThePartnerIsTransformed)
                .WhenAsync(TheOwnerCastsSlot_OnMonster_, 0, NearMonsterId)
                .Then(ThePartnerShouldCastAtRank_, SpPartnerRank.B)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APartnerThatIsNotTransformedHasNoSkills()
        {
            await new Spec("A partner that is not transformed has no skill bar to cast from")
                .GivenAsync(APartnerWearingItsCardIsOut)
                .WhenAsync(TheOwnerCastsSlot_OnMonster_, 0, NearMonsterId)
                .Then(NothingShouldBeHit)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillNeedsEnoughMana()
        {
            await new Spec("A skill costing more mana than the partner has is not cast")
                .GivenAsync(APartnerWearingItsCardIsOut)
                .AndAsync(ThePartnerIsTransformed)
                .WhenAsync(TheOwnerCastsSlot_OnMonster_, 1, NearMonsterId)
                .Then(NothingShouldBeHit)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonsterOutOfReachIsRefused()
        {
            await new Spec("A monster out of the skill's reach is not hit")
                .GivenAsync(APartnerWearingItsCardIsOut)
                .AndAsync(ThePartnerIsTransformed)
                .WhenAsync(TheOwnerCastsSlot_OnMonster_, 0, FarMonsterId)
                .Then(NothingShouldBeHit)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillWaitsForItsCooldown()
        {
            await new Spec("A partner skill cannot be cast again before its cooldown is over")
                .GivenAsync(APartnerWearingItsCardIsOut)
                .AndAsync(ThePartnerIsTransformed)
                .AndAsync(TheOwnerCastsSlot_OnMonster_, 0, NearMonsterId)
                .And(_SecondsPass, 5)
                .WhenAsync(TheOwnerCastsSlot_OnMonster_, 0, NearMonsterId)
                .Then(ThePartnerShouldHaveHit_Times, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillIsBackAfterItsCooldown()
        {
            await new Spec("A partner skill can be cast again once its cooldown is over")
                .GivenAsync(APartnerWearingItsCardIsOut)
                .AndAsync(ThePartnerIsTransformed)
                .AndAsync(TheOwnerCastsSlot_OnMonster_, 0, NearMonsterId)
                .And(_SecondsPass, 6)
                .WhenAsync(TheOwnerCastsSlot_OnMonster_, 0, NearMonsterId)
                .Then(ThePartnerShouldHaveHit_Times, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillStillCoolingDownIsShownWhenThePartnerTransformsAgain()
        {
            await new Spec("A partner that transforms again shows how far along the cooldown of its skill is")
                .GivenAsync(APartnerWearingItsCardIsOut)
                .AndAsync(ThePartnerIsTransformed)
                .And(ThePartnerHas_Mp, 100)
                .AndAsync(TheOwnerCastsSlot_OnMonster_, 1, NearMonsterId)
                .AndAsync(ThePartnerTurnsBack)
                .And(_SecondsPass, 35)
                .WhenAsync(ThePartnerIsTransformed)
                .Then(OnlySlot_ShouldShowACooldownOf_Reached_, 1, 600, 400)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillStillCoolingDownIsShownWhenThePartnerComesBackToTheMap()
        {
            await new Spec("A transformed partner that comes back to a map shows how far along the cooldown of its skill is")
                .GivenAsync(APartnerWearingItsCardIsOut)
                .AndAsync(ThePartnerIsTransformed)
                .And(ThePartnerHas_Mp, 100)
                .AndAsync(TheOwnerCastsSlot_OnMonster_, 1, NearMonsterId)
                .And(_SecondsPass, 40)
                .WhenAsync(ThePartnerLeavesTheMapAndComesBack)
                .Then(OnlySlot_ShouldShowACooldownOf_Reached_, 1, 600, 400)
                .And(Slot_ShouldBeAnnouncedReadyIn_Seconds, 1, 20)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APartnerThatTurnedBackAnnouncesNoSkillOfItsCard()
        {
            await new Spec("A partner that turned back has no skill bar left to announce a ready skill on")
                .GivenAsync(APartnerWearingItsCardIsOut)
                .AndAsync(ThePartnerIsTransformed)
                .AndAsync(TheOwnerCastsSlot_OnMonster_, 0, NearMonsterId)
                .WhenAsync(ThePartnerTurnsBack)
                .Then(NoSlotShouldBeAnnouncedReady)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillCentredOnThePartnerIsCastOnThePartnerItself()
        {
            await new Spec("A skill centred on the partner names the partner as its target, is cast on it and spends its mana")
                .GivenAsync(APartnerWearingItsCardIsOut)
                .AndAsync(ThePartnerIsTransformed)
                .WhenAsync(TheOwnerCastsSlot_OnThePartner, 2)
                .Then(ThePartnerShouldCast_OnItself_Times, SkillOnItself, 1)
                .And(ThePartnerShouldHave_Mp, 7)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillCastOnThePartnerItselfWaitsForItsCooldown()
        {
            await new Spec("A skill cast on the partner itself cannot be cast again before its cooldown is over")
                .GivenAsync(APartnerWearingItsCardIsOut)
                .AndAsync(ThePartnerIsTransformed)
                .AndAsync(TheOwnerCastsSlot_OnThePartner, 2)
                .And(_SecondsPass, 29)
                .WhenAsync(TheOwnerCastsSlot_OnThePartner, 2)
                .Then(ThePartnerShouldCast_OnItself_Times, SkillOnItself, 1)
                .And(ThePartnerShouldHave_Mp, 7)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillCastOnThePartnerItselfIsBackAfterItsCooldown()
        {
            await new Spec("A skill cast on the partner itself can be cast again once its cooldown is over")
                .GivenAsync(APartnerWearingItsCardIsOut)
                .AndAsync(ThePartnerIsTransformed)
                .AndAsync(TheOwnerCastsSlot_OnThePartner, 2)
                .And(_SecondsPass, 30)
                .WhenAsync(TheOwnerCastsSlot_OnThePartner, 2)
                .Then(ThePartnerShouldCast_OnItself_Times, SkillOnItself, 2)
                .And(ThePartnerShouldHave_Mp, 4)
                .ExecuteAsync();
        }

        private Task TheOwnerCastsSlot_OnThePartner(int slot) =>
            _specialists.CastAsync(_session.Character, _partner.MateTransportId, slot, _partner.Entity.NotNull());

        private void ThePartnerShouldCast_OnItself_Times(short skill, int times) =>
            _battleService.Verify(s => s.Hit(
                It.Is<IAliveEntity>(e => e.VisualType == VisualType.Npc && e.VisualId == _partner.MateTransportId),
                It.Is<IAliveEntity>(e => e.VisualType == VisualType.Npc && e.VisualId == _partner.MateTransportId),
                It.Is<HitArguments>(a => a.Skill != null && a.Skill.SkillVNum == skill)), Times.Exactly(times));

        private async Task APartnerWearingItsCardIsOut()
        {
            _partner = TestMates.Partner(_session.Character.CharacterId);
            _session.Character.Mates[_partner.MateTransportId] = _partner;
            await _partner.SpawnAsync(_session.Character, _map, 5, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            var card = (SpecialistInstance)_items.Create(PartnerSpecialist, 1);
            foreach (var slot in Enumerable.Range(0, 3))
            {
                card.SetPartnerSkillRank(slot, SpPartnerRank.F);
            }

            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(card, _session.Character.CharacterId),
                NoscorePocketType.Equipment, 0);
            await new PartnerEquipmentService(World.InventoryMoves, _specialists, World.Create<PartnerSkillCatalog>(), World.Clock, World.Create<ICardCatalog>()).WearAsync(_session.Character, NoscorePocketType.Equipment, 0, 1);
        }

        private async Task ThePartnerIsTransformed()
        {
            await _specialists.ToggleAsync(_session.Character);
            _SecondsPass(5);
            await _specialists.TransformAsync(_session.Character);
            Assert.IsNotNull(_partner.SpecialistMorph);
        }

        private void _SecondsPass(int seconds) => World.Clock.Advance(Duration.FromSeconds(seconds));

        private void ThePartnerHas_Mp(int mp) => _partner.Entity.NotNull().Mp = mp;

        private Task ThePartnerTurnsBack() => _specialists.UntransformAsync(_session.Character, _partner);

        private async Task ThePartnerLeavesTheMapAndComesBack()
        {
            await _partner.DespawnAsync(_map);
            await _partner.SpawnAsync(_session.Character, _map, 5, 5, World.Create<PartnerSkillCatalog>());
        }

        private void Slot_ShouldBeAnnouncedReadyIn_Seconds(int slot, int seconds) =>
            Assert.AreEqual(World.Clock.GetCurrentInstant() + Duration.FromSeconds(seconds), _partner.Entity.NotNull().PendingResets[slot]);

        private void NoSlotShouldBeAnnouncedReady() => Assert.IsEmpty(_partner.Entity.NotNull().PendingResets);

        private void OnlySlot_ShouldShowACooldownOf_Reached_(int slot, int cooldown, int elapsed) =>
            PacketAssert.AreEqual(new PsrPacket { Type = -10, SkillSlot = (byte)slot, Maximum = (short)cooldown, Value = (short)elapsed },
                _session.LastPackets.OfType<PsrPacket>().Single());

        private Task TheOwnerCastsSlot_OnMonster_(int slot, int monsterId) =>
            _specialists.CastAsync(_session.Character, _partner.MateTransportId, slot,
                _map.FindMonster(m => m.VisualId == monsterId).NotNull());

        private void ThePartnerShouldHitMonster_With_(int monsterId, short skill) =>
            _battleService.Verify(s => s.Hit(
                It.Is<IAliveEntity>(e => e.VisualType == VisualType.Npc && e.VisualId == _partner.MateTransportId),
                It.Is<IAliveEntity>(e => e.VisualType == VisualType.Monster && e.VisualId == monsterId),
                It.Is<HitArguments>(a => a.Skill != null && a.Skill.SkillVNum == skill)), Times.Once);

        private void TheSkillInSlot_WasLearnedAtRank_(int slot, SpPartnerRank rank) =>
            _partner.Specialist(_session.Character.Inventory).NotNull().SetPartnerSkillRank(slot, rank);

        private void ThePartnerShouldNotHitAnything() =>
            _battleService.Verify(s => s.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()), Times.Never);

        private void ThePartnerShouldCastAtRank_(SpPartnerRank rank) =>
            _battleService.Verify(s => s.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(),
                It.Is<HitArguments>(a => a.PartnerSkillRank == rank)), Times.Once);

        private void ThePartnerShouldHave_Mp(int mp)
        {
            Assert.AreEqual(mp, _partner.Entity.NotNull().Mp);
            Assert.AreEqual(mp, _partner.CurrentMp);
        }

        private void ThePartnerShouldHaveHit_Times(int times) =>
            _battleService.Verify(s => s.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(),
                It.IsAny<HitArguments>()), Times.Exactly(times));

        private void NothingShouldBeHit() => ThePartnerShouldHaveHit_Times(0);
    }
}
