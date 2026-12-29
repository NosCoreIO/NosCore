//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Dao;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.Services.CharacterRankingService;
using NosCore.GameObject.Services.MailService;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Item = NosCore.GameObject.Services.ItemGenerationService.Item.Item;
using RankingService = NosCore.GameObject.Services.CharacterRankingService.CharacterRankingService;

namespace NosCore.GameObject.Tests.Services.CharacterRankingService
{
    [TestClass]
    public class RankingMonthCloseServiceTests
    {
        private const short PopularityBox = 5993;
        private const short ReputationBox = 5994;
        private const short ContributionBox = 5995;

        private static readonly Instant InNovember = ServerTime.At(2026, 11, 20, 12, 0);
        private static readonly Instant AfterTheTurn = ServerTime.At(2026, 12, 1, 5, 0, 30);

        private const long FirstId = 3000;

        private TestWorld World;
        private Mock<IMailService> MailService;

        [TestInitialize]
        public async Task SetupAsync()
        {
            await AServerThatNeverClosedAMonthAsync();
            await CloseAsync();
        }

        private async Task AServerThatNeverClosedAMonthAsync()
        {
            World = await TestWorld.CreateAsync();
            MailService = World.Freeze<Mock<IMailService>>();
            foreach (var box in new[] { PopularityBox, ReputationBox, ContributionBox })
            {
                World.ItemList.Add(new Item { VNum = box, Type = NoscorePocketType.Main });
            }

            World.Clock.Reset(ServerTime.At(2026, 11, 10, 12, 0));
        }

        [TestMethod]
        public async Task EachRankingPaysItsPlacesOneBox()
        {
            for (var i = 1; i <= 101; i++)
            {
                await AddAsync(i, compliment: (short)i, reputation: i, points: i);
            }

            World.Clock.Reset(ServerTime.At(2026, 12, 1, 5, 10));
            await CloseAsync();

            var prizes = await PrizesAsync();
            CollectionAssert.AreEquivalent(new[] { 101, 100, 99 }, prizes[PopularityBox].ToArray());
            CollectionAssert.AreEquivalent(Enumerable.Range(2, 100).ToArray(), prizes[ReputationBox].ToArray());
            CollectionAssert.AreEquivalent(Enumerable.Range(92, 10).ToArray(), prizes[ContributionBox].ToArray());
        }

        [TestMethod]
        public async Task TheMonthIsPaidOnceAndOnlyOnceEveryoneIsSaved()
        {
            await AddAsync(1, reputation: 10);
            World.Clock.Reset(ServerTime.At(2026, 12, 1, 5, 9));
            await CloseAsync();
            Assert.AreEqual(0, (await PrizesAsync()).Count);

            World.Clock.Reset(ServerTime.At(2026, 12, 1, 5, 10));
            await CloseAsync();
            World.Clock.Reset(ServerTime.At(2026, 12, 20, 12, 0));
            await CloseAsync();

            Assert.AreEqual(1, (await PrizesAsync())[ReputationBox].Count());
        }

        [TestMethod]
        public async Task APlayerWhoseNewMonthHasStartedIsPaidForTheLastOne()
        {
            await AddAsync(1, compliment: 1, reputation: 1, points: 1, startedMonthAt: AfterTheTurn,
                lastCompliment: 7, lastReputation: 70, lastPoints: 700);
            await AddAsync(2, compliment: 900, reputation: 900, points: 900, startedMonthAt: AfterTheTurn);

            World.Clock.Reset(ServerTime.At(2026, 12, 1, 5, 10));
            await CloseAsync();

            var prizes = await PrizesAsync();
            Assert.AreEqual(1, prizes[PopularityBox].Single());
            Assert.AreEqual(1, prizes[ReputationBox].Single());
            Assert.AreEqual(1, prizes[ContributionBox].Single());
        }

        [TestMethod]
        public async Task SomeoneAwayForLongerThanTheMonthIsNotPaid()
        {
            await AddAsync(1, compliment: 5, reputation: 5, points: 5, startedMonthAt: ServerTime.At(2026, 10, 20, 12, 0));

            World.Clock.Reset(ServerTime.At(2026, 12, 1, 5, 10));
            await CloseAsync();

            Assert.AreEqual(0, (await PrizesAsync()).Count);
        }

