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
using NosCore.GameObject.Services.SkillService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.SkillService
{
    [TestClass]
    public class PassiveTomeBonusTests
    {
        private TestWorld World;
        private ClientSession _session;
        private ExperienceBonusService _bonus;

        private static readonly SkillDto PrimordialHistory = new() { SkillVNum = 104, SkillType = 0, CastId = 29 };

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            var catalog = World.Freeze<Mock<INpcCombatCatalog>>();
            catalog.Setup(c => c.GetSkillBCards(It.IsAny<short>())).Returns(Array.Empty<BCardDto>());
            catalog.Setup(c => c.GetSkillBCards(105)).Returns(new[]
            {
                new BCardDto { SkillVNum = 105, Type = BCardEffect.NoExperience.Type(), SubType = BCardEffect.NoExperience.SubType() }
            });
            catalog.Setup(c => c.GetSkillBCards(104)).Returns(new[]
            {
                new BCardDto
                {
                    SkillVNum = 104, Type = BCardEffect.ItemExpIncreased.Type(),
                    SubType = BCardEffect.ItemExpIncreased.SubType(), FirstData = 5
                }
            });
            World.UseReal<IPassiveSkillService, PassiveSkillService>();
            _bonus = World.Create<ExperienceBonusService>();
        }

        [TestMethod]
        public void AnExperienceTomeRaisesTheExperienceEarned()
        {
            var before = _bonus.GetBonus(_session.Character).Experience;

            _session.Character.Skills[PrimordialHistory.SkillVNum] =
                new CharacterSkill { SkillVNum = PrimordialHistory.SkillVNum, Skill = PrimordialHistory };

            Assert.AreEqual(before + 5, _bonus.GetBonus(_session.Character).Experience);
        }

        [TestMethod]
        public void ANoExperienceCardStopsEveryKindOfExperienceButNotReputation()
        {
            var skill = new SkillDto { SkillVNum = 105, SkillType = 0, CastId = 30 };
            _session.Character.Skills[skill.SkillVNum] = new CharacterSkill { SkillVNum = skill.SkillVNum, Skill = skill };

            var bonus = _bonus.GetBonus(_session.Character);

            Assert.AreEqual(0, bonus.ApplyToExperience(100));
            Assert.AreEqual(0, bonus.ApplyToJobExperience(100));
            Assert.AreEqual(0, bonus.ApplyToHeroExperience(100));
            Assert.AreEqual(100, bonus.ApplyToReputation(100));
        }
    }
}