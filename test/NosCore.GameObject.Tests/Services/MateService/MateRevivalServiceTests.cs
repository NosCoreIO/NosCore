using NosCore.Data.Enumerations.Map;
//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.MateService
{
    [TestClass]
    public class MateRevivalServiceTests
    {
        private const short SeedOfPowerVNum = 1012;
        private const short PetSkill = 664;
        private TestWorld World;
        private ClientSession _session;
        private GameObject.Services.MateService.Mate _pet;
        private MateRevivalService _service;
        private Mock<IPartnerSpecialistService> _specialists;
        private Mock<IMateBlessingService> _blessings;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _pet = TestMates.Pet(_session.Character.CharacterId);
            _session.Character.Mates[_pet.MateTransportId] = _pet;
            _session.Character.PetAutoRelive = true;
            await _pet.SpawnAsync(_session.Character, _session.Character.MapInstance, 7, 9, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            World.Inject(UpgradeMaterials.Catalog());
            _specialists = World.Freeze<Mock<IPartnerSpecialistService>>();
            _blessings = World.Freeze<Mock<IMateBlessingService>>();
            World.Inject(new List<SkillDto> { new() { SkillVNum = PetSkill, SkillType = 5 } });
            World.Inject(new List<NpcMonsterSkillDto> { new() { NpcMonsterVNum = 333, SkillVNum = PetSkill } });
            _service = World.UseReal<INpcCombatCatalog, NpcCombatCatalog>()
                .UseReal<IPetSkillBarService, PetSkillBarService>()
                .Create<MateRevivalService>();
            _session.LastPackets.Clear();
            _session.Character.MapInstance.LastPackets.Clear();
        }

        [TestMethod]
        public async Task AnOwnerGettingUpWhereTheyFellHasTheTeamBesideThemWithThePetBar()
        {
            var owner = _session.Character;
            _pet.Entity.NotNull().NextUsableAt[PetSkill] = World.Clock.GetCurrentInstant().Plus(Duration.FromSeconds(80));
            World.Clock.AdvanceSeconds(38);

            await _service.RejoinOwnerAsync(owner, 2, 2);

            var entity = _pet.Entity.NotNull();
            Assert.IsTrue(System.Math.Abs(entity.PositionX - 2) <= 2 && System.Math.Abs(entity.PositionY - 2) <= 2,
                "the pet stands beside where the owner got up");
            Assert.IsTrue(owner.MapInstance.LastPackets.OfType<OutPacket>().Any(p => p.VisualId == _pet.MateTransportId));
            Assert.AreEqual(PetSkill, _session.LastPackets.OfType<PetskiPacket>().Last().FirstSkillVNum);
            Assert.AreEqual(420, _session.LastPackets.OfType<PetCool2Packet>().Single().Cooldown1);
        }

        [TestMethod]
        public async Task FiveSeedsBringTheNosMateBackAfterThreeMinutes()
        {
            await new Spec("Five seeds bring the NosMate back after three minutes")
                .Given(TheOwnerHas_Seeds, (short)7)
                .WhenAsync(TheNosMateDies)
                .Then(TheNosMateLeftTheMap)
                .And(TheOwnerHas_SeedsLeft, 2)
                .And(TheOwnerWasTold_, Game18NConstString.NosmateDeadThreeMinutes)
                .And(TheNosMateIsStillInTheTeam)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheNosMateComesBackWithFullHealthOnceTheDelayIsOver()
        {
            await new Spec("The NosMate comes back with full health once the delay is over")
                .Given(TheOwnerHas_Seeds, (short)5)
                .AndAsync(TheNosMateDies)
                .WhenAsync(TheMapTicksAfter_Seconds, 180)
                .Then(TheNosMateIsBackWithFullHealth)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AKnockedOutPetTakesItsSkillBarAwayAndBringsItBack()
        {
            await new Spec("A pet's skill bar goes when the pet is knocked out and comes back with it")
                .Given(TheOwnerHas_Seeds, (short)5)
                .WhenAsync(TheNosMateDies)
                .Then(TheOwnerShouldSeeTheSkillBar_, (short)-1)
                .WhenAsync(TheMapTicksAfter_Seconds, 180)
                .Then(TheOwnerShouldSeeTheSkillBar_, PetSkill)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARevivedPetBlessesItsOwnerAgain()
        {
            await new Spec("A pet that comes back blesses its owner again")
                .Given(TheOwnerHas_Seeds, (short)5)
                .AndAsync(TheNosMateDies)
                .WhenAsync(TheMapTicksAfter_Seconds, 180)
                .Then(TheOwnerWasBlessedAgain)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheNosMateStaysAwayBeforeTheDelayIsOver()
        {
            await new Spec("The NosMate stays away before the delay is over")
                .Given(TheOwnerHas_Seeds, (short)5)
                .AndAsync(TheNosMateDies)
                .WhenAsync(TheMapTicksAfter_Seconds, 179)
                .Then(TheNosMateLeftTheMap)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AKnockedOutPartnerLosesItsTransformation()
        {
            await new Spec("A NosMate that is knocked out is turned back from its specialist")
                .Given(TheOwnerHas_Seeds, (short)5)
                .WhenAsync(TheNosMateDies)
                .Then(TheNosMateWasTurnedBack)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WithoutFiveSeedsTheNosMateGoesHome()
        {
            await new Spec("Without five seeds the NosMate goes home")
                .Given(TheOwnerHas_Seeds, (short)4)
                .WhenAsync(TheNosMateDies)
                .Then(TheNosMateLeftTheMap)
                .And(TheOwnerHas_SeedsLeft, 4)
                .And(TheOwnerWasTold_, Game18NConstString.NosMateDeadNoMorePowerSeed)
                .And(TheNosMateIsNoLongerInTheTeam)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WithAutomaticRevivalOffTheNosMateGoesHomeAndKeepsTheSeeds()
        {
            await new Spec("With automatic revival off the NosMate goes home and the seeds stay")
                .Given(TheOwnerHas_Seeds, (short)5)
                .And(TheOwnerTurnedPetRevivalOff)
                .WhenAsync(TheNosMateDies)
                .Then(TheNosMateLeftTheMap)
                .And(TheOwnerHas_SeedsLeft, 5)
                .And(TheOwnerWasTold_, Game18NConstString.NosMateDeadMiniland)
                .And(TheNosMateIsNoLongerInTheTeam)
                .ExecuteAsync();
        }

        // Officially a NosMate knocked out in Fafnir's raid is back beside its owner 1.0 to 1.3 s
        // later at 49 to 50 % HP: no seed spent, no word, no trip home.
        [TestMethod]
        public async Task InARaidTheNosMateIsBackBesideItsOwnerASecondLaterWithHalfItsHp()
        {
            await new Spec("In a raid the NosMate is back beside its owner a second later with half its HP")
                .Given(TheOwnerHas_Seeds, (short)5)
                .And(TheOwnerIsInARaid)
                .WhenAsync(TheNosMateDies)
                .Then(TheNosMateLeftTheMap)
                .And(TheOwnerHas_SeedsLeft, 5)
                .And(TheNosMateIsStillInTheTeam)
                .WhenAsync(TheMapTicksAfter_Seconds, 1)
                .Then(TheNosMateIsStillAway)
                .WhenAsync(TheMapTicksAfter_Seconds, 1)
                .Then(TheNosMateIsBackWithHalfItsHp)
                .ExecuteAsync();
        }

        private void TheOwnerIsInARaid() => _session.Character.MapInstance.MapInstanceType = MapInstanceType.RaidInstance;

        private void TheNosMateIsStillAway() => Assert.IsNull(_pet.Entity);

        private void TheNosMateIsBackWithHalfItsHp()
        {
            var entity = _pet.Entity.NotNull();
            Assert.AreEqual(entity.MaxHp / 2, entity.Hp);
            Assert.IsTrue(_pet.IsTeamMember);
        }

        private void TheOwnerTurnedPetRevivalOff() => _session.Character.PetAutoRelive = false;

        private void TheOwnerHas_Seeds(short amount)
        {
            var item = new Item
            {
                VNum = SeedOfPowerVNum,
                Type = NoscorePocketType.Main,
                ItemType = ItemType.Main,
                Material = MaterialType.SeedOfPower,
            };
            var instance = new ItemInstance(item) { Amount = amount };
            var stack = InventoryItemInstance.Create(instance, _session.Character.CharacterId);
            stack.Slot = 0;
            stack.Type = NoscorePocketType.Main;
            _session.Character.InventoryService[stack.ItemInstanceId] = stack;
        }

        private Task TheNosMateDies() => _service.KnockOutAsync(_session.Character, _pet);

        private Task TheMapTicksAfter_Seconds(int seconds)
        {
            World.Clock.AdvanceSeconds(seconds);
            return _service.TickAsync(_session.Character.MapInstance);
        }

        private void TheNosMateLeftTheMap()
        {
            Assert.IsNull(_pet.Entity);
            Assert.IsTrue(_session.Character.MapInstance.LastPackets.OfType<OutPacket>().Any(s => s.VisualId == _pet.MateTransportId));
        }

        private void TheOwnerHas_SeedsLeft(int amount) =>
            Assert.AreEqual(amount, _session.Character.InventoryService.CountItem(SeedOfPowerVNum));

        private void TheOwnerWasTold_(Game18NConstString message) =>
            Assert.IsTrue(_session.LastPackets.OfType<MsgiPacket>().Any(s => s.Message == message));

        private void TheNosMateWasTurnedBack() =>
            _specialists.Verify(s => s.UntransformAsync(It.IsAny<PlayerComponentBundle>(), _pet), Times.Once);

        private void TheOwnerShouldSeeTheSkillBar_(short firstSkill) =>
            Assert.AreEqual(firstSkill, _session.LastPackets.OfType<PetskiPacket>().Last().FirstSkillVNum);

        private void TheOwnerWasBlessedAgain() =>
            _blessings.Verify(s => s.BlessAsync(It.IsAny<PlayerComponentBundle>()), Times.Once);

        private void TheNosMateIsStillInTheTeam() => Assert.IsTrue(_pet.IsTeamMember);

        private void TheNosMateIsNoLongerInTheTeam()
        {
            Assert.IsFalse(_pet.IsTeamMember);
            Assert.IsNull(_pet.RevivesAt);
        }

        private void TheNosMateIsBackWithFullHealth()
        {
            Assert.IsNotNull(_pet.Entity);
            Assert.IsNull(_pet.RevivesAt);
            Assert.AreEqual(_pet.MaxHp, _pet.Entity.NotNull().Hp);
        }
    }
}
