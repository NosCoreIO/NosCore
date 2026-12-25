//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Systems;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.MateService
{
    [TestClass]
    public class PetSkillServiceTests
    {
        private const short PetSkill = 664;
        private const short CostlyPetSkill = 663;
        private const short MonsterSkill = 1100;
        private const short SomeoneElsesSkill = 1673;
        private const short SkillAroundThePet = 1674;
        private const int StartingMp = 10;

        private TestWorld World;
        private ClientSession _session;
        private MapInstance _map;
        private Mock<IBattleService> _battleService;
        private PetSkillService _service;
        private Mate _pet;
        private MonsterComponentBundle _monster;
        private Instant _orderedAt;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _map = _session.Character.MapInstance;
            _battleService = World.Freeze<Mock<IBattleService>>();
            _battleService.Setup(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()))
                .ReturnsAsync(true);
            World.Inject(new List<SkillDto>
            {
                new() { SkillVNum = PetSkill, CastId = 2, SkillType = 5, Range = 1, Cooldown = 350, MpCost = 4 },
                new() { SkillVNum = CostlyPetSkill, CastId = 3, SkillType = 5, Range = 1, Cooldown = 700, MpCost = 40 },
                new() { SkillVNum = MonsterSkill, CastId = 1, SkillType = 4, Range = 1 },
                new() { SkillVNum = SomeoneElsesSkill, CastId = 3, SkillType = 5, Range = 1 },
                new() { SkillVNum = SkillAroundThePet, CastId = 4, SkillType = 5, TargetType = 1, HitType = 1, TargetRange = 6, MpCost = 4 }
            });
            World.Inject(new List<NpcMonsterSkillDto>
            {
                new() { NpcMonsterSkillId = 1, NpcMonsterVNum = 333, SkillVNum = CostlyPetSkill },
                new() { NpcMonsterSkillId = 2, NpcMonsterVNum = 333, SkillVNum = PetSkill },
                new() { NpcMonsterSkillId = 3, NpcMonsterVNum = 333, SkillVNum = MonsterSkill },
                new() { NpcMonsterSkillId = 5, NpcMonsterVNum = 333, SkillVNum = SkillAroundThePet },
                new() { NpcMonsterSkillId = 4, NpcMonsterVNum = 806, SkillVNum = SomeoneElsesSkill }
            });
            _service = World.UseReal<INpcCombatCatalog, NpcCombatCatalog>()
                .UseReal<IPetSkillBarService, PetSkillBarService>()
                .UseReal<IMateSkillCastService, MateSkillCastService>()
                .Create<PetSkillService>();

            _pet = TestMates.Pet(_session.Character.CharacterId);
            _pet.NpcMonster.BasicRange = 1;
            _pet.NpcMonster.BasicCooldown = 10;
            _session.Character.Mates[_pet.MateTransportId] = _pet;
            await _pet.SpawnAsync(_session.Character, _map, 5, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());

            _map.LoadMonsters(
                new List<MapMonsterDto> { new() { MapMonsterId = 9100, MapId = 0, MapX = 6, MapY = 5, VNum = 2 } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { new() { NpcMonsterVNum = 2, MaxHp = 100, Level = 1 } }));
            _monster = _map.EnumerateMonsters().Single(m => m.VisualId == 9100);
        }

        [TestMethod]
        public async Task APetCastsASkillOfItsBar()
        {
            await new Spec("A team pet hits a monster with the skill of its bar the order names, spends the skill's mana and tells its owner")
                .WhenAsync(ThePetIsOrderedToUse_, PetSkill)
                .Then(ThePetShouldHitTheMonsterWith_, PetSkill)
                .And(ThePetShouldHave_Mp, StartingMp - 4)
                .And(TheOwnerShouldSeeThePetsMana)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillThatIsNotOnThePetsBarIsRefused()
        {
            await new Spec("A pet uses neither another creature's skill nor one of its own that its bar does not hold")
                .WhenAsync(ThePetIsOrderedToUse_, SomeoneElsesSkill)
                .AndAsync(ThePetIsOrderedToUse_, MonsterSkill)
                .Then(TheBattleServiceIsAsked_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APetSkillNeedsEnoughMana()
        {
            await new Spec("A skill costing more mana than the pet has is not cast")
                .WhenAsync(ThePetIsOrderedToUse_, CostlyPetSkill)
                .Then(TheBattleServiceIsAsked_Times, 0)
                .And(ThePetShouldHave_Mp, StartingMp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APetSkillWaitsForItsCooldown()
        {
            await new Spec("A pet skill cannot be cast again before its own cooldown is over, whatever the basic attack's is, and nothing is said")
                .GivenAsync(ThePetIsOrderedToUse_, PetSkill)
                .And(TimePasses_Milliseconds, 34000)
                .WhenAsync(ThePetIsOrderedToUse_, PetSkill)
                .Then(TheBattleServiceIsAsked_Times, 1)
                .And(ThePetShouldHave_Mp, StartingMp - 4)
                .And(TheOwnerShouldBeToldNothing)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APetSkillIsBackAfterItsCooldown()
        {
            await new Spec("A pet skill can be cast again once its cooldown is over")
                .GivenAsync(ThePetIsOrderedToUse_, PetSkill)
                .And(TimePasses_Milliseconds, 35000)
                .WhenAsync(ThePetIsOrderedToUse_, PetSkill)
                .Then(TheBattleServiceIsAsked_Times, 2)
                .And(ThePetShouldHave_Mp, StartingMp - 8)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheOwnerIsToldWhenTheSlotIsReadyAgain()
        {
            await new Spec("Once a pet skill has cooled down, the slot of the bar it sits in is handed to the map to tell the owner, once")
                .GivenAsync(ThePetIsOrderedToUse_, PetSkill)
                .And(TimePasses_Milliseconds, 34000)
                .And(NoSlotIsReadyYet)
                .When(TimePasses_Milliseconds, 1000)
                .Then(TheMapShouldTellTheOwnerSlot_IsReady, (short)1)
                .And(NoSlotIsReadyYet)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APetSkillDoesNotReachAMonsterFarFromThePet()
        {
            await new Spec("A monster beyond the skill's range from the pet is not hit")
                .Given(TheMonsterStandsAt_, (short)15)
                .WhenAsync(ThePetIsOrderedToUse_, PetSkill)
                .Then(TheBattleServiceIsAsked_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARefusedCastCostsNothing()
        {
            await new Spec("A cast the fight refuses spends no mana and starts no cooldown")
                .Given(TheFightRefusesTheNextCast)
                .AndAsync(ThePetIsOrderedToUse_, PetSkill)
                .WhenAsync(ThePetIsOrderedToUse_, PetSkill)
                .Then(TheBattleServiceIsAsked_Times, 2)
                .And(ThePetShouldHave_Mp, StartingMp - 4)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APetCastsASkillCentredOnItself()
        {
            await new Spec("A skill centred on the pet names the pet as its target and is cast on it")
                .WhenAsync(ThePetIsOrderedToUseItsSkillAroundItself)
                .Then(ThePetShouldCast_OnItself, SkillAroundThePet)
                .And(ThePetShouldHave_Mp, StartingMp - 4)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APetLeftAtHomeUsesNoSkill()
        {
            await new Spec("A pet that is not in the team casts nothing")
                .Given(ThePetIsNotInTheTeam)
                .WhenAsync(ThePetIsOrderedToUse_, PetSkill)
                .Then(TheBattleServiceIsAsked_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SomeoneElsesPetTakesNoOrder()
        {
            await new Spec("A pet skill ordered by a player who does not own the pet is ignored")
                .WhenAsync(AnotherPlayerOrdersThePetToUseItsSkill)
                .Then(TheBattleServiceIsAsked_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillWithACastTimeCoolsDownFromItsBlow()
        {
            await new Spec("A pet skill with a cast time costs its mana and starts its cooldown when it lands")
                .Given(ThePetSkillHasACastTime)
                .WhenAsync(ThePetIsOrderedToUse_, PetSkill)
                .ThenAsync(ThePetShouldSoonHaveWoundUp)
                .And(ThePetShouldHave_Mp, StartingMp - 4)
                .And(ThePetSkillShouldBeReadyIn_Seconds, 45)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillThatLandsInAnotherFormHandsNoSlotBack()
        {
            await new Spec("A mate that changes form while winding up no longer has the slot, so none is reported ready")
                .Given(TheMateChangesFormBeforeTheBlow)
                .WhenAsync(ThePetIsOrderedToUse_, PetSkill)
                .Then(NoSlotIsWaiting)
                .ExecuteAsync();
        }

        private void TheMateChangesFormBeforeTheBlow() =>
            _battleService.Setup(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()))
                .Callback(() => _pet.SpecialistMorph = 100)
                .ReturnsAsync(true);

        private void NoSlotIsWaiting() => Assert.IsEmpty(_pet.Entity.NotNull().PendingResets);

        private void ThePetSkillHasACastTime()
        {
            World.Create<List<SkillDto>>().Single(s => s.SkillVNum == PetSkill).CastTime = 6;
            _battleService.Setup(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()))
                .Callback(() => World.Clock.Advance(Duration.FromSeconds(10)))
                .ReturnsAsync(true);
        }

        private Task ThePetShouldSoonHaveWoundUp() =>
            Eventually.TrueAsync(() => _pet.Entity.NotNull() is var pet
                && pet.CastingUntil == Instant.MinValue && pet.NextUsableAt.ContainsKey(PetSkill));

        private void ThePetSkillShouldBeReadyIn_Seconds(int seconds) =>
            Assert.AreEqual(_orderedAt.Plus(Duration.FromSeconds(seconds)), _pet.Entity.NotNull().NextUsableAt[PetSkill]);

        private void TheMonsterStandsAt_(short x) => _monster.PositionX = x;

        private void ThePetIsNotInTheTeam() => _pet.IsTeamMember = false;

        private void TheFightRefusesTheNextCast() =>
            _battleService.SetupSequence(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()))
                .ReturnsAsync(false)
                .ReturnsAsync(true);

        private Task ThePetIsOrderedToUse_(short skillVNum)
        {
            _orderedAt = World.Clock.GetCurrentInstant();
            return _service.CastAsync(_session.Character, _pet.MateTransportId, skillVNum, _monster);
        }

        private Task ThePetIsOrderedToUseItsSkillAroundItself() =>
            _service.CastAsync(_session.Character, _pet.MateTransportId, SkillAroundThePet, _pet.Entity.NotNull());

        private void ThePetShouldCast_OnItself(short skill) =>
            _battleService.Verify(b => b.Hit(
                It.Is<IAliveEntity>(e => e.VisualType == VisualType.Npc && e.VisualId == _pet.MateTransportId),
                It.Is<IAliveEntity>(e => e.VisualType == VisualType.Npc && e.VisualId == _pet.MateTransportId),
                It.Is<HitArguments>(a => a.Skill != null && a.Skill.SkillVNum == skill)), Times.Once);

        private async Task AnotherPlayerOrdersThePetToUseItsSkill()
        {
            var other = await World.CreateSessionAsync();
            await _service.CastAsync(other.Character, _pet.MateTransportId, PetSkill, _monster);
        }

        private void ThePetShouldHitTheMonsterWith_(short skill) =>
            _battleService.Verify(b => b.Hit(
                It.Is<IAliveEntity>(e => e.VisualType == VisualType.Npc && e.VisualId == _pet.MateTransportId),
                It.Is<IAliveEntity>(e => e.VisualType == VisualType.Monster && e.VisualId == _monster.VisualId),
                It.Is<HitArguments>(a => a.Skill != null && a.Skill.SkillVNum == skill)), Times.Once);

        private List<(long OwnerId, MateType Mate, short Slot)> ReadySlots()
        {
            var ready = new List<(long OwnerId, MateType Mate, short Slot)>();
            new SkillResetSystem().TakeReadyMateSlots(_map.EcsWorld, World.Clock.GetCurrentInstant(), ready);
            return ready;
        }

        private void NoSlotIsReadyYet() => Assert.AreEqual(0, ReadySlots().Count);

        private void TheMapShouldTellTheOwnerSlot_IsReady(short slot) =>
            CollectionAssert.AreEqual(new[] { (_session.Character.CharacterId, MateType.Pet, slot) }, ReadySlots());

        private void ThePetShouldHave_Mp(int mp)
        {
            Assert.AreEqual(mp, _pet.Entity.NotNull().Mp);
        }

        private void TheOwnerShouldBeToldNothing() =>
            Assert.IsEmpty(_session.LastPackets.OfType<SayiPacket>());

        private void TheOwnerShouldSeeThePetsMana() =>
            Assert.IsTrue(_session.LastPackets.OfType<PstPacket>().Any(p => p.VisualId == _pet.MateTransportId));

        private void TimePasses_Milliseconds(int ms) =>
            World.Clock.Advance(NodaTime.Duration.FromMilliseconds(ms));

        private void TheBattleServiceIsAsked_Times(int times) =>
            _battleService.Verify(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()),
                Times.Exactly(times));
    }
}
