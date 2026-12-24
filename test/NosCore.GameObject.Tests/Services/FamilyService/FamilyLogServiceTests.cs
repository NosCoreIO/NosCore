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
using NosCore.Data.Enumerations.Family;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Services.FamilyService;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.FamilyService
{
    [TestClass]
    public class FamilyLogServiceTests
    {
        private const long FamilyId = 3;
        private readonly List<FamilyLogDto> _logs = new();
        private FakeClock _clock;
        private FamilyLogService _service;
        private bool _hasWritten;
        private bool _threw;
        private readonly List<IMessage> _published = new();
        private IReadOnlyList<FamilyLogDto> _history;

        [TestInitialize]
        public void Setup()
        {
            _logs.Clear();
            _published.Clear();
            _clock = new FakeClock(Instant.FromUtc(2026, 11, 8, 12, 0));
            var dao = DaoMock.Create<FamilyLogDto, long>();
            dao.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<FamilyLogDto>()))
                .Callback<FamilyLogDto>(_logs.Add)
                .ReturnsAsync((FamilyLogDto log) => log);
            dao.Setup(s => s.Where(It.IsAny<Expression<Func<FamilyLogDto, bool>>>()))
                .Returns((Expression<Func<FamilyLogDto, bool>> p) => (_logs.Where(p.Compile()).ToList()).AsAsyncQueryable());
            var pubSubHub = new Mock<IPubSubHub>();
            pubSubHub.Setup(s => s.SendMessageAsync(It.IsAny<IMessage>())).Callback<IMessage>(_published.Add).ReturnsAsync(true);
            _service = new FamilyLogService(dao.Object, _clock, pubSubHub.Object);
        }

        [TestMethod]
        public async Task AnEntryStoresItsArgumentsInOrderWithTheCurrentTime()
        {
            await new Spec("An entry keeps its type, its arguments in order and the time it was written")
                .WhenAsync(LoggingThatNewbieJoinedOnHeadsInvite)
                .Then(TheOnlyEntryShouldBe_, FamilyLogType.UserManaged, new[] { "Newbie", "Head", null, null })
                .And(ItShouldBeStampedNow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEntryTellsTheFamilyItsHistoryChanged()
        {
            await new Spec("Writing an entry tells every channel that this family's history changed")
                .WhenAsync(LoggingThatNewbieJoinedOnHeadsInvite)
                .Then(AHistoryChangeShouldBePublishedForTheFamily)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheHistoryIsNewestFirstWithoutWarehouseEntries()
        {
            await new Spec("The history lists the family's own entries newest first and leaves out warehouse entries")
                .Given(AnEntryOfType_For_Written_HoursAgo, FamilyLogType.FamilyManaged, FamilyId, 5)
                .And(AnEntryOfType_For_Written_HoursAgo, FamilyLogType.WareHouseAdded, FamilyId, 1)
                .And(AnEntryOfType_For_Written_HoursAgo, FamilyLogType.UserManaged, FamilyId, 2)
                .And(AnEntryOfType_For_Written_HoursAgo, FamilyLogType.UserManaged, FamilyId + 1, 0)
                .WhenAsync(ReadingTheHistoryAsync)
                .Then(TheHistoryTypesShouldBe_, new[] { FamilyLogType.UserManaged, FamilyLogType.FamilyManaged })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheWarehouseHistoryHoldsOnlyWarehouseEntriesNewestFirst()
        {
            await new Spec("The warehouse history lists deposits and withdrawals newest first and nothing else")
                .Given(AnEntryOfType_For_Written_HoursAgo, FamilyLogType.WareHouseAdded, FamilyId, 5)
                .And(AnEntryOfType_For_Written_HoursAgo, FamilyLogType.UserManaged, FamilyId, 1)
                .And(AnEntryOfType_For_Written_HoursAgo, FamilyLogType.WareHouseRemoved, FamilyId, 2)
                .And(AnEntryOfType_For_Written_HoursAgo, FamilyLogType.WareHouseRemoved, FamilyId + 1, 0)
                .WhenAsync(ReadingTheWarehouseHistoryAsync)
                .Then(TheHistoryTypesShouldBe_, new[] { FamilyLogType.WareHouseRemoved, FamilyLogType.WareHouseAdded })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheHistoryKeepsTheNewestFifty()
        {
            await new Spec("Only the 50 newest entries are listed")
                .Given(_EntriesWrittenAnHourApart, 60)
                .WhenAsync(ReadingTheHistoryAsync)
                .Then(TheHistoryShouldHold_EntriesNewestFirst, 50)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOverlongEntryIsCutToTheColumn()
        {
            await new Spec("A daily message too long for its column is cut instead of failing the write")
                .WhenAsync(LoggingADailyMessageOf_Characters, 300)
                .Then(TheMessageArgumentShouldBe_CharactersLong, 255)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MoreThanFourArgumentsAreRefused()
        {
            await new Spec("An entry has four argument columns, so a fifth argument is a programming error")
                .WhenAsync(LoggingFiveArguments)
                .Then(ItShouldHaveThrown)
                .And(TheHistoryShouldBeEmpty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EveryTenthLevelFromThirtyIsAnnounced()
        {
            await new Spec("Jumping from 29 to 31 announces level 30 only")
                .WhenAsync(LevellingFrom_To_, (byte)29, (byte)31)
                .Then(TheAnnouncedLevelsShouldBe_, new[] { "30" })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LowLevelsAreNotAnnounced()
        {
            await new Spec("Levels up to 20 never reach the family history")
                .WhenAsync(LevellingFrom_To_, (byte)15, (byte)20)
                .Then(TheAnnouncedLevelsShouldBe_, Array.Empty<string>())
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EveryLevelAboveEightyIsAnnounced()
        {
            await new Spec("Every level past 80 is announced")
                .WhenAsync(LevellingFrom_To_, (byte)79, (byte)82)
                .Then(TheAnnouncedLevelsShouldBe_, new[] { "80", "81", "82" })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EveryTenthChampionLevelIsAnnounced()
        {
            await new Spec("Going from champion level 9 to 21 announces champion levels 10 and 20 only")
                .WhenAsync(GainingChampionLevelsFrom_To_, (byte)9, (byte)21)
                .Then(TheChampionLevelsLoggedShouldBe_, new[] { "10", "20" })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADailyMessageSinceTheMorningResetCounts()
        {
            await new Spec("A daily message written when the family's day began means today's is already written")
                .Given(_WroteADailyMessage_MinutesBeforeTheDayBegan, "Head", 0)
                .WhenAsync(CheckingWhether_WroteToday, "Head")
                .Then(ItShouldBe_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADailyMessageFromBeforeTheMorningResetDoesNotCount()
        {
            await new Spec("A daily message written just before the family's day began leaves today's free")
                .Given(_WroteADailyMessage_MinutesBeforeTheDayBegan, "Head", 1)
                .WhenAsync(CheckingWhether_WroteToday, "Head")
                .Then(ItShouldBe_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherMembersDailyMessageDoesNotCount()
        {
            await new Spec("Someone else's daily message, even one whose name starts the same, does not count")
                .Given(_WroteADailyMessage_MinutesBeforeTheDayBegan, "Headless", 0)
                .WhenAsync(CheckingWhether_WroteToday, "Head")
                .Then(ItShouldBe_, false)
                .ExecuteAsync();
        }

        private Task LoggingThatNewbieJoinedOnHeadsInvite() =>
            _service.AddAsync(FamilyId, FamilyLogType.UserManaged, "Newbie", "Head");

        private Task LoggingADailyMessageOf_Characters(int length) =>
            _service.AddAsync(FamilyId, FamilyLogType.DailyMessage, "Head", new string('a', length));

        private Task LevellingFrom_To_(byte previous, byte level) =>
            _service.AddLevelUpsAsync(FamilyId, "Head", previous, level);

        private Task GainingChampionLevelsFrom_To_(byte previous, byte level) =>
            _service.AddChampionLevelUpsAsync(FamilyId, "Head", previous, level);

        private void TheChampionLevelsLoggedShouldBe_(string[] levels) =>
            CollectionAssert.AreEqual(levels, _logs.Where(s => s.FamilyLogType == FamilyLogType.ChampionLevelUp).Select(s => s.SecondArgument).ToArray());

        private void _WroteADailyMessage_MinutesBeforeTheDayBegan(string name, int minutes) => _logs.Add(new FamilyLogDto
        {
            FamilyId = FamilyId,
            FamilyLogType = FamilyLogType.DailyMessage,
            FirstArgument = name,
            SecondArgument = "hello",
            Timestamp = FamilyDay.StartOf(_clock.GetCurrentInstant()) - Duration.FromMinutes(minutes)
        });

        private async Task CheckingWhether_WroteToday(string name) =>
            _hasWritten = await _service.HasWrittenDailyMessageTodayAsync(FamilyId, name);

        private async Task LoggingFiveArguments()
        {
            try
            {
                await _service.AddAsync(FamilyId, FamilyLogType.RightChanged, "a", "b", "c", "d", "e");
            }
            catch (ArgumentOutOfRangeException)
            {
                _threw = true;
            }
        }

        private void TheOnlyEntryShouldBe_(FamilyLogType type, string?[] arguments)
        {
            var log = _logs.Single();
            Assert.AreEqual(FamilyId, log.FamilyId);
            Assert.AreEqual(type, log.FamilyLogType);
            CollectionAssert.AreEqual(arguments, new[] { log.FirstArgument, log.SecondArgument, log.ThirdArgument, log.FourthArgument });
            Assert.IsNull(log.FamilyLogData);
        }

        private void AHistoryChangeShouldBePublishedForTheFamily() =>
            Assert.AreEqual(FamilyId, _published.OfType<FamilyHistoryChangedData>().Single().FamilyId);

        private void AnEntryOfType_For_Written_HoursAgo(FamilyLogType type, long familyId, int hours) => _logs.Add(new FamilyLogDto
        {
            FamilyId = familyId,
            FamilyLogType = type,
            Timestamp = _clock.GetCurrentInstant() - Duration.FromHours(hours)
        });

        private void _EntriesWrittenAnHourApart(int count)
        {
            for (var i = 0; i < count; i++)
            {
                AnEntryOfType_For_Written_HoursAgo(FamilyLogType.LevelUp, FamilyId, i);
            }
        }

        private async Task ReadingTheWarehouseHistoryAsync() => _history = await _service.GetWarehouseHistoryAsync(FamilyId);

        private async Task ReadingTheHistoryAsync() => _history = await _service.GetHistoryAsync(FamilyId);

        private void TheHistoryTypesShouldBe_(FamilyLogType[] types) =>
            CollectionAssert.AreEqual(types, _history.Select(s => s.FamilyLogType).ToList());

        private void TheHistoryShouldHold_EntriesNewestFirst(int count)
        {
            Assert.AreEqual(count, _history.Count);
            Assert.AreEqual(_clock.GetCurrentInstant(), _history[0].Timestamp);
            CollectionAssert.AreEqual(_history.OrderByDescending(s => s.Timestamp).ToList(), _history.ToList());
        }

        private void ItShouldHaveThrown() => Assert.IsTrue(_threw);

        private void TheHistoryShouldBeEmpty() => Assert.IsEmpty(_logs);

        private void ItShouldBeStampedNow() => Assert.AreEqual(_clock.GetCurrentInstant(), _logs.Single().Timestamp);

        private void TheMessageArgumentShouldBe_CharactersLong(int length) => Assert.AreEqual(length, _logs.Single().SecondArgument.NotNull().Length);

        private void TheAnnouncedLevelsShouldBe_(string[] levels)
        {
            Assert.IsTrue(_logs.All(s => s.FamilyLogType == FamilyLogType.LevelUp));
            Assert.IsTrue(_logs.All(s => s.FirstArgument == "Head"));
            CollectionAssert.AreEqual(levels, _logs.Select(s => s.SecondArgument).ToList());
        }

        private void ItShouldBe_(bool expected) => Assert.AreEqual(expected, _hasWritten);
    }
}
