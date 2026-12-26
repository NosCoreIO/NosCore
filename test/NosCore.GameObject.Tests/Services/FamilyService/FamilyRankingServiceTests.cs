//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NodaTime.Testing;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.FamilyService
{
    [TestClass]
    public class FamilyRankingServiceTests
    {
        private readonly FakeClock _clock = new(ServerTime.At(2026, 12, 6, 12, 0));
        private readonly List<FamilyDto> _families = new();
        private readonly List<FamilyCharacterDto> _memberships = new();
        private readonly List<CharacterDto> _characters = new();
        private FamilyRankingService _familyRankingService;
        private FrankStcPacket? _ranking;

        [TestInitialize]
        public void Setup()
        {
            var familyDao = ListDao(_families);
            Mock.Get(familyDao).Setup(s => s.LoadAllAsync()).ReturnsAsync(() => _families);
            _familyRankingService = new FamilyRankingService(familyDao, ListDao(_memberships), ListDao(_characters), _clock);
        }

        private static IDao<T, long> ListDao<T>(List<T> rows) where T : class
        {
            var dao = DaoMock.Create<T, long>();
            dao.Setup(s => s.Where(It.IsAny<Expression<Func<T, bool>>>()))
                .Returns((Expression<Func<T, bool>> p) => (rows.Where(p.Compile()).ToList()).AsAsyncQueryable());
            return dao.Object;
        }

        [TestMethod]
        public async Task TheExperienceRankingOrdersByLevelThenExperience()
        {
            await new Spec("Families rank by level, then by experience, and a tie shares its rank")
                .Given(AFamily_AtLevel_With_Experience, "Alpha", (byte)3, 100)
                .And(AFamily_AtLevel_With_Experience, "Beta", (byte)5, 10)
                .And(AFamily_AtLevel_With_Experience, "Gamma", (byte)3, 100)
                .And(AFamily_AtLevel_With_Experience, "Delta", (byte)3, 50)
                .WhenAsync(AskingForTheRanking_Async, FamilyRankingType.DailyExperience)
                .Then(TheRankingShouldBe_, new[] { "1|Beta|5|10", "2|Alpha|3|100", "2|Gamma|3|100", "4|Delta|3|50" })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheReputationRankingAddsUpEveryMember()
        {
            await new Spec("The reputation ranking adds up the reputation of every member")
                .Given(AFamily_AtLevel_With_Experience, "Alpha", (byte)1, 0)
                .And(AFamily_AtLevel_With_Experience, "Beta", (byte)2, 0)
                .And(_HasAMemberWith_Reputation, "Alpha", 300L)
                .And(_HasAMemberWith_Reputation, "Alpha", 400L)
                .And(_HasAMemberWith_Reputation, "Beta", 500L)
                .WhenAsync(AskingForTheRanking_Async, FamilyRankingType.DailyReputation)
                .Then(TheRankingShouldBe_, new[] { "1|Alpha|1|700", "2|Beta|2|500" })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheRankingNamesTheTabItWasAskedFor()
        {
            await new Spec("The ranking reply names the window tab it fills, so the client lists it there")
                .Given(AFamily_AtLevel_With_Experience, "Alpha", (byte)3, 100)
                .WhenAsync(AskingForTheRanking_Async, FamilyRankingType.DailyReputation)
                .Then(TheRankingTabShouldBe_, FamilyRankingTab.More)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMonthlyTabsListWhatWasEarnedThisMonth()
        {
            await new Spec("The monthly rankings hold the families that earned something this month, by how much")
                .Given(TheFamily_Of_Earned_ExperienceAnd_PvpPointsUntil_, "Alpha", FactionType.Angel, 100, 3, ServerTime.At(2026, 12, 2, 12, 0))
                .And(TheFamily_Of_Earned_ExperienceAnd_PvpPointsUntil_, "Beta", FactionType.Demon, 300, 5, ServerTime.At(2026, 12, 3, 12, 0))
                .And(TheFamily_Of_Earned_ExperienceAnd_PvpPointsUntil_, "Gamma", FactionType.Angel, 0, 0, ServerTime.At(2026, 12, 3, 12, 0))
                .WhenAsync(AskingForTheRanking_Async, FamilyRankingType.CurrentExperience)
                .Then(TheRankingShouldBe_, new[] { "1|Beta|1|300", "2|Alpha|1|100" })
                .WhenAsync(AskingForTheRanking_Async, FamilyRankingType.CurrentAngels)
                .Then(TheRankingShouldBe_, new[] { "1|Alpha|1|3" })
                .WhenAsync(AskingForTheRanking_Async, FamilyRankingType.CurrentDemons)
                .Then(TheRankingShouldBe_, new[] { "1|Beta|1|5" })
                .WhenAsync(AskingForTheRanking_Async, FamilyRankingType.LastMonthExperience)
                .Then(TheRankingShouldBe_, Array.Empty<string>())
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FromFiveOnTheFirstTheMonthMovesToTheMonthlyRankingsTab()
        {
            await new Spec("What a family earned until 5 AM on the first shows as last month's result, older months are gone")
                .Given(TheFamily_Of_Earned_ExperienceAnd_PvpPointsUntil_, "Alpha", FactionType.Angel, 100, 3, ServerTime.At(2026, 12, 1, 4, 59))
                .And(TheFamily_Of_Earned_ExperienceAnd_PvpPointsUntil_, "Beta", FactionType.Demon, 300, 5, ServerTime.At(2026, 11, 1, 5, 0))
                .And(TheFamily_Of_Earned_ExperienceAnd_PvpPointsUntil_, "Gamma", FactionType.Angel, 900, 9, ServerTime.At(2026, 11, 1, 4, 59))
                .WhenAsync(AskingForTheRanking_Async, FamilyRankingType.LastMonthExperience)
                .Then(TheRankingShouldBe_, new[] { "1|Beta|1|300", "2|Alpha|1|100" })
                .WhenAsync(AskingForTheRanking_Async, FamilyRankingType.LastMonthAngels)
                .Then(TheRankingShouldBe_, new[] { "1|Alpha|1|3" })
                .WhenAsync(AskingForTheRanking_Async, FamilyRankingType.LastMonthDemons)
                .Then(TheRankingShouldBe_, new[] { "1|Beta|1|5" })
                .WhenAsync(AskingForTheRanking_Async, FamilyRankingType.CurrentExperience)
                .Then(TheRankingShouldBe_, Array.Empty<string>())
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheCatacombsTabIsEmpty()
        {
            await new Spec("Nothing records the catacombs, so that tab comes back empty")
                .Given(AFamily_AtLevel_With_Experience, "Alpha", (byte)3, 100)
                .WhenAsync(AskingForTheRanking_Async, FamilyRankingType.SpireCatacombs)
                .Then(TheRankingShouldBe_, Array.Empty<string>())
                .ExecuteAsync();
        }

        private void TheFamily_Of_Earned_ExperienceAnd_PvpPointsUntil_(string name, FactionType faction, int experience,
            int pvpPoints, Instant month) => _families.Add(new FamilyDto
        {
            FamilyId = _families.Count + 1,
            Name = name,
            FamilyLevel = 1,
            FamilyFaction = faction,
            MonthlyExperience = experience,
            MonthlyPvpPoints = pvpPoints,
            RankingMonthAt = month,
        });

        private void AFamily_AtLevel_With_Experience(string name, byte level, int experience) => _families.Add(new FamilyDto
        {
            FamilyId = _families.Count + 1,
            Name = name,
            FamilyLevel = level,
            FamilyExperience = experience
        });

        private void _HasAMemberWith_Reputation(string familyName, long reputation)
        {
            var characterId = _characters.Count + 1000;
            _characters.Add(new CharacterDto { CharacterId = characterId, Name = $"c{characterId}", Reput = reputation });
            _memberships.Add(new FamilyCharacterDto
            {
                FamilyId = _families.Single(s => s.Name == familyName).FamilyId,
                CharacterId = characterId
            });
        }

        private async Task AskingForTheRanking_Async(FamilyRankingType type) =>
            _ranking = (await _familyRankingService.GetRankingAsync(type)).GenerateFrank(type);

        private void TheRankingTabShouldBe_(FamilyRankingTab type) => Assert.AreEqual(type, _ranking?.Type);

        private void TheRankingShouldBe_(string[] rows) => CollectionAssert.AreEqual(rows,
            _ranking.NotNull().Entries.NotNull()
                .Select(s => $"{s.NotNull().Rank}|{s.NotNull().FamilyName}|{s.NotNull().FamilyLevel}|{s.NotNull().Value}").ToList());
    }
}
