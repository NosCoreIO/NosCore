//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.HeroExperienceService;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Family;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Tests.Shared;
using SpecLight;
using Wolverine;
using CharacterExperience = NosCore.Algorithm.ExperienceService.ExperienceService;

namespace NosCore.GameObject.Tests.Services.FamilyService
{
    [TestClass]
    public class FamilyMemberLevelUpTests
    {
        private const long FamilyId = 42;

        private readonly CharacterExperience _curve = new();
        private TestWorld World;
        private ClientSession _session;
        private Mock<IMessageBus> _bus;
        private ExperienceProgressionService _service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _bus = World.Freeze<Mock<IMessageBus>>();
            _service = World.Create<ExperienceProgressionService>();
        }

        [TestMethod]
        public async Task AMemberWhoLevelsUpTellsTheFamily()
        {
            await new Spec("A family member who gains a level reports the levels passed to the family")
                .Given(TheCharacterIsInAFamily)
                .And(TheCharacterIsOneExperienceShortOfLeavingLevel_, 29)
                .WhenAsync(TheCharacterEarns_Experience, 1L)
                .Then(TheFamilyShouldBeToldTheMemberWentFromLevel_To_, 29, 30)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SeveralLevelsAtOnceAreReportedTogether()
        {
            await new Spec("Experience that carries a member over several levels reports the first and the last")
                .Given(TheCharacterIsInAFamily)
                .And(TheCharacterIsOneExperienceShortOfLeavingLevel_, 29)
                .WhenAsync(TheCharacterEarns_Experience, 1 + _curve.GetExperience(30))
                .Then(TheFamilyShouldBeToldTheMemberWentFromLevel_To_, 29, 31)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberWhoStaysOnTheSameLevelTellsNothing()
        {
            await new Spec("Experience that does not fill the bar reports nothing to the family")
                .Given(TheCharacterIsInAFamily)
                .And(TheCharacterIsOneExperienceShortOfLeavingLevel_, 29)
                .WhenAsync(TheCharacterEarns_Experience, 0L)
                .Then(NoFamilyShouldBeTold)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SomeoneWithoutAFamilyTellsNothing()
        {
            await new Spec("A character without a family levels up without reporting to any family")
                .Given(TheCharacterIsOneExperienceShortOfLeavingLevel_, 29)
                .WhenAsync(TheCharacterEarns_Experience, 1L)
                .Then(NoFamilyShouldBeTold)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberWhoGainsAChampionLevelTellsTheFamily()
        {
            TheCharacterIsInAFamily();
            _session.Character.HeroLevel = 9;

            await _service.AddExperienceAsync(_session.Character, 0, 0, new HeroExperienceService().GetHeroExperience(9), 0, 0);

            var (id, name, level) = (_session.Character.CharacterId, _session.Character.Name, _session.Character.Level);
            _bus.Verify(b => b.PublishAsync(new FamilyMemberLevelledUpEvent(FamilyId, id, name, level, level, 9, 10, false),
                It.IsAny<DeliveryOptions?>()), Times.Once);
        }

        [TestMethod]
        [DataRow(29, 30, 0, 0, 1, 0, DisplayName = "a level")]
        [DataRow(90, 90, 9, 10, 0, 1, DisplayName = "a champion level")]
        [DataRow(90, 91, 9, 10, 1, 1, DisplayName = "both")]
        public async Task TheFamilyIsToldOfTheKindOfLevelGained(int previous, int level, int previousHero, int hero, int levels, int championLevels)
        {
            var contribution = World.Freeze<Mock<IFamilyContributionService>>();

            await World.Create<FamilyMemberLevelledUpHandler>().Handle(new FamilyMemberLevelledUpEvent(FamilyId, 1, "Kin",
                (byte)previous, (byte)level, (byte)previousHero, (byte)hero, true));

            contribution.Verify(s => s.CharacterLevelledUpAsync(FamilyId, 1, "Kin", (byte)previous, (byte)level, true), Times.Exactly(levels));
            contribution.Verify(s => s.ChampionLevelledUpAsync(FamilyId, "Kin", (byte)previousHero, (byte)hero), Times.Exactly(championLevels));
        }

        [TestMethod]
        [DataRow(true, 1, DisplayName = "a member")]
        [DataRow(false, 0, DisplayName = "someone who has left the family meanwhile")]
        public async Task OtherChannelsHearTheMembersLevels(bool stillMember, int told)
        {
            if (stillMember)
            {
                TheCharacterIsInAFamily();
            }

            (_session.Character.Level, _session.Character.HeroLevel) = (91, 12);
            var characterId = _session.Character.CharacterId;

            await World.Create<FamilyMemberLevelChangedHandler>().Handle(new FamilyMemberLevelChangedEvent(characterId));

            World.Freeze<Mock<IPubSubHub>>().Verify(h => h.SendMessageAsync(It.Is<FamilyMemberLevelData>(d => d.FamilyId == FamilyId
                && d.CharacterId == characterId && d.Level == 91 && d.HeroLevel == 12)), Times.Exactly(told));
        }

        private void TheCharacterIsInAFamily() =>
            _session.Character.Family = new Family { FamilyId = FamilyId, Name = "Testers", MaxSize = 50 };

        private void TheCharacterIsOneExperienceShortOfLeavingLevel_(int level)
        {
            _session.Character.Level = (byte)level;
            _session.Character.LevelXp = _curve.GetExperience((byte)level) - 1;
        }

        private Task TheCharacterEarns_Experience(long experience) =>
            _service.AddExperienceAsync(_session.Character, experience, 0, 0, 0, 0);

        private void TheFamilyShouldBeToldTheMemberWentFromLevel_To_(int previous, int level)
        {
            var characterId = _session.Character.CharacterId;
            var name = _session.Character.Name;
            _bus.Verify(b => b.PublishAsync(new FamilyMemberLevelledUpEvent(FamilyId, characterId, name, (byte)previous, (byte)level, 0, 0, false),
                It.IsAny<DeliveryOptions?>()), Times.Once);
        }

        private void NoFamilyShouldBeTold() =>
            _bus.Verify(b => b.PublishAsync(It.IsAny<FamilyMemberLevelledUpEvent>(), It.IsAny<DeliveryOptions?>()), Times.Never);
    }
}
