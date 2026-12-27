//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Core.Encryption;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.Services.CharacterRankingService;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using RankingService = NosCore.GameObject.Services.CharacterRankingService.CharacterRankingService;

namespace NosCore.GameObject.Tests.Services.CharacterRankingService
{
    [TestClass]
    public class CharacterRankingServiceTests
    {
        private TestWorld World;
        private RankingService _service;
        private CharacterRankingBuildService _build;
        private long _nextId = 2000;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _service = World.Create<RankingService>();
            _build = World.Create<CharacterRankingBuildService>();
        }

        [TestMethod]
        public async Task EachListRunsFromTheHighestValueDown()
        {
            await AddAsync("Ann", compliment: 5, reputation: 100, points: 30, pointsLeft: 0);
            await AddAsync("Bob", compliment: 9, reputation: 50, points: 10);
            await AddAsync("Cid", compliment: 1, reputation: 900, points: 20);

            var rankings = await TheDaysRankingsAsync();

            CollectionAssert.AreEqual(new[] { "Bob", "Ann", "Cid" }, rankings.Popularity.Select(c => c.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "Cid", "Ann", "Bob" }, rankings.Reputation.Select(c => c.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "Ann", "Cid", "Bob" }, rankings.CombatPoints.Select(c => c.Name).ToArray());
            Assert.AreEqual(9, rankings.Popularity[0].Score);
            Assert.AreEqual(900, rankings.Reputation[0].Score);
            Assert.AreEqual(30, rankings.CombatPoints[0].Score);
        }

        [TestMethod]
        public async Task AnEntryCarriesTheCharactersLevels()
        {
            var id = await AddAsync("Ann", reputation: 100, level: 88, heroLevel: 12);

            var entry = (await TheDaysRankingsAsync()).Reputation.Single();

            Assert.AreEqual(id, entry.CharacterId);
            Assert.AreEqual(88, entry.Level);
            Assert.AreEqual(12, entry.HeroLevel);
        }

        [TestMethod]
        public async Task ACharacterWithNothingToShowIsNotRanked()
        {
            await AddAsync("Ann", compliment: 0, reputation: 100, points: 0);

            var rankings = await TheDaysRankingsAsync();

            Assert.AreEqual(0, rankings.Popularity.Count);
            Assert.AreEqual(1, rankings.Reputation.Count);
            Assert.AreEqual(0, rankings.CombatPoints.Count);
        }

        [TestMethod]
        public async Task StaffDeletedCharactersAndOtherServersAreLeftOut()
        {
            await AddAsync("Player", reputation: 10);
            await AddAsync("Staff", reputation: 1000, authority: AuthorityType.GameMaster);
            await AddAsync("Banned", reputation: 1000, authority: AuthorityType.Banned);
            await AddAsync("Deleted", reputation: 1000, state: CharacterState.Inactive);
            await AddAsync("Elsewhere", reputation: 1000, otherServer: true);

            CollectionAssert.AreEqual(new[] { "Player" }, (await TheDaysRankingsAsync()).Reputation.Select(c => c.Name).ToArray());
        }

        [TestMethod]
        public async Task EachListStopsAtItsLength()
        {
            for (var i = 1; i <= 120; i++)
            {
                await AddAsync("C" + i, compliment: (short)i, reputation: i, points: i);
            }

            var rankings = await TheDaysRankingsAsync();

            Assert.AreEqual(CharacterRankingBuildService.PopularityPlaces, rankings.Popularity.Count);
            Assert.AreEqual(CharacterRankingBuildService.ReputationPlaces, rankings.Reputation.Count);
            Assert.AreEqual(CharacterRankingBuildService.CombatPointsPlaces, rankings.CombatPoints.Count);
            Assert.AreEqual("C120", rankings.Popularity[0].Name);
        }

        [TestMethod]
        public async Task TheListsChangeOnceADay()
        {
            World.Clock.Reset(ServerTime.At(2026, 12, 10, 12, 0));
            await AddAsync("Ann", reputation: 100);
            Assert.AreEqual(1, (await TheDaysRankingsAsync()).Reputation.Count);

            await AddAsync("Bob", reputation: 200);
            World.Clock.Advance(Duration.FromHours(1));
            Assert.AreEqual(1, (await TheDaysRankingsAsync()).Reputation.Count, "an hour later the list is the one built that day");

            World.Clock.Advance(Duration.FromHours(24));
            CollectionAssert.AreEqual(new[] { "Bob", "Ann" }, (await TheDaysRankingsAsync()).Reputation.Select(c => c.Name).ToArray());
        }

        [TestMethod]
        public async Task AChannelStartedLaterShowsTheSameListsAndPlaces()
        {
            var ann = await AddAsync("Ann", reputation: 100);
            await _build.BuildIfDueAsync();
            await _service.GetRankingsAsync();
            await AddAsync("Bob", reputation: 200);

            await _build.BuildIfDueAsync();
            var restarted = World.Create<RankingService>();

            CollectionAssert.AreEqual((await _service.GetRankingsAsync()).Reputation.ToArray(),
                (await restarted.GetRankingsAsync()).Reputation.ToArray());
            Assert.AreEqual(1, _service.GetReputationPlace(ann));
            Assert.AreEqual(1, restarted.GetReputationPlace(ann));
        }

