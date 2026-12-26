//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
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
            _familyRankingService = new FamilyRankingService(familyDao, ListDao(_memberships), ListDao(_characters));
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
                .WhenAsync(AskingForTheRanking_Async, FamilyRankingType.CurrentExperience)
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
        public async Task AMonthlyTabIsEmpty()
        {
            await new Spec("Nothing records monthly experience, so that tab comes back empty rather than wrong")
                .Given(AFamily_AtLevel_With_Experience, "Alpha", (byte)3, 100)
                .WhenAsync(AskingForTheRanking_Async, FamilyRankingType.LastMonthExperience)
                .Then(TheRankingShouldBe_, Array.Empty<string>())
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheDailyExperienceTabListsTheSameOrderAsTheCurrentOne()
        {
            await new Spec("The More tab's FXP ranking orders families like the Current tab")
                .Given(AFamily_AtLevel_With_Experience, "Alpha", (byte)3, 100)
                .And(AFamily_AtLevel_With_Experience, "Beta", (byte)5, 10)
                .WhenAsync(AskingForTheRanking_Async, FamilyRankingType.DailyExperience)
                .Then(TheRankingShouldBe_, new[] { "1|Beta|5|10", "2|Alpha|3|100" })
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(FamilyRankingType.CurrentAngels)]
        [DataRow(FamilyRankingType.CurrentDemons)]
        [DataRow(FamilyRankingType.LastMonthExperience)]
        [DataRow(FamilyRankingType.LastMonthAngels)]
        [DataRow(FamilyRankingType.LastMonthDemons)]
        [DataRow(FamilyRankingType.SpireCatacombs)]
        public async Task AnUntrackedTabIsEmpty(FamilyRankingType tab)
        {
            await new Spec("Nothing records PvP points, last month's results or the catacombs, so those tabs come back empty")
                .Given(AFamily_AtLevel_With_Experience, "Alpha", (byte)3, 100)
                .WhenAsync(AskingForTheRanking_Async, tab)
                .Then(TheRankingShouldBe_, Array.Empty<string>())
                .ExecuteAsync();
        }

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