        [TestMethod]
        public async Task TheFirstMonthAServerClosesPaysNothing()
        {
            await AServerThatNeverClosedAMonthAsync();
            await AddAsync(1, reputation: 10);

            World.Clock.Reset(ServerTime.At(2026, 12, 1, 5, 10));
            await CloseAsync();
            Assert.AreEqual(0, (await PrizesAsync()).Count);
        }

        [TestMethod]
        public async Task TheMessengerKeepsShowingTheDaysRankings()
        {
            await AddAsync(1, reputation: 10);
            World.Clock.Reset(ServerTime.At(2026, 12, 1, 5, 10));
            await World.Create<CharacterRankingBuildService>().BuildIfDueAsync();
            await CloseAsync();

            Assert.AreEqual(0, (await World.Create<RankingService>().GetRankingsAsync()).Reputation.Count,
                "the new month has nothing to show, whatever the closed one holds");
        }

        [TestMethod]
        public async Task ThePrizeIsAParcelFromTheGameShownAtOnce()
        {
            var winner = await AddAsync(1, reputation: 10);
            World.Clock.Reset(ServerTime.At(2026, 12, 1, 5, 10));
            await CloseAsync();

            var mail = (await World.MailDao.LoadAllAsync()).Single();
            Assert.AreEqual(winner, mail.ReceiverId);
            Assert.AreEqual(MailSenders.Game, mail.Title);
            MailService.Verify(m => m.ShowStoredMailAsync(mail.MailId), Times.Once);
        }

        [TestMethod]
        public async Task AFailedNotificationDoesNotKeepTheNextWinnerFromSeeingTheirPrize()
        {
            await AddAsync(1, reputation: 20);
            await AddAsync(2, reputation: 10);
            MailService.SetupSequence(m => m.ShowStoredMailAsync(It.IsAny<long>()))
                .ThrowsAsync(new InvalidOperationException())
                .ReturnsAsync(true);
            World.Clock.Reset(ServerTime.At(2026, 12, 1, 5, 10));

            await CloseAsync();

            var prizes = await World.MailDao.LoadAllAsync();
            Assert.AreEqual(2, prizes.Count);
            foreach (var prize in prizes)
            {
                MailService.Verify(m => m.ShowStoredMailAsync(prize.MailId), Times.Once);
            }

            await CloseAsync();
            Assert.AreEqual(2, (await World.MailDao.LoadAllAsync()).Count);
        }

        private Task CloseAsync() => World.Create<RankingMonthCloseService>().CloseIfDueAsync();

        // The number each paid character was added with, by the box they were sent.
        private async Task<ILookup<short, int>> PrizesAsync()
        {
            var items = (await World.ItemInstanceDao.LoadAllAsync()).OfType<IItemInstanceDto>().ToDictionary(i => i.Id, i => i.ItemVNum);
            return (await World.MailDao.LoadAllAsync()).ToLookup(m => items[m.ItemInstanceId.GetValueOrDefault()], m => (int)(m.ReceiverId - FirstId));
        }

        private async Task<long> AddAsync(int number, short compliment = 0, long reputation = 0, int points = 0,
            Instant? startedMonthAt = null, short lastCompliment = 0, long lastReputation = 0, int lastPoints = 0)
        {
            var id = FirstId + number;
            await World.AccountDao.TryInsertOrUpdateAsync(new AccountDto
            {
                AccountId = id,
                Name = "PaidAccount" + id,
                Password = "test",
                Authority = AuthorityType.User
            }).OrThrowAsync();
            await World.CharacterDao.TryInsertOrUpdateAsync(new CharacterDto
            {
                CharacterId = id,
                AccountId = id,
                Name = "Player" + number,
                Slot = 1,
                MapId = 1,
                State = CharacterState.Active,
                Level = 1,
                Compliment = compliment,
                MonthlyReputation = reputation,
                MonthlyAct4Points = points,
                LastMonthCompliment = lastCompliment,
                LastMonthReputation = lastReputation,
                LastMonthAct4Points = lastPoints,
                RankingMonthAt = startedMonthAt ?? InNovember,
                Act4ResetAt = startedMonthAt ?? InNovember,
                ServerId = World.WorldConfiguration.Value.ServerId
            }).OrThrowAsync();
            return id;
        }
    }
}
