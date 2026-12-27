//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.ServerPackets.Chats;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.MinilandService;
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
        private Mock<IRandomProvider> _random;
        private MinilandRegistry _minilands;
        private const short PreservationPrizeVNum = 13846;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _pet = TestMates.Pet(_session.Character.CharacterId);
            _session.Character.Mates[_pet.MateTransportId] = _pet;
            _pet.NpcMonster.RespawnTime = 600;
            _session.Character.PetAutoRelive = true;
            _session.Character.PartnerAutoRelive = true;
            await _pet.SpawnAsync(_session.Character, _session.Character.MapInstance, 7, 9, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            var items = UpgradeMaterials.Catalog();
            Mock.Get(items).Setup(c => c.GetItem(PreservationPrizeVNum))
                .Returns(new Item { VNum = PreservationPrizeVNum, EffectValue = 20 });
            World.Inject(items);
            _random = World.Freeze<Mock<IRandomProvider>>();
            _specialists = World.Freeze<Mock<IPartnerSpecialistService>>();
            _blessings = World.Freeze<Mock<IMateBlessingService>>();
            _minilands = new MinilandRegistry();
            World.Inject<IMinilandRegistry>(_minilands);
            World.Inject(new List<SkillDto> { new() { SkillVNum = PetSkill, SkillType = 5 } });
            World.Inject(new List<NpcMonsterSkillDto> { new() { NpcMonsterVNum = 333, SkillVNum = PetSkill } });
            _service = World.UseReal<INpcCombatCatalog, NpcCombatCatalog>()
                .UseReal<IPetSkillBarService, PetSkillBarService>()
                .UseReal<ITeamPresenceService, TeamPresenceService>()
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
        public async Task AnOwnerGettingUpWhereTheyFellLeavesTheTeamTheCardsItHolds()
        {
            const short cardId = 75;
            var now = World.Clock.GetCurrentInstant();
            _pet.Entity.NotNull().BuffState().NotNull()[cardId] = new BuffInstance(cardId, BuffType.Good, null, now, now.Plus(Duration.FromSeconds(60)), []);

            await _service.RejoinOwnerAsync(_session.Character, 2, 2);

            Assert.IsTrue(_pet.Entity.NotNull().BuffState().NotNull().ContainsKey(cardId));
        }

        [TestMethod]
        public async Task AFallenPetThatGoesHomeTakesItsSkillBarAway()
        {
            _session.Character.PetAutoRelive = false;

            await _service.KnockOutAsync(_session.Character, _pet);

            PacketAssert.AreEqual(new PetskiPacket { FirstSkillVNum = -2 }, _session.LastPackets.OfType<PetskiPacket>().Last());
        }

        [TestMethod]
        public async Task FiveSeedsBringTheNosMateBackAfterThreeMinutes()
        {
            await new Spec("Five seeds bring the NosMate back after three minutes")
                .Given(TheOwnerHas_Seeds, (short)7)
                .WhenAsync(TheNosMateDies)
                .Then(TheNosMatesBodyLiesOnTheMap)
                .And(TheOwnerHas_SeedsLeft, 2)
                .And(TheOwnerIsToldNothingInTheMiddleOfTheScreen)
                .And(TheChatSaysInYellowThatSeedsWereUsed)
                .And(TheNosMateIsStillInTheTeam)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APartnersFallIsToldInTheMiddleOfTheScreen()
        {
            await new Spec("A partner that waits for its revival is told of in the middle of the screen, and the seeds it cost in the chat")
                .Given(TheOwnerHas_Seeds, (short)5)
                .AndAsync(TheOwnerStandsAt_With_APartnerBesideThem, (short)5, (short)5)
                .WhenAsync(ThePartnerDies)
                .Then(TheOwnerWasTold_, Game18NConstString.NosmateDeadThreeMinutes)
                .And(TheChatSaysInYellowThatSeedsWereUsed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheNosMateComesBackWithHalfItsHealthOnceTheDelayIsOver()
        {
            await new Spec("The NosMate comes back with half its health once the delay is over")
                .Given(TheOwnerHas_Seeds, (short)5)
                .AndAsync(TheNosMateDies)
                .WhenAsync(TheMapTicksAfter_Seconds, 180)
                .Then(TheNosMateIsBackWithHalfItsHealth)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARevivedNosMateDoesNotStandOnItsTeammate()
        {
            await new Spec("A revived NosMate does not stand on its teammate")
                .Given(TheOwnerHas_Seeds, (short)5)
                .AndAsync(TheOwnerStandsAt_With_APartnerBesideThem, (short)5, (short)5)
                .AndAsync(TheNosMateDies)
                .WhenAsync(TheMapTicksAfter_Seconds, 180)
                .Then(TheNosMateIsBackOnAnotherSquareThanThePartner)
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
        public async Task TheBodyLiesOnTheMapUntilItsCreatureWouldComeBack()
        {
            await new Spec("The body of a NosMate whose creature takes a minute to come back leaves a minute before the revival")
                .Given(TheOwnerHas_Seeds, (short)5)
                .AndAsync(TheNosMateDies)
                .WhenAsync(TheMapTicksAfter_Seconds, 119)
                .Then(TheNosMatesBodyLiesOnTheMap)
                .WhenAsync(TheMapTicksAfter_Seconds, 1)
                .Then(TheNosMateLeftTheMap)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANosMateFallingInItsOwnersMinilandGetsUpByItselfForFree()
        {
            await new Spec("A NosMate that falls in its owner's Miniland gets up two seconds later with half its health, and no seed is used")
                .Given(TheOwnerHas_Seeds, (short)5)
                .And(TheOwnerStandsInTheirMiniland)
                .AndAsync(TheNosMateDies)
                .Then(TheNosMatesBodyLiesOnTheMap)
                .WhenAsync(TheMapTicksAfter_Seconds, 3)
                .Then(TheNosMateIsBackWithHalfItsHealth)
                .And(TheOwnerHas_SeedsLeft, 5)
                .And(TheOwnerIsToldNothingInTheMiddleOfTheScreen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANosMateLivingInTheMinilandIsBackOnItsSpotAfterAFall()
        {
            await new Spec("A NosMate that is not in the team and falls in the Miniland is back on its spot with half its health")
                .Given(TheNosMateLivesInTheMinilandAt_, (short)3, (short)4)
                .And(TheOwnerStandsInTheirMiniland)
                .WhenAsync(TheNosMateDies)
                .Then(TheNosMateIsBackWithHalfItsHealth)
                .And(TheNosMateStandsAt_, (short)3, (short)4)
                .And(TheNosMateIsNoLongerInTheTeam)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANosMateSentHomeLosesItsTransformation()
        {
            await new Spec("A NosMate that goes home because nothing revives it is turned back from its specialist")
                .Given(TheOwnerHas_Seeds, (short)4)
                .WhenAsync(TheNosMateDies)
                .Then(TheNosMateWasTurnedBack)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANosMateThatWaitsForItsRevivalKeepsItsTransformation()
        {
            await new Spec("A NosMate that comes back where it fell is still transformed into its specialist")
                .Given(TheOwnerHas_Seeds, (short)5)
                .WhenAsync(TheNosMateDies)
                .Then(TheNosMateWasNotTurnedBack)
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
                .And(TheNosMateHasHalfItsHealthLeft)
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

        [TestMethod]
        public async Task AHeldGuardianAngelBringsThePetBackWithHalfItsHealth()
        {
            await new Spec("A held guardian angel brings the pet back a moment later with half its health")
                .Given(TheOwnerHas_Seeds, (short)5)
                .And(TheOwnerHoldsA_Angel_, ItemEffectType.PetGuardianAngel, 50)
                .WhenAsync(TheNosMateDies)
                .Then(TheNosMatesBodyLiesOnTheMap)
                .WhenAsync(TheMapTicksAfter_Seconds, 2)
                .Then(TheNosMateIsBackWith_PercentHealth, 50)
                .And(TheOwnerHasNo_Angel, ItemEffectType.PetGuardianAngel)
                .And(TheOwnerHas_SeedsLeft, 5)
                .And(TheOwnerIsToldNothingInTheMiddleOfTheScreen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGuardianAngelWorksWithAutomaticRevivalOff()
        {
            await new Spec("A guardian angel still saves the pet with automatic revival off")
                .Given(TheOwnerTurnedPetRevivalOff)
                .And(TheOwnerHoldsA_Angel_, ItemEffectType.PetGuardianAngel, 100)
                .WhenAsync(TheNosMateDies)
                .Then(TheNosMatesBodyLiesOnTheMap)
                .WhenAsync(TheMapTicksAfter_Seconds, 2)
                .Then(TheNosMateIsBackWith_PercentHealth, 100)
                .And(TheNosMateIsStillInTheTeam)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APartnersAngelDoesNotSaveAPet()
        {
            await new Spec("A partner's guardian angel does not save a pet")
                .Given(TheOwnerHas_Seeds, (short)5)
                .And(TheOwnerHoldsA_Angel_, ItemEffectType.PartnerGuardianAngel, 50)
                .WhenAsync(TheNosMateDies)
                .Then(TheNosMatesBodyLiesOnTheMap)
                .And(TheOwnerHas_SeedsLeft, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheFamilyBonusCanKeepTheAngel()
        {
            await new Spec("The family's angel preservation bonus can keep the guardian angel from being used up")
                .Given(TheOwnersFamilyWonTheAngelPreservationBonus)
                .And(TheOwnerHoldsA_Angel_, ItemEffectType.PetGuardianAngel, 50)
                .And(TheChanceRolls_, 19)
                .WhenAsync(TheNosMateDies)
                .Then(TheNosMatesBodyLiesOnTheMap)
                .WhenAsync(TheMapTicksAfter_Seconds, 2)
                .Then(TheNosMateIsBackWith_PercentHealth, 50)
                .And(TheOwnerStillHasA_Angel, ItemEffectType.PetGuardianAngel)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheAngelIsUsedUpWhenTheFamilyBonusMisses()
        {
            await new Spec("The guardian angel is used up when the family bonus's chance misses")
                .Given(TheOwnersFamilyWonTheAngelPreservationBonus)
                .And(TheOwnerHoldsA_Angel_, ItemEffectType.PetGuardianAngel, 50)
                .And(TheChanceRolls_, 20)
                .WhenAsync(TheNosMateDies)
                .Then(TheNosMatesBodyLiesOnTheMap)
                .WhenAsync(TheMapTicksAfter_Seconds, 2)
                .Then(TheNosMateIsBackWith_PercentHealth, 50)
                .And(TheOwnerHasNo_Angel, ItemEffectType.PetGuardianAngel)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WithoutTheFamilyBonusTheAngelIsAlwaysUsedUp()
        {
            await new Spec("Without the family bonus the guardian angel is always used up")
                .Given(TheOwnerHoldsA_Angel_, ItemEffectType.PetGuardianAngel, 50)
                .And(TheChanceRolls_, 0)
                .WhenAsync(TheNosMateDies)
                .Then(TheOwnerHasNo_Angel, ItemEffectType.PetGuardianAngel)
                .ExecuteAsync();
        }

        private void TheOwnersFamilyWonTheAngelPreservationBonus() =>
            _session.Character.Family = new GameObject.Services.FamilyService.Family
            {
                Quests =
                [
                    new FamilyQuestStatus(
                        new FamilyQuestDto { QuestId = 1, Bonus = FamilyBonus.GuardianAngelPreservation, BonusLevel = 1, BonusItemVNum = PreservationPrizeVNum },
                        new FamilyQuestProgressDto { QuestId = 1, CompletedAt = World.Clock.GetCurrentInstant() })
                ]
            };

        private void TheChanceRolls_(int roll) =>
            _random.Setup(r => r.Next(0, 100)).Returns(roll);

        private void TheOwnerStillHasA_Angel(ItemEffectType effect) =>
            Assert.IsTrue(_session.Character.Inventory.Values.Any(s => s.ItemInstance.Item?.Effect == effect && s.ItemInstance.Amount > 0));

        private void TheOwnerHoldsA_Angel_(ItemEffectType effect, int share)
        {
            var item = new Item
            {
                VNum = 2089,
                Type = NoscorePocketType.Etc,
                ItemType = ItemType.Teacher,
                Effect = effect,
                EffectValue = share,
            };
            _session.Character.Hold(new ItemInstance(item) { Amount = 1 }, NoscorePocketType.Etc, 0);
        }

        private void TheOwnerHasNo_Angel(ItemEffectType effect) =>
            Assert.IsFalse(_session.Character.Inventory.Values.Any(s => s.ItemInstance.Item?.Effect == effect && s.ItemInstance.Amount > 0));

        private void TheNosMateIsBackWith_PercentHealth(int share)
        {
            Assert.IsNotNull(_pet.Entity);
            Assert.IsNull(_pet.RevivesAt);
            Assert.AreEqual(_pet.MaxHp * share / 100, _pet.Entity.NotNull().Hp);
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
            _session.Character.Hold(instance, NoscorePocketType.Main, 0);
        }

        private GameObject.Services.MateService.Mate? _partner;

        private async Task TheOwnerStandsAt_With_APartnerBesideThem(short x, short y)
        {
            var owner = _session.Character;
            owner.PositionX = x;
            owner.PositionY = y;
            _partner = TestMates.Partner(owner.CharacterId);
            owner.Mates[_partner.MateTransportId] = _partner;
            await _partner.SpawnAsync(owner, owner.MapInstance, (short)(x + 1), (short)(y + 1),
                World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
        }

        private void TheNosMateIsBackOnAnotherSquareThanThePartner()
        {
            var pet = _pet.Entity.NotNull();
            var partner = _partner.NotNull().Entity.NotNull();
            Assert.AreNotEqual((partner.PositionX, partner.PositionY), (pet.PositionX, pet.PositionY));
            Assert.IsTrue(System.Math.Abs(pet.PositionX - 5) <= 1 && System.Math.Abs(pet.PositionY - 5) <= 1,
                "the pet stands beside its owner");
        }

        private Task ThePartnerDies() => _service.KnockOutAsync(_session.Character, _partner.NotNull());

        private Task TheNosMateDies() => _service.KnockOutAsync(_session.Character, _pet);

        private Task TheMapTicksAfter_Seconds(int seconds)
        {
            World.Clock.AdvanceSeconds(seconds);
            return _service.TickAsync(_session.Character.MapInstance);
        }

        private void TheNosMatesBodyLiesOnTheMap()
        {
            Assert.IsNull(_pet.Entity);
            Assert.IsFalse(_session.Character.MapInstance.LastPackets.OfType<OutPacket>().Any());
        }

        private void TheNosMateLeftTheMap()
        {
            Assert.IsNull(_pet.Entity);
            Assert.IsTrue(_session.Character.MapInstance.LastPackets.OfType<OutPacket>().Any(s => s.VisualId == _pet.MateTransportId));
        }

        private void TheOwnerHas_SeedsLeft(int amount) =>
            Assert.AreEqual(amount, _session.Character.Inventory.CountItem(SeedOfPowerVNum));

        private void TheChatSaysInYellowThatSeedsWereUsed() =>
            Assert.IsTrue(_session.LastPackets.OfType<SayiPacket>()
                .Any(s => s.Type == SayColorType.Yellow && s.Message == Game18NConstString.FivePowerSeedUsed));

        private void TheOwnerIsToldNothingInTheMiddleOfTheScreen() => Assert.IsFalse(_session.LastPackets.OfType<MsgiPacket>().Any());

        private void TheOwnerWasTold_(Game18NConstString message) =>
            Assert.IsTrue(_session.LastPackets.OfType<MsgiPacket>().Any(s => s.Message == message));

        private void TheNosMateWasTurnedBack() =>
            _specialists.Verify(s => s.UntransformAsync(It.IsAny<PlayerComponentBundle>(), _pet), Times.Once);

        private void TheNosMateWasNotTurnedBack() =>
            _specialists.Verify(s => s.UntransformAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<Mate>()), Times.Never);

        private void TheOwnerShouldSeeTheSkillBar_(short firstSkill) =>
            Assert.AreEqual(firstSkill, _session.LastPackets.OfType<PetskiPacket>().Last().FirstSkillVNum);

        private void TheOwnerWasBlessedAgain() =>
            _blessings.Verify(s => s.BlessAsync(It.IsAny<PlayerComponentBundle>()), Times.Once);

        private void TheOwnerStandsInTheirMiniland() =>
            _minilands.Register(_session.Character.CharacterId,
                new Miniland { OwnerId = _session.Character.CharacterId, MapInstanceId = _session.Character.MapInstance.MapInstanceId });

        private void TheNosMateLivesInTheMinilandAt_(short x, short y)
        {
            _pet.TryGoHome();
            (_pet.MapX, _pet.MapY) = (x, y);
        }

        private void TheNosMateStandsAt_(short x, short y) =>
            Assert.AreEqual((x, y), (_pet.Entity.NotNull().PositionX, _pet.Entity.NotNull().PositionY));

        private void TheNosMateHasHalfItsHealthLeft() => Assert.AreEqual(_pet.MaxHp / 2, _pet.Hp);

        private void TheNosMateIsStillInTheTeam() => Assert.IsTrue(_pet.IsTeamMember);

        private void TheNosMateIsNoLongerInTheTeam()
        {
            Assert.IsFalse(_pet.IsTeamMember);
            Assert.IsNull(_pet.RevivesAt);
        }

        private void TheNosMateIsBackWithHalfItsHealth()
        {
            Assert.IsNotNull(_pet.Entity);
            Assert.IsNull(_pet.RevivesAt);
            Assert.AreEqual(_pet.MaxHp / 2, _pet.Entity.NotNull().Hp);
            Assert.AreEqual(_pet.MaxMp, _pet.Entity.NotNull().Mp);
        }
    }
}