        [TestMethod]
        public async Task RenewedRankingsAreHandedOutOnce()
        {
            World.Clock.Reset(ServerTime.At(2026, 12, 10, 4, 59));
            await AddAsync("Ann", reputation: 100);
            await _build.BuildIfDueAsync();
            Assert.IsNotNull(await _service.GetRenewedRankingsAsync());
            Assert.IsNull(await _service.GetRenewedRankingsAsync());

            World.Clock.Advance(Duration.FromMinutes(1));
            await _build.BuildIfDueAsync();

            Assert.IsNotNull(await _service.GetRenewedRankingsAsync());
        }

        [TestMethod]
        public async Task OnlyTheLastTwoDaysAreKept()
        {
            World.Clock.Reset(ServerTime.At(2026, 12, 10, 12, 0));
            await AddAsync("Ann", reputation: 100);
            for (var day = 0; day < 4; day++)
            {
                await _build.BuildIfDueAsync();
                World.Clock.Advance(Duration.FromDays(1));
            }

            var places = await World.CharacterRankingPlaceDao.LoadAllAsync();
            Assert.AreEqual(2, places.Select(p => p.CharacterRankingId).Distinct().Count());
            Assert.AreEqual(2, (await World.CharacterRankingDao.LoadAllAsync()).Count);
        }

        [TestMethod]
        public async Task TheListsAreEmptyUntilTheFirstBuild()
        {
            await AddAsync("Ann", reputation: 100);

            Assert.AreEqual(0, (await _service.GetRankingsAsync()).Reputation.Count);
            Assert.IsNull(await _service.GetRenewedRankingsAsync());

            await _build.BuildIfDueAsync();

            Assert.AreEqual(1, (await _service.GetRankingsAsync()).Reputation.Count);
        }

        [TestMethod]
        public async Task PointsFromAPreviousMonthAreNotRanked()
        {
            World.Clock.Reset(Instant.FromUtc(2026, 12, 6, 12, 0));
            await AddAsync("Ann", points: 30, lastAct4Reset: Instant.FromUtc(2026, 11, 20, 12, 0));
            await AddAsync("Bob", points: 10, lastAct4Reset: Instant.FromUtc(2026, 12, 1, 0, 0));

            CollectionAssert.AreEqual(new[] { "Bob" }, (await TheDaysRankingsAsync()).CombatPoints.Select(c => c.Name).ToArray());
        }

        [TestMethod]
        public async Task WhatWasEarnedBeforeFiveOnTheFirstIsNotRanked()
        {
            World.Clock.Reset(ServerTime.At(2026, 12, 6, 12, 0));
            await AddAsync("Ann", compliment: 3, reputation: 30, lastRankingMonth: ServerTime.At(2026, 12, 1, 4, 59));
            await AddAsync("Bob", compliment: 1, reputation: 10, lastRankingMonth: ServerTime.At(2026, 12, 1, 5, 0));

            var rankings = await TheDaysRankingsAsync();

            CollectionAssert.AreEqual(new[] { "Bob" }, rankings.Popularity.Select(c => c.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "Bob" }, rankings.Reputation.Select(c => c.Name).ToArray());
        }

        [TestMethod]
        public async Task ThePacketsCarryTheLists()
        {
            await AddAsync("Ann", compliment: 5, reputation: 100, points: 30, level: 40, heroLevel: 3);

            var rankings = await TheDaysRankingsAsync();
            var popularity = rankings.GeneratePopularityList().SubPackets.NotNull().Single().NotNull();
            var reputation = rankings.GenerateReputationList().SubPackets.NotNull().Single().NotNull();
            var points = rankings.GenerateCombatPointsList().SubPackets.NotNull().Single().NotNull();

            Assert.AreEqual(5, popularity.Compliment);
            Assert.AreEqual("Ann", popularity.CharacterName);
            Assert.AreEqual((byte)40, popularity.Level);
            Assert.AreEqual((byte)3, popularity.HeroLevel);
            Assert.AreEqual(100L, reputation.Reputation);
            Assert.AreEqual(30, points.Act4Points);
        }

        private async Task<CharacterRankings> TheDaysRankingsAsync()
        {
            await _build.BuildIfDueAsync();
            return await World.Create<RankingService>().GetRankingsAsync();
        }

        private async Task<long> AddAsync(string name, short compliment = 0, long reputation = 0, int points = 0,
            byte level = 1, byte heroLevel = 0, AuthorityType authority = AuthorityType.User,
            CharacterState state = CharacterState.Active, bool otherServer = false, Instant? lastAct4Reset = null,
            Instant? lastRankingMonth = null, int? pointsLeft = null)
        {
            var id = _nextId++;
            await World.AccountDao.TryInsertOrUpdateAsync(new AccountDto
            {
                AccountId = id,
                Name = "RankedAccount" + id,
                Password = new Sha512Hasher().Hash("test"),
                Authority = authority
            }).OrThrowAsync();
            await World.CharacterDao.TryInsertOrUpdateAsync(new CharacterDto
            {
                CharacterId = id,
                AccountId = id,
                Name = name,
                Slot = 1,
                MapId = 1,
                State = state,
                Level = level,
                HeroLevel = heroLevel,
                Compliment = compliment,
                MonthlyReputation = reputation,
                RankingMonthAt = lastRankingMonth ?? World.Clock.GetCurrentInstant(),
                Act4Points = pointsLeft ?? points,
                MonthlyAct4Points = points,
                Act4ResetAt = lastAct4Reset ?? World.Clock.GetCurrentInstant(),
                ServerId = (byte)(World.WorldConfiguration.Value.ServerId + (otherServer ? 1 : 0))
            }).OrThrowAsync();
            return id;
        }
    }
}
