//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using CharacterExperience = NosCore.Algorithm.ExperienceService.ExperienceService;
using HeroExperience = NosCore.Algorithm.HeroExperienceService.HeroExperienceService;
using JobExperience = NosCore.Algorithm.JobExperienceService.JobExperienceService;

namespace NosCore.GameObject.Tests.Services.ExperienceProgression
{
    [TestClass]
    public class ExperienceProgressionServiceTests
    {
        private readonly CharacterExperience _levels = new();
        private readonly JobExperience _jobLevels = new();
        private readonly HeroExperience _heroLevels = new();
        private TestWorld World;
        private ClientSession Session;
        private Mock<ISkillService> Skills;
        private ExperienceProgressionService Service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Skills = World.Freeze<Mock<ISkillService>>();
            Service = World.Create<ExperienceProgressionService>();
        }

        [TestMethod]
        public async Task ExperienceShortOfTheNextLevelOnlyFillsTheBar()
        {
            await new Spec("Experience short of the next level only fills the bar")
                .Given(TheCharacterIsLevel_, 10)
                .WhenAsync(TheCharacterEarns_Experience, 5L)
                .Then(TheCharacterShouldBeLevel_With_Experience, 10, 5L)
                .And(OnlyTheExperienceBarShouldBeRefreshed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABigGrantCarriesOverSeveralLevels()
        {
            await new Spec("A big grant carries over several levels")
                .Given(TheCharacterIsLevel_, 10)
                .And(TheCharacterIsHurt)
                .WhenAsync(TheCharacterEarns_Experience, (long)(_levels.GetExperience(10) + _levels.GetExperience(11) + 7))
                .Then(TheCharacterShouldBeLevel_With_Experience, 12, 7L)
                .And(TheCharacterShouldBeTold_Once, Game18NConstString.LevelIncreased)
                .And(TheLevelUpShouldBeAnnounced)
                .And(TheCharacterShouldBeFullyHealed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReachingLevelEightyEightUnlocksTheHeroLevel()
        {
            await new Spec("Reaching level 88 unlocks the hero level")
                .Given(TheCharacterIsLevel_, 87)
                .WhenAsync(TheCharacterEarns_Experience, _levels.GetExperience(87))
                .Then(TheHeroLevelShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMaximumLevelKeepsNoExperience()
        {
            await new Spec("The maximum level keeps no experience")
                .Given(TheCharacterIsLevel_, 98)
                .WhenAsync(TheCharacterEarns_Experience, _levels.GetExperience(98) * 3)
                .Then(TheCharacterShouldBeLevel_With_Experience, 99, 0L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAdventurerStopsAtJobLevelTwenty()
        {
            await new Spec("An adventurer stops at job level 20")
                .Given(TheCharacterIsA_AtJobLevel_, CharacterClassType.Adventurer, 19)
                .WhenAsync(TheCharacterEarns_JobExperience, 100_000_000L)
                .Then(TheJobLevelShouldBe_With_Experience, 20, 0L)
                .And(TheCharacterShouldBeTold_Once, Game18NConstString.JobLevelIncreased)
                .And(TheClassSkillsShouldBeLearned)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AClassedCharacterGoesPastJobLevelTwenty()
        {
            await new Spec("A classed character goes past job level 20")
                .Given(TheCharacterIsA_AtJobLevel_, CharacterClassType.Swordsman, 20)
                .WhenAsync(TheCharacterEarns_JobExperience, _jobLevels.GetJobExperience(CharacterClassType.Swordsman, 20) + 3)
                .Then(TheJobLevelShouldBe_With_Experience, 21, 3L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task HeroExperienceIsLostBeforeTheHeroLevelIsUnlocked()
        {
            await new Spec("Hero experience is lost before the hero level is unlocked")
                .Given(TheCharacterIsLevel_, 50)
                .WhenAsync(TheCharacterEarns_HeroExperience, 1_000_000L)
                .Then(TheHeroLevelShouldBe_, 0)
                .And(TheHeroExperienceShouldBe_, 0L)
                .And(OnlyTheExperienceBarShouldBeRefreshed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHeroLevelUpIsAnnounced()
        {
            await new Spec("A hero level up is announced")
                .Given(TheCharacterIsAHeroOfLevel_, 1)
                .WhenAsync(TheCharacterEarns_HeroExperience, _heroLevels.GetHeroExperience(1))
                .Then(TheHeroLevelShouldBe_, 2)
                .And(TheCharacterShouldBeTold_Once, Game18NConstString.HeroLevelIncreased)
                .And(TheCharacterShouldNotBeTold_, Game18NConstString.LevelIncreased)
                .ExecuteAsync();
        }

        private void TheCharacterIsLevel_(int level)
        {
            Session.Character.Level = (byte)level;
            Session.Character.LevelXp = 0;
        }

        private void TheCharacterIsHurt()
        {
            Session.Character.Hp = 1;
            Session.Character.Mp = 1;
        }

        private void TheCharacterIsA_AtJobLevel_(CharacterClassType type, int jobLevel)
        {
            Session.Character.Class = type;
            Session.Character.JobLevel = (byte)jobLevel;
            Session.Character.JobLevelXp = 0;
        }

        private void TheCharacterIsAHeroOfLevel_(int heroLevel)
        {
            Session.Character.Level = 90;
            Session.Character.HeroLevel = (byte)heroLevel;
            Session.Character.HeroLevelXp = 0;
        }

        private async Task TheCharacterEarns_Experience(long experience)
        {
            Session.LastPackets.Clear();
            await Service.AddExperienceAsync(Session.Character, experience, 0, 0, 0, 0);
        }

        private async Task TheCharacterEarns_JobExperience(long experience)
        {
            Session.LastPackets.Clear();
            await Service.AddExperienceAsync(Session.Character, 0, experience, 0, 0, 0);
        }

        private async Task TheCharacterEarns_HeroExperience(long experience)
        {
            Session.LastPackets.Clear();
            await Service.AddExperienceAsync(Session.Character, 0, 0, experience, 0, 0);
        }

        private void TheCharacterShouldBeLevel_With_Experience(int level, long experience)
        {
            Assert.AreEqual((byte)level, Session.Character.Level);
            Assert.AreEqual(experience, Session.Character.LevelXp);
        }

        private void TheJobLevelShouldBe_With_Experience(int level, long experience)
        {
            Assert.AreEqual((byte)level, Session.Character.JobLevel);
            Assert.AreEqual(experience, Session.Character.JobLevelXp);
        }

        private void TheHeroLevelShouldBe_(int level) => Assert.AreEqual((byte)level, Session.Character.HeroLevel);

        private void TheHeroExperienceShouldBe_(long experience) => Assert.AreEqual(experience, Session.Character.HeroLevelXp);

        private void OnlyTheExperienceBarShouldBeRefreshed()
        {
            Assert.AreEqual(1, Session.LastPackets.OfType<LevPacket>().Count());
            Assert.IsFalse(Session.LastPackets.OfType<LevelUpPacket>().Any());
            Assert.IsFalse(Session.LastPackets.OfType<MsgiPacket>().Any());
        }

        private void TheLevelUpShouldBeAnnounced()
        {
            Assert.AreEqual(Session.Character.CharacterId, Session.LastPackets.OfType<LevelUpPacket>().Single().CharacterId);
            Assert.IsInstanceOfType<LevPacket>(Session.LastPackets.Last());
        }

        private void TheCharacterShouldBeTold_Once(Game18NConstString message) =>
            Assert.AreEqual(1, Session.LastPackets.OfType<MsgiPacket>().Count(p => p.Message == message));

        private void TheCharacterShouldNotBeTold_(Game18NConstString message) =>
            Assert.IsFalse(Session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == message));

        private void TheCharacterShouldBeFullyHealed()
        {
            Assert.AreEqual(Session.Character.MaxHp, Session.Character.Hp);
            Assert.AreEqual(Session.Character.MaxMp, Session.Character.Mp);
        }

        private void TheClassSkillsShouldBeLearned()
        {
            var characterId = Session.Character.CharacterId;
            Skills.Verify(s => s.LearnClassSkillsAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == characterId), true), Times.Once);
        }
    }
}
