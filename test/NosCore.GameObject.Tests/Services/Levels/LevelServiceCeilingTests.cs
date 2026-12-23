//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using Experience = NosCore.Algorithm.ExperienceService.ExperienceService;
using HeroExperience = NosCore.Algorithm.HeroExperienceService.HeroExperienceService;
using JobExperience = NosCore.Algorithm.JobExperienceService.JobExperienceService;

namespace NosCore.GameObject.Tests.Services.Levels
{
    [TestClass]
    public class LevelServiceCeilingTests
    {
        private TestWorld World;
        private ClientSession _session;
        private LevelService _levelService;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _levelService = World.Create<LevelService>();
        }

        [TestMethod]
        public async Task ALevelPastTheTableStopsAtTheMaximumLevel()
        {
            await _levelService.SetLevelAsync(_session.Character, byte.MaxValue);

            Assert.AreEqual(new Experience().MaxLevel, _session.Character.Level);
        }

        [TestMethod]
        [DataRow(CharacterClassType.Adventurer)]
        [DataRow(CharacterClassType.Swordsman)]
        public async Task AJobLevelPastTheTableStopsAtTheMaximumJobLevel(CharacterClassType characterClass)
        {
            _session.Character.Class = characterClass;

            await _levelService.SetJobLevelAsync(_session.Character, byte.MaxValue);

            Assert.AreEqual(new JobExperience().GetMaxLevel(characterClass), _session.Character.JobLevel);
        }

        [TestMethod]
        public async Task AHeroLevelPastTheTableStopsAtTheMaximumHeroLevel()
        {
            await _levelService.SetHeroLevelAsync(_session.Character, byte.MaxValue);

            Assert.AreEqual(new HeroExperience().MaxLevel, _session.Character.HeroLevel);
        }
    }
}
