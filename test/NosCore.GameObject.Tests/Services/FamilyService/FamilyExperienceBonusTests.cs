//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.FamilyService
{
    [TestClass]
    public class FamilyExperienceBonusTests
    {
        private TestWorld World;
        private ClientSession _session;
        private ExperienceBonusService _bonus;
        private ExperienceBonus _before;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            World.Freeze<Mock<INpcCombatCatalog>>()
                .Setup(c => c.GetSkillBCards(It.IsAny<short>())).Returns(Array.Empty<BCardDto>());
            World.UseReal<IPassiveSkillService, PassiveSkillService>();
            _bonus = World.Create<ExperienceBonusService>();
        }

        [TestMethod]
        public void AFamilyChampionXpBoostRaisesTheChampionExperienceEarned()
        {
            new Spec("A member of a family that won Champion XP Boost earns 3% more champion experience, and no more experience")
                .Given(TheBonusesAreRead)
                .When(TheFamilyCarries_Of_, BCardEffect.IncreaseHeroXpReceived, 3)
                .Then(TheChampionExperienceBonusShouldBeRaisedBy_, 3)
                .And(TheExperienceBonusShouldBeUnchanged)
                .Execute();
        }

        private void TheBonusesAreRead() => _before = _bonus.GetBonus(_session.Character);

        private void TheFamilyCarries_Of_(BCardEffect effect, int value) =>
            _session.Character.Family = new Family
            {
                FamilyId = 1, Name = "Testers",
                BonusBCards = [new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = value }],
            };

        private void TheChampionExperienceBonusShouldBeRaisedBy_(int percent) =>
            Assert.AreEqual(_before.HeroExperience + percent, _bonus.GetBonus(_session.Character).HeroExperience);

        private void TheExperienceBonusShouldBeUnchanged() =>
            Assert.AreEqual(_before.Experience, _bonus.GetBonus(_session.Character).Experience);
    }
}
