//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.ServerPackets.Chats;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Algorithm.MateExperienceService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.MateService
{
    [TestClass]
    public class MateProgressionServiceTests
    {
        private TestWorld World;
        private readonly MateExperienceService _curve = new();
        private MateProgressionService _service;
        private ClientSession _session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.Level = 30;
            World.Inject<IMateStatsService>(World.Create<MateStatsService>());
            _service = World.Create<MateProgressionService>();
        }

        private SpecialistInstance PartnerWearsACard(byte agility)
        {
            var partner = TestMates.Partner(_session.Character.CharacterId);
            _session.Character.Mates[partner.MateTransportId] = partner;
            var card = new SpecialistInstance(new Item
            {
                VNum = 900, Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist, EquipmentSlot = EquipmentType.Sp
            })
            {
                Amount = 1,
                Agility = agility
            };
            World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(card, _session.Character.CharacterId),
                partner.EquipmentPocket, (short)EquipmentType.Sp);
            return card;
        }

        [TestMethod]
        public async Task AMonsterCloseToTheOwnersLevelGivesTwoAgility()
        {
            var card = PartnerWearsACard(40);

            await _service.AddAgilityAsync(_session.Character, 20);

            Assert.AreEqual(42, card.Agility);
            Assert.AreEqual(42, _session.LastPackets.OfType<ScnPacket>().Last().SpDetails.NotNull().AgilityPercentage);
        }

        [TestMethod]
        public async Task AMonsterThirtySixLevelsBelowTheOwnerGivesTwoAgility()
        {
            var card = PartnerWearsACard(40);
            _session.Character.Level = 46;

            await _service.AddAgilityAsync(_session.Character, 10);

            Assert.AreEqual(42, card.Agility);
        }

        [TestMethod]
        public async Task AMonsterThirtySevenLevelsBelowTheOwnerGivesNoAgility()
        {
            var card = PartnerWearsACard(40);
            _session.Character.Level = 47;

            await _service.AddAgilityAsync(_session.Character, 10);

            Assert.AreEqual(40, card.Agility);
            Assert.IsFalse(_session.LastPackets.OfType<ScnPacket>().Any());
        }

        [TestMethod]
        public async Task AFallenPartnerGainsNoAgility()
        {
            var card = PartnerWearsACard(40);
            _session.Character.Mates.Values.Single().RevivesAt = World.Clock.GetCurrentInstant();

            await _service.AddAgilityAsync(_session.Character, 30);

            Assert.AreEqual(40, card.Agility);
        }

        [TestMethod]
        public async Task AgilityStopsAtFullAndTheOwnerIsTold()
        {
            var card = PartnerWearsACard(99);
            var partner = _session.Character.Mates.Values.Single();
            await partner.SpawnAsync(_session.Character, _session.Character.MapInstance, 1, 1, World.Create<PartnerSkillCatalog>());

            await _service.AddAgilityAsync(_session.Character, 30);

            Assert.AreEqual(100, card.Agility);
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.PartnersAgilityMax },
                _session.LastPackets.OfType<MsgiPacket>().Single());
            var line = _session.LastPackets.OfType<SayiPacket>().Single(p => p.Message == Game18NConstString.PartnersAgilityMax);
            Assert.AreEqual(SayColorType.Yellow, line.Type);
            Assert.AreEqual(partner.MateTransportId, line.VisualId);
        }

        [TestMethod]
        public async Task AFullCardGainsNothing()
        {
            PartnerWearsACard(100);

            await _service.AddAgilityAsync(_session.Character, 30);

            Assert.IsFalse(_session.LastPackets.OfType<MsgiPacket>().Any());
        }

        private Mate AddPartner()
        {
            var partner = TestMates.Partner(_session.Character.CharacterId);
            partner.Level = 10;
            _session.Character.Mates[partner.MateTransportId] = partner;
            return partner;
        }

        private Mate AddPet(bool isTeamMember = true, byte level = 10)
        {
            var pet = TestMates.Pet(_session.Character.CharacterId, isTeamMember, level);
            _session.Character.Mates[pet.MateTransportId] = pet;
            return pet;
        }

        [TestMethod]
        public async Task ATeamPetAndPartnerGainTheirPartsOfTheKill()
        {
            var pet = AddPet();
            var partner = AddPartner();

            await _service.AddKillExperienceAsync(_session.Character, new KillExperienceSplit(400, 25, 75));

            Assert.AreEqual(25, pet.Experience);
            Assert.AreEqual(75, partner.Experience);
            Assert.AreEqual(10, pet.Level);
        }

        [TestMethod]
        public async Task AKnockedOutMatesShareIsTakenAndLost()
        {
            var pet = AddPet();
            var partner = AddPartner();
            pet.RevivesAt = partner.RevivesAt = World.Clock.GetCurrentInstant() + Duration.FromMinutes(3);

            var split = _service.SplitKillExperience(_session.Character, 1000);
            await _service.AddKillExperienceAsync(_session.Character, split);

            Assert.AreEqual(new KillExperienceSplit(800, 0, 0), split);
            Assert.AreEqual((0L, 0L), (pet.Experience, partner.Experience));
        }

        [TestMethod]
        public async Task AGainSmallerThanTheBarCarriesTheRestOver()
        {
            var pet = AddPet();
            pet.Experience = _curve.GetPetExperience(10) - 10;

            await _service.AddExperienceAsync(_session.Character, pet, 25);

            Assert.AreEqual(11, pet.Level);
            Assert.AreEqual(15, pet.Experience);
        }

        [TestMethod]
        public async Task AGainWorthAWholeBarReplacesWhatTheBarHeld()
        {
            var pet = AddPet();
            pet.Experience = 100;

            await _service.AddExperienceAsync(_session.Character, pet, _curve.GetPetExperience(10) + _curve.GetPetExperience(11) + 7);

            Assert.AreEqual(12, pet.Level, "one gain can be worth several levels");
            Assert.AreEqual(7, pet.Experience);
        }

        [TestMethod]
        public async Task ABlessingOnTheOwnerAddsItsShareOfMateExperience()
        {
            var card = new CardDto { CardId = 122, Duration = 6001, MateExperienceBonus = 100 };
            World.Freeze<Mock<ICardCatalog>>().Setup(c => c.GetCard(card.CardId)).Returns(card);
            var buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(buffs);
            _service = World.Create<MateProgressionService>();
            await buffs.ApplyStaticAsync(_session.Character, card, [], Duration.FromHours(1));
            var pet = AddPet();

            await _service.AddKillExperienceAsync(_session.Character, new KillExperienceSplit(95, 5, 0));

            Assert.AreEqual(10, pet.Experience);
        }

        [TestMethod]
        public async Task APetLeftAtHomeGainsNothing()
        {
            var pet = AddPet(isTeamMember: false);

            await _service.AddKillExperienceAsync(_session.Character, new KillExperienceSplit(95, 5, 0));

            Assert.AreEqual(0, pet.Experience);
        }

        [TestMethod]
        public async Task FillingTheBarLevelsUpAndRefills()
        {
            var pet = AddPet();
            pet.Hp = 1;
            var bar = _curve.GetPetExperience(10);

            await _service.AddExperienceAsync(_session.Character, pet, bar + 3);

            Assert.AreEqual(11, pet.Level);
            Assert.AreEqual(3, pet.Experience);
            Assert.AreEqual(_curve.GetPetExperience(11), pet.XpLoad);
            Assert.AreEqual(pet.MaxHp, pet.Hp);
        }

        [TestMethod]
        public async Task APartnerUsesThePartnerCurve()
        {
            var partner = AddPartner();

            await _service.AddExperienceAsync(_session.Character, partner, _curve.GetPetExperience(10));

            Assert.AreEqual(10, partner.Level, "a partner's bar is four times a pet's");
        }

        [TestMethod]
        public async Task AMateStaysBelowItsOwner()
        {
            var pet = AddPet(level: 29);

            await _service.AddExperienceAsync(_session.Character, pet, _curve.GetPetExperience(29) * 3);

            Assert.AreEqual(29, pet.Level);
            Assert.AreEqual(_curve.GetPetExperience(29), pet.Experience, "the bar stays full until the owner levels");
        }

        [TestMethod]
        public async Task TheWindowIsRefreshed()
        {
            var pet = AddPet();

            await _service.AddExperienceAsync(_session.Character, pet, 5);

            Assert.AreEqual(5, _session.LastPackets.OfType<ScpPacket>().Last().Experience);
            Assert.AreEqual(pet.MateTransportId, _session.LastPackets.OfType<ScpPacket>().Last().TransportId);
        }

        [TestMethod]
        public async Task ALevelUpRefillsThePartyBar()
        {
            var pet = AddPet();
            pet.Hp = 1;

            await _service.AddExperienceAsync(_session.Character, pet, _curve.GetPetExperience(10));

            var bar = _session.LastPackets.OfType<PstPacket>().Last();
            Assert.AreEqual(pet.MateTransportId, bar.VisualId);
            Assert.AreEqual(100, bar.HpLeft);
        }
    }
}
