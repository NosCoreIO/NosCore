//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class SkillCastServiceTests
    {
        private TestWorld World;
        private ClientSession _session;
        private BuffService _buffs;
        private readonly Mock<IEquipmentStatsService> _gear = new();
        private SkillCastService _service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.Mp = 1000;
            _gear.Setup(g => g.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            _buffs = World.Create<BuffService>();
            _service = new SkillCastService(World.InventoryService, World.Clock, Effects.Lasting(_gear.Object), Effects.Held(_buffs, _gear.Object), _buffs, new Mock<NosCore.GameObject.Services.BattleService.IRandomProvider>().Object, Mock.Of<NosCore.GameObject.Services.BattleService.INpcCombatCatalog>(c => c.GetSkillBCards(It.IsAny<short>()) == System.Array.Empty<NosCore.Data.StaticEntities.BCardDto>()), World.Create<NosCore.GameObject.Services.SpecialistGaugeService.ISpecialistGaugeService>(), new Mock<NosCore.GameObject.Services.ExtraVitalsService.IExtraVitalsService>().Object, Effects.Terms(_buffs, _gear.Object));
        }

        [TestMethod]
        public void WithoutBonusesTheCooldownIsTheSkillsOwn()
        {
            Assert.AreEqual(Duration.FromSeconds(10), _service.Cooldown(_session.Character, 1, 100, 0, 3));
        }

        [TestMethod]
        public async Task ABuffThatShortensCooldownsShortensIt()
        {
            await _buffs.ApplyPermanentAsync(_session.Character, new CardDto { CardId = 1 },
                [new BCardDto { Type = BCardType.CardType.Morale, SubType = 42, FirstData = 20, CardId = 1 }]);

            Assert.AreEqual(Duration.FromSeconds(8), _service.Cooldown(_session.Character, 1, 100, 0, 3));
        }

        [TestMethod]
        [DataRow(3L, 1200)]
        [DataRow(0L, 1500)]
        public void CooldownCardsLeaveTheBasicAttackAlone(long castId, int milliseconds)
        {
            WearBCards(new BCardDto { Type = BCardType.CardType.Morale, SubType = 42, FirstData = 20 });

            Assert.AreEqual(Duration.FromMilliseconds(milliseconds), _service.Cooldown(_session.Character, 1, 15, 0, castId));
        }

        [TestMethod]
        public void AShortenedCooldownIsRoundedUpToATenth()
        {
            WearBCards(new BCardDto { Type = BCardType.CardType.Morale, SubType = 42, FirstData = 15 });

            Assert.AreEqual(Duration.FromMilliseconds(700), _service.Cooldown(_session.Character, 1, 8, 0, 3));
        }

        [TestMethod]
        public void WornGearThatLengthensCooldownsLengthensIt()
        {
            WearBCards(new BCardDto { Type = BCardType.CardType.Morale, SubType = 41, FirstData = 50 });

            Assert.AreEqual(Duration.FromSeconds(15), _service.Cooldown(_session.Character, 1, 100, 0, 3));
        }

        [TestMethod]
        public void AMagicCooldownCardOnlyReachesMagicSkills()
        {
            WearBCards(new BCardDto { Type = BCardType.CardType.AbsorbedSpirit, SubType = 31, FirstData = 40 });

            Assert.AreEqual(Duration.FromSeconds(14), _service.Cooldown(_session.Character, 1, 100, 2, 3));
            Assert.AreEqual(Duration.FromSeconds(10), _service.Cooldown(_session.Character, 1, 100, 0, 3));
        }

        [TestMethod]
        public async Task AShortenedCooldownLetsTheSkillBeCastSooner()
        {
            WearBCards(new BCardDto { Type = BCardType.CardType.Morale, SubType = 42, FirstData = 50 });
            var skill = Skill(mpCost: 0);
            await _service.SpendAsync(_session.Character, skill, 0);

            World.Clock.Advance(Duration.FromSeconds(6));

            Assert.AreEqual(SkillCastRefusal.None, _service.Check(_session.Character, skill, out _));
        }

        [TestMethod]
        [DataRow(9600, SkillCastRefusal.OnCooldown)]
        [DataRow(9750, SkillCastRefusal.None)]
        public async Task ASkillPressedJustBeforeItsCooldownEndsIsCast(int milliseconds, SkillCastRefusal expected)
        {
            var skill = Skill(mpCost: 0);
            await _service.SpendAsync(_session.Character, skill, 0);

            World.Clock.Advance(Duration.FromMilliseconds(milliseconds));

            Assert.AreEqual(expected, _service.Check(_session.Character, skill, out _));
        }

        [TestMethod]
        public async Task PressingEarlyEveryTimeDoesNotQuickenTheAttacks()
        {
            var skill = Skill(mpCost: 0);
            await _service.SpendAsync(_session.Character, skill, 0);
            World.Clock.Advance(Duration.FromMilliseconds(9750));
            await _service.SpendAsync(_session.Character, skill, 0);

            World.Clock.Advance(Duration.FromMilliseconds(9750));

            Assert.AreEqual(SkillCastRefusal.OnCooldown, _service.Check(_session.Character, skill, out _));
        }

        [TestMethod]
        public async Task ACooldownKeepsTheLengthItHadWhenTheSkillWasCast()
        {
            WearBCards(new BCardDto { Type = BCardType.CardType.Morale, SubType = 42, FirstData = 50 });
            var skill = Skill(mpCost: 0);
            await _service.SpendAsync(_session.Character, skill, 0);
            WearBCards();

            World.Clock.Advance(Duration.FromSeconds(6));

            Assert.AreEqual(SkillCastRefusal.None, _service.Check(_session.Character, skill, out _));
        }

        [TestMethod]
        public void AManaCostIncreaseRaisesTheMpSpent()
        {
            WearBCards(new BCardDto { Type = BCardType.CardType.Casting, SubType = 21, FirstData = 50 });

            _service.Check(_session.Character, Skill(mpCost: 20), out var mpCost);

            Assert.AreEqual(30, mpCost);
        }

        [TestMethod]
        public void ALearnedUpgradeAddsItsManaCost()
        {
            var skill = Skill(mpCost: 20);
            _session.Character.Skills[500] = new CharacterSkill
            {
                Skill = new SkillDto { SkillVNum = 500, UpgradeSkill = skill.Skill?.SkillVNum ?? 0, SkillType = 2, MpCost = 5 },
            };

            _service.Check(_session.Character, skill, out var mpCost);

            Assert.AreEqual(25, mpCost);
        }

        [TestMethod]
        public void AManaCostDecreaseLowersTheMpSpent()
        {
            WearBCards(new BCardDto { Type = BCardType.CardType.Casting, SubType = 22, FirstData = 25 });

            _service.Check(_session.Character, Skill(mpCost: 20), out var mpCost);

            Assert.AreEqual(15, mpCost);
        }

        [TestMethod]
        public async Task SpendingManaShowsTheCasterTheBarItLeaves()
        {
            await _service.SpendAsync(_session.Character, Skill(mpCost: 20), 20);

            Assert.AreEqual(980, _session.LastPackets.OfType<StatPacket>().Single().Mp);
        }

        private void WearBCards(params BCardDto[] bCards) =>
            _gear.Setup(g => g.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None with { BCards = bCards });

        private CharacterSkill Skill(short mpCost) => new()
        {
            CharacterId = _session.Character.CharacterId,
            SkillVNum = 1,
            Skill = new SkillDto { SkillVNum = 1, CastId = 1, MpCost = mpCost, Cooldown = 100 },
        };
    }
}
