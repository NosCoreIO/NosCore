//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SkillService;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using CharacterExperience = NosCore.Algorithm.ExperienceService.ExperienceService;
using FairyExperience = NosCore.Algorithm.FairyExperienceService.FairyExperienceService;
using HeroExperience = NosCore.Algorithm.HeroExperienceService.HeroExperienceService;
using JobExperience = NosCore.Algorithm.JobExperienceService.JobExperienceService;
using SpExperience = NosCore.Algorithm.SpExperienceService.SpExperienceService;

namespace NosCore.GameObject.Tests.Services.ExperienceProgression
{
    [TestClass]
    public class ExperienceProgressionServiceTests
    {
        private readonly CharacterExperience _levels = new();
        private readonly JobExperience _jobLevels = new();
        private readonly HeroExperience _heroLevels = new();
        private readonly SpExperience _spLevels = new();
        private readonly FairyExperience _fairyLevels = new();
        private const short FairyVNum = 274;
        private const short FairyBaseElement = 20;
        private const short FairyMaxElement = 70;
        private SpecialistInstance Specialist;
        private WearableInstance Fairy;
        private TestWorld World;
        private ClientSession Session;
        private Mock<ISkillService> Skills;
        private ExperienceProgressionService Service;
        private readonly List<IPacket> Broadcast = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            var mapSessions = new Mock<ISessionGroup>();
            mapSessions.Setup(s => s.Broadcast(It.IsAny<IPacket[]>()))
                .Callback<IPacket[]>(packets => Broadcast.AddRange(packets))
                .Returns(Task.CompletedTask);
            mapSessions.Setup(s => s.Broadcast(It.IsAny<IPacket[]>(), It.IsAny<ISessionMatcher>()))
                .Callback<IPacket[], ISessionMatcher>((packets, _) => Broadcast.AddRange(packets))
                .Returns(Task.CompletedTask);
            Session.Character.MapInstance.Sessions = mapSessions.Object;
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
        public async Task PlayersNearbySeeTheLevelUp()
        {
            await new Spec("Players nearby see a character level up")
                .Given(TheCharacterIsLevel_, 10)
                .WhenAsync(TheCharacterEarns_Experience, _levels.GetExperience(10))
                .Then(TheMapShouldSeeTheLevelUp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGroupMemberLevellingUpRefreshesTheGroupPanel()
        {
            await new Spec("A group member levelling up refreshes everyone's group panel")
                .GivenAsync(AnotherPlayerIsOnTheMap)
                .And(TheTwoAreGrouped)
                .And(TheCharacterIsLevel_, 10)
                .WhenAsync(TheCharacterEarns_Experience, _levels.GetExperience(10))
                .Then(TheOtherPlayerShouldSeeTheCharacterAtLevel_InTheGroupPanel, 11)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGroupMemberGainingAChampionLevelRefreshesTheGroupPanel()
        {
            await new Spec("A group member gaining a champion level refreshes everyone's group panel")
                .GivenAsync(AnotherPlayerIsOnTheMap)
                .And(TheTwoAreGrouped)
                .And(TheCharacterIsAHeroOfLevel_, 1)
                .WhenAsync(TheCharacterEarns_HeroExperience, _heroLevels.GetHeroExperience(1))
                .Then(TheOtherPlayerShouldSeeTheCharacterAtChampionLevel_InTheGroupPanel, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PlayersNearbySeeAChampionLevelUp()
        {
            await new Spec("Players nearby see a champion level up")
                .Given(TheCharacterIsAHeroOfLevel_, 1)
                .WhenAsync(TheCharacterEarns_HeroExperience, _heroLevels.GetHeroExperience(1))
                .Then(TheMapShouldSeeTheLevelUp)
                .And(TheMapShouldSeeTheLevelUpEffects)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AJobLevelUpLeavesTheGroupPanelAlone()
        {
            await new Spec("A job level up leaves the group panel alone")
                .GivenAsync(AnotherPlayerIsOnTheMap)
                .And(TheTwoAreGrouped)
                .And(TheCharacterIsA_AtJobLevel_, CharacterClassType.Swordsman, 20)
                .WhenAsync(TheCharacterEarns_JobExperience, _jobLevels.GetJobExperience(CharacterClassType.Swordsman, 20))
                .Then(TheOtherPlayerShouldReceiveNoGroupPanel)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReachingTheChampionStartingLevelOpensNoChampionLevelYet()
        {
            await new Spec("Reaching the level champion levels start at does not open them by itself")
                .Given(TheCharacterIsLevel_, 84)
                .WhenAsync(TheCharacterEarns_Experience, _levels.GetExperience(84))
                .Then(TheCharacterShouldBeLevel_With_Experience, 85, 0L)
                .And(TheHeroLevelShouldBe_, 0)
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

        [TestMethod]
        public async Task AnAdventurerReadyToChangeClassIsToldSo()
        {
            await new Spec("An adventurer who reaches the last job level at the class change level is told to change class")
                .Given(TheCharacterIsLevel_, 15)
                .And(TheCharacterIsA_AtJobLevel_, CharacterClassType.Adventurer, 19)
                .WhenAsync(TheCharacterEarns_JobExperience, _jobLevels.GetJobExperience(CharacterClassType.Adventurer, 19))
                .Then(TheJobLevelShouldBe_With_Experience, 20, 0L)
                .And(TheCharacterShouldBeTold_Once, Game18NConstString.LevelForClassChangeReached)
                .And(TheCharacterShouldBeTold_Once, Game18NConstString.MaxJobLevelReached)
                .And(TheCharacterShouldNotBeTold_, Game18NConstString.JobLevelIncreased)
                .And(TheCharacterShouldSee_InTheChat, Game18NConstString.LevelForClassChangeReached)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAdventurerUnderTheClassChangeLevelIsOnlyToldOfTheJobLevel()
        {
            await new Spec("An adventurer under the class change level is only told the job level went up")
                .Given(TheCharacterIsLevel_, 14)
                .And(TheCharacterIsA_AtJobLevel_, CharacterClassType.Adventurer, 19)
                .WhenAsync(TheCharacterEarns_JobExperience, _jobLevels.GetJobExperience(CharacterClassType.Adventurer, 19))
                .Then(TheCharacterShouldBeTold_Once, Game18NConstString.JobLevelIncreased)
                .And(TheCharacterShouldNotBeTold_, Game18NConstString.LevelForClassChangeReached)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheHeroLevelStopsAtNinetyNine()
        {
            await new Spec("The hero level stops at 99 and keeps no experience")
                .Given(TheCharacterIsAHeroOfLevel_, 98)
                .WhenAsync(TheCharacterEarns_HeroExperience, _heroLevels.GetHeroExperience(98) * 3)
                .Then(TheHeroLevelShouldBe_, 99)
                .And(TheHeroExperienceShouldBe_, 0L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATransformedPlayerLevelsTheirSpecialist()
        {
            await new Spec("A transformed player levels the specialist card they wear")
                .Given(TheCharacterWearsASpecialistOfLevel_, 10)
                .And(TheCharacterIsTransformed)
                .And(TheCharacterIsHurt)
                .WhenAsync(TheCharacterEarns_SpecialistExperience, _spLevels.GetSpExperience(10, isSecondarySp: false) + 4)
                .Then(TheSpecialistShouldBeLevel_With_Experience, 11, 4L)
                .And(TheCharacterShouldBeTold_Once, Game18NConstString.SpecialistLevelIncreased)
                .And(TheCharacterShouldNotBeTold_, Game18NConstString.LevelIncreased)
                .And(TheLevelUpShouldBeShownToThePlayerOnly)
                .And(TheCharacterShouldBeFullyHealed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASpecialistLevelUpTeachesTheSkillsItUnlocks()
        {
            await new Spec("A specialist level up while transformed teaches the card skills the new level allows")
                .Given(TheCharacterWearsASpecialistOfLevel_, 10)
                .And(TheCharacterIsTransformed)
                .WhenAsync(TheCharacterEarns_SpecialistExperience, _spLevels.GetSpExperience(10, isSecondarySp: false))
                .Then(TheSkillsOfASpecialistOfLevel_ShouldBeLearned, 11)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUntransformedPlayerDoesNotLevelTheirSpecialist()
        {
            await new Spec("A player who is not transformed earns no specialist experience")
                .Given(TheCharacterWearsASpecialistOfLevel_, 10)
                .WhenAsync(TheCharacterEarns_SpecialistExperience, _spLevels.GetSpExperience(10, isSecondarySp: false) + 4)
                .Then(TheSpecialistShouldBeLevel_With_Experience, 10, 0L)
                .And(OnlyTheExperienceBarShouldBeRefreshed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSpecialistLevelStopsAtNinetyNine()
        {
            await new Spec("A specialist stops at level 99 and keeps no experience")
                .Given(TheCharacterWearsASpecialistOfLevel_, 98)
                .And(TheCharacterIsTransformed)
                .WhenAsync(TheCharacterEarns_SpecialistExperience, _spLevels.GetSpExperience(98, isSecondarySp: false) * 3)
                .Then(TheSpecialistShouldBeLevel_With_Experience, 99, 0L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMaximumLevelSpecialistEarnsNothing()
        {
            await new Spec("A specialist already at level 99 earns nothing")
                .Given(TheCharacterWearsASpecialistOfLevel_, 99)
                .And(TheCharacterIsTransformed)
                .WhenAsync(TheCharacterEarns_SpecialistExperience, 1_000L)
                .Then(TheSpecialistShouldBeLevel_With_Experience, 99, 0L)
                .And(OnlyTheExperienceBarShouldBeRefreshed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFairyGrowsItsElement()
        {
            await new Spec("A worn fairy grows its element without a character level up")
                .Given(TheCharacterWearsAFairyGrownBy_, 30)
                .And(TheCharacterIsHurt)
                .WhenAsync(TheCharacterEarns_FairyExperience, _fairyLevels.GetFairyExperience(FairyBaseElement + 30) + 2)
                .Then(TheFairyShouldBeGrownBy_With_Experience, 31, 2L)
                .And(TheCharacterShouldBeTold_Once, Game18NConstString.HasLevelledUp)
                .And(TheFairyShouldBeNamedIn_, Game18NConstString.HasLevelledUp)
                .And(TheFairyShouldBeRefreshed)
                .And(NoCharacterLevelUpShouldBeAnnounced)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFairyReachingItsMaximumSaysSo()
        {
            await new Spec("A fairy reaching its maximum element says so and keeps the experience left over")
                .Given(TheCharacterWearsAFairyGrownBy_, FairyMaxElement - FairyBaseElement - 1)
                .WhenAsync(TheCharacterEarns_FairyExperience, _fairyLevels.GetFairyExperience(FairyMaxElement - 1) + 517)
                .Then(TheFairyShouldBeGrownBy_With_Experience, FairyMaxElement - FairyBaseElement, 517L)
                .And(TheCharacterShouldBeTold_Once, Game18NConstString.ReachedMaxLeve)
                .And(TheFairyShouldBeNamedIn_, Game18NConstString.ReachedMaxLeve)
                .And(TheCharacterShouldNotBeTold_, Game18NConstString.HasLevelledUp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFullyGrownFairyEarnsNothing()
        {
            await new Spec("A fairy already at its maximum element earns nothing")
                .Given(TheCharacterWearsAFairyGrownBy_, FairyMaxElement - FairyBaseElement)
                .WhenAsync(TheCharacterEarns_FairyExperience, 1_000)
                .Then(TheFairyShouldBeGrownBy_With_Experience, FairyMaxElement - FairyBaseElement, 0L)
                .And(OnlyTheExperienceBarShouldBeRefreshed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FairyExperienceWithoutAFairyIsLost()
        {
            await new Spec("Fairy experience earned without a fairy is lost")
                .WhenAsync(TheCharacterEarns_FairyExperience, 1_000)
                .Then(OnlyTheExperienceBarShouldBeRefreshed)
                .ExecuteAsync();
        }

        private void TheCharacterWearsASpecialistOfLevel_(int level)
        {
            var card = World.InventoryService
                .AddItemToPocket(Session.Character, InventoryItemInstance.Create(World.GenerateItemProvider().Create(912, 1), Session.Character.CharacterId)).NotNull()
                .First();
            card.Type = NoscorePocketType.Wear;
            card.Slot = (byte)EquipmentType.Sp;
            Specialist = (SpecialistInstance)card.ItemInstance;
            Specialist.SpLevel = (byte)level;
            Specialist.Xp = 0;
        }

        private void TheCharacterIsTransformed() => Session.Character.Transform();

        private ClientSession Other;

        private async Task AnotherPlayerIsOnTheMap() => Other = await World.CreateSessionAsync();

        private void TheTwoAreGrouped()
        {
            var group = new Group(GroupType.Group, World.SessionGroupFactory);
            group.JoinGroup(Session.Character);
            group.JoinGroup(Other.Character);
            Session.Character.Group = group;
            Other.Character.Group = group;
        }

        private void TheMapShouldSeeTheLevelUp() =>
            Assert.AreEqual(Session.Character.CharacterId, Broadcast.OfType<LevelUpPacket>().Single().CharacterId);

        private void TheMapShouldSeeTheLevelUpEffects() =>
            CollectionAssert.AreEqual(new[] { 6, 198 }, Broadcast.OfType<EffectPacket>().Select(p => (int)p.Id).ToArray());

        private void TheOtherPlayerShouldSeeTheCharacterAtLevel_InTheGroupPanel(int level) =>
            Assert.AreEqual((byte)level, TheCharacterInTheOthersGroupPanel().Level);

        private void TheOtherPlayerShouldSeeTheCharacterAtChampionLevel_InTheGroupPanel(int level) =>
            Assert.AreEqual((byte)level, TheCharacterInTheOthersGroupPanel().HeroLevel);

        private PinitSubPacket TheCharacterInTheOthersGroupPanel() =>
            Other.LastPackets.OfType<PinitPacket>().Last().PinitSubPackets.NotNull()
                .OfType<PinitSubPacket>().Single(p => p.VisualId == Session.Character.CharacterId);

        private void TheOtherPlayerShouldReceiveNoGroupPanel() =>
            Assert.IsFalse(Other.LastPackets.OfType<PinitPacket>().Any());

        private void TheCharacterWearsAFairyGrownBy_(int grown)
        {
            var item = new Item
            {
                VNum = FairyVNum,
                Type = NoscorePocketType.Equipment,
                ItemType = ItemType.Jewelery,
                EquipmentSlot = EquipmentType.Fairy,
                Element = ElementType.Fire,
                ElementRate = FairyBaseElement,
                MaxElementRate = FairyMaxElement,
            };
            Fairy = new WearableInstance(item, new Mock<ILogger<WearableInstance>>().Object, World.LogLanguageLocalizer)
            {
                ElementRate = (short)grown,
                Xp = 0,
            };
            var worn = InventoryItemInstance.Create(Fairy, Session.Character.CharacterId);
            worn.Slot = (short)EquipmentType.Fairy;
            worn.Type = NoscorePocketType.Wear;
            Session.Character.Inventory[worn.ItemInstanceId] = worn;
        }

        private async Task TheCharacterEarns_SpecialistExperience(long experience)
        {
            Session.LastPackets.Clear();
            await Service.AddExperienceAsync(Session.Character, 0, 0, 0, experience, 0);
        }

        private async Task TheCharacterEarns_FairyExperience(int experience)
        {
            Session.LastPackets.Clear();
            await Service.AddExperienceAsync(Session.Character, 0, 0, 0, 0, experience);
        }

        private void TheSpecialistShouldBeLevel_With_Experience(int level, long experience)
        {
            Assert.AreEqual((byte)level, Specialist.SpLevel);
            Assert.AreEqual(experience, Specialist.Xp ?? 0);
        }

        private void TheFairyShouldBeGrownBy_With_Experience(int grown, long experience)
        {
            Assert.AreEqual((short)grown, Fairy.ElementRate);
            Assert.AreEqual(experience, Fairy.Xp ?? 0);
        }

        private void TheFairyShouldBeRefreshed() =>
            Assert.AreEqual(FairyBaseElement + Fairy.ElementRate, Session.LastPackets.OfType<PairyPacket>().Single().ElementRate);

        private void NoCharacterLevelUpShouldBeAnnounced()
        {
            Assert.IsFalse(Session.LastPackets.OfType<LevelUpPacket>().Any());
            Assert.AreEqual(1, Session.Character.Hp);
        }

        private void TheCharacterShouldSee_InTheChat(Game18NConstString message) =>
            Assert.IsTrue(Session.LastPackets.OfType<SayiPacket>().Any(p => p.Message == message));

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
            Assert.AreEqual(Session.Character.CharacterId, Broadcast.OfType<LevelUpPacket>().Single().CharacterId);
            Assert.IsInstanceOfType<LevPacket>(Session.LastPackets.Last());
        }

        private void TheLevelUpShouldBeShownToThePlayerOnly()
        {
            Assert.AreEqual(Session.Character.CharacterId, Session.LastPackets.OfType<LevelUpPacket>().Single().CharacterId);
            Assert.IsFalse(Broadcast.OfType<LevelUpPacket>().Any());
            Assert.IsInstanceOfType<LevPacket>(Session.LastPackets.Last());
        }

        private void TheCharacterShouldBeTold_Once(Game18NConstString message) =>
            Assert.AreEqual(1, Session.LastPackets.OfType<MsgiPacket>().Count(p => p.Message == message));

        private void TheFairyShouldBeNamedIn_(Game18NConstString message) =>
            PacketAssert.AreEqual(I18NPackets.Msgi(MessageType.Default, message, 2, (int)FairyVNum),
                Session.LastPackets.OfType<MsgiPacket>().Single(p => p.Message == message));

        private void TheCharacterShouldNotBeTold_(Game18NConstString message) =>
            Assert.IsFalse(Session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == message));

        private void TheCharacterShouldBeFullyHealed()
        {
            Assert.AreEqual(Session.Character.MaxHp, Session.Character.Hp);
            Assert.AreEqual(Session.Character.MaxMp, Session.Character.Mp);
        }

        private void TheSkillsOfASpecialistOfLevel_ShouldBeLearned(int level)
        {
            var characterId = Session.Character.CharacterId;
            Skills.Verify(s => s.LearnSpecialistSkillsAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == characterId),
                Specialist.Item.Morph, (byte)level), Times.Once);
        }

        private void TheClassSkillsShouldBeLearned()
        {
            var characterId = Session.Character.CharacterId;
            Skills.Verify(s => s.LearnAdventurerSkillsAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == characterId), true), Times.Once);
        }
    }
}
