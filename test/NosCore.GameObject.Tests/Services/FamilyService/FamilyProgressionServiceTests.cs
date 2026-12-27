//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NodaTime;
using NosCore.Database.Mapping;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.FamilyExperienceService;
using Moq;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.StaticEntities;
using FactionType = NosCore.Packets.Enumerations.FactionType;
using FamilyQuestKind = NosCore.Packets.Enumerations.FamilyQuestKind;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Services.CharacterRankingService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Tests.Shared;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FamilyEntity = NosCore.Database.Entities.Family;

namespace NosCore.GameObject.Tests.Services.FamilyService
{
    [TestClass]
    public class FamilyProgressionServiceTests
    {
        private TestWorld World;
        private const long MemberId = 1;
        private const long OutsiderId = 2;
        private const long OtherMemberId = 3;
        private const long ThirdMemberId = 4;
        private const string MemberName = "Tester";

        private readonly List<(FamilyLogType Type, object[] Arguments)> _logs = new();
        private readonly List<IMessage> _published = new();
        private readonly Mock<IFamilyLogService> _familyLog = new();

        private readonly FamilyExperienceService _curve = new();
        private IDao<FamilyDto, long> _familyDao;
        private IDao<FamilyCharacterDto, long> _familyCharacterDao;
        private IDao<FamilyQuestProgressDto, long> _questProgressDao;
        private List<FamilyQuestDto> _quests;
        private FamilyProgressionService _service;
        private long _familyId;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _familyLog.Setup(s => s.AddAsync(It.IsAny<long>(), It.IsAny<FamilyLogType>(), It.IsAny<object[]>()))
                .Callback<long, FamilyLogType, object[]>((_, type, arguments) => _logs.Add((type, arguments)))
                .Returns(Task.CompletedTask);
            World.PubSubHub.Setup(s => s.SendMessageAsync(It.IsAny<IMessage>())).Callback<IMessage>(_published.Add).ReturnsAsync(true);
            var context = World.DbContextBuilder;
            _familyDao = new Dao<FamilyEntity, FamilyDto, long>(NullLogger<Dao<FamilyEntity, FamilyDto, long>>.Instance, TestLocalizers.DaoLog, context, EntityMapper.Instance);
            _familyCharacterDao = new Dao<Database.Entities.FamilyCharacter, FamilyCharacterDto, long>(
                NullLogger<Dao<Database.Entities.FamilyCharacter, FamilyCharacterDto, long>>.Instance, TestLocalizers.DaoLog, context, EntityMapper.Instance);
            _familyId = (await _familyDao.TryInsertOrUpdateAsync(new FamilyDto
            {
                Name = "Testers", FamilyLevel = 1, MaxSize = 50, FamilyMessage = string.Empty
            })).NotNull().FamilyId;
            await _familyCharacterDao.TryInsertOrUpdateAsync(new FamilyCharacterDto
            {
                FamilyId = _familyId, CharacterId = MemberId, Authority = FamilyAuthority.Head, DailyMessage = string.Empty
            }).OrThrowAsync();
            _questProgressDao = new Dao<Database.Entities.FamilyQuestProgress, FamilyQuestProgressDto, long>(
                NullLogger<Dao<Database.Entities.FamilyQuestProgress, FamilyQuestProgressDto, long>>.Instance, TestLocalizers.DaoLog, context, EntityMapper.Instance);
            _quests =
            [
                Achievement(LevelTwo, FamilyQuestObjective.FamilyLevel, target: 1, parameter: 2),
                Achievement(LevelThree, FamilyQuestObjective.FamilyLevel, target: 1, parameter: 3, previous: LevelTwo),
                Achievement(FirstQuotes, FamilyQuestObjective.DailyMessage, target: 2, experience: QuoteReward),
                Achievement(MoreQuotes, FamilyQuestObjective.DailyMessage, target: 4, previous: FirstQuotes),
                new()
                {
                    QuestId = InstantCombats, Kind = FamilyQuestKind.Mission, Objective = FamilyQuestObjective.InstantCombat,
                    FamilyLevelMinimum = 1, Target = 2, Experience = MissionReward, ResetsDaily = true, OncePerMemberPerDay = true
                },
                new()
                {
                    QuestId = MotherCubyRaids, Kind = FamilyQuestKind.Mission, Objective = FamilyQuestObjective.Raid,
                    FamilyLevelMinimum = 1, Target = 2, Parameter = MotherCuby, Experience = MissionReward, ResetsDaily = true
                },
                new()
                {
                    QuestId = GinsengRaids, Kind = FamilyQuestKind.Mission, Objective = FamilyQuestObjective.Raid,
                    FamilyLevelMinimum = 1, Target = 2, Parameter = Ginseng, Experience = MissionReward, ResetsDaily = true
                },
                Ranking(FirstForExperience, FamilyQuestObjective.MonthlyExperienceRanking),
                Ranking(FirstAngels, FamilyQuestObjective.MonthlyAngelRanking),
                Ranking(FirstDemons, FamilyQuestObjective.MonthlyDemonRanking)
            ];
            _service = new FamilyProgressionService(_familyDao, _familyCharacterDao, _questProgressDao,
                new Dao<Database.Entities.FamilyQuestContribution, FamilyQuestContributionDto, long>(
                    NullLogger<Dao<Database.Entities.FamilyQuestContribution, FamilyQuestContributionDto, long>>.Instance, TestLocalizers.DaoLog, context, EntityMapper.Instance),
                _quests, _curve,
                new DaoTransactionScope(context), _familyLog.Object, World.PubSubHub.Object, HandledReports());
        }

        private const short LevelTwo = 9018;
        private const short LevelThree = 9019;
        private const short FirstQuotes = 9037;
        private const short MoreQuotes = 9038;
        private const int QuoteReward = 300;
        private const short InstantCombats = 9017;
        private const int MissionReward = 500;
        private const short MotherCubyRaids = 9008;
        private const short GinsengRaids = 9009;
        private const int MotherCuby = 0;
        private const short FirstForExperience = 9000;
        private const short FirstAngels = 9002;
        private const short FirstDemons = 9003;
        private const int Ginseng = 1;

        private static FamilyQuestDto Ranking(short id, FamilyQuestObjective objective) => new()
        {
            QuestId = id, Kind = FamilyQuestKind.Mission, Objective = objective, FamilyLevelMinimum = 1, Target = 1
        };

        private static short NameOf(short questId) => (short)(questId + 600);

        private static FamilyQuestDto Achievement(short id, FamilyQuestObjective objective, int target, int? parameter = null,
            short? previous = null, int experience = 0) => new()
        {
            QuestId = id, NameItemVNum = NameOf(id), Kind = FamilyQuestKind.Achievement, Objective = objective, FamilyLevelMinimum = 1, Target = target,
            Parameter = parameter, PreviousQuestId = previous, Experience = experience
        };

        private Instant Now => World.Clock.GetCurrentInstant();

        private HandledReportService HandledReports() => new HandledReportService(new Dao<Database.Entities.HandledReport, HandledReportDto, Guid>(
            NullLogger<Dao<Database.Entities.HandledReport, HandledReportDto, Guid>>.Instance, TestLocalizers.DaoLog, World.DbContextBuilder, EntityMapper.Instance), World.Clock);

        private Occurrence Earned() => Occurrence.Now(World.Clock);

        private FamilyQuestProgressDto? Quest(short id) => _questProgressDao.FirstOrDefaultAsync(s => s.FamilyId == _familyId && s.QuestId == id).Result;

        private async Task<FamilyDto?> FamilyAsync() => await _familyDao.FirstOrDefaultAsync(s => s.FamilyId == _familyId);

        [TestMethod]
        public async Task TheFamilyAndTheMemberBothGain()
        {
            var gain = await _service.AddExperienceAsync(_familyId, MemberId, MemberName, 600, Earned());

            Assert.IsNotNull(gain);
            Assert.IsFalse(gain.LeveledUp);
            Assert.AreEqual(600, (await FamilyAsync()).NotNull().FamilyExperience);
            Assert.AreEqual(600, (await _familyCharacterDao.FirstOrDefaultAsync(s => s.CharacterId == MemberId)).NotNull().Experience);
        }

        [TestMethod]
        public async Task TheMonthCountsExperienceOverALevelUpAndDefeatedEnemies()
        {
            var bar = (int)_curve.GetFamilyExperience(1);
            await _service.AddExperienceAsync(_familyId, MemberId, MemberName, bar + 400, Earned());
            await _service.AdvanceQuestsAsync(_familyId, MemberId, FamilyQuestObjective.GlacernonEnemy, 1, null, Earned());
            await _service.AdvanceQuestsAsync(_familyId, MemberId, FamilyQuestObjective.GlacernonEnemy, 1, null, Earned());

            var family = (await FamilyAsync()).NotNull();
            Assert.AreEqual(bar + 400, family.MonthlyExperience);
            Assert.AreEqual(2, family.MonthlyPvpPoints);
        }

        [TestMethod]
        public async Task TheFirstGainOfAMonthMovesTheOldOneToLastMonth()
        {
            World.Clock.Reset(ServerTime.At(2026, 12, 1, 4, 59));
            await _service.AddExperienceAsync(_familyId, MemberId, MemberName, 600, Earned());
            World.Clock.Reset(ServerTime.At(2026, 12, 1, 5, 0));
            await _service.AddExperienceAsync(_familyId, MemberId, MemberName, 50, Earned());

            var family = (await FamilyAsync()).NotNull();
            Assert.AreEqual(600, family.LastMonthExperience);
            Assert.AreEqual(50, family.MonthlyExperience);
        }

        [TestMethod]
        public async Task WhatWasEarnedBeforeTheMonthTurnedCountsForTheOldOneWhenItArrivesLate()
        {
            World.Clock.Reset(ServerTime.At(2026, 12, 1, 4, 59));
            var late = Earned();
            var lateKill = Earned();
            World.Clock.Reset(ServerTime.At(2026, 12, 1, 5, 0));
            await _service.AddExperienceAsync(_familyId, MemberId, MemberName, 50, Earned());
            await _service.AddExperienceAsync(_familyId, MemberId, MemberName, 20, late);
            await _service.AdvanceQuestsAsync(_familyId, MemberId, FamilyQuestObjective.GlacernonEnemy, 1, null, lateKill);

            var family = (await FamilyAsync()).NotNull();
            Assert.AreEqual((20, 1), (family.LastMonthExperience, family.LastMonthPvpPoints));
            Assert.AreEqual((50, 0), (family.MonthlyExperience, family.MonthlyPvpPoints));
        }

        [TestMethod]
        public async Task TheFirstFamilyOfTheMonthCompletesItsMissionOnce()
        {
            var second = await AFamilyAsync("Second", FactionType.Demon);
            World.Clock.Reset(ServerTime.At(2026, 12, 1, 4, 59));
            await _service.CloseRankingMonthIfDueAsync(Now);
            await _service.AddExperienceAsync(_familyId, MemberId, MemberName, 600, Earned());
            await _service.AdvanceQuestsAsync(second, null, FamilyQuestObjective.GlacernonEnemy, 2, null, Earned());
            _logs.Clear();
            _published.Clear();

            World.Clock.Reset(ServerTime.At(2026, 12, 1, 5, 5));
            await _service.CloseRankingMonthIfDueAsync(Now);
            await _service.CloseRankingMonthIfDueAsync(Now);

            Assert.AreEqual(Now, Quest(FirstForExperience).NotNull().CompletedAt);
            Assert.AreEqual(1, Quest(FirstForExperience).NotNull().TotalCompletions);
            Assert.IsNull(Quest(FirstDemons));
            Assert.AreEqual(1, (await _questProgressDao.FirstOrDefaultAsync(s => s.FamilyId == second)).NotNull().TotalCompletions);
            Assert.AreEqual((1, 0), Lead(await FamilyAsync()));
            Assert.AreEqual((0, 1), Lead(await _familyDao.FirstOrDefaultAsync(s => s.FamilyId == second)));
            CollectionAssert.AreEquivalent(new[] { _familyId, second }, _published.OfType<FamilyChangedData>().Select(s => s.FamilyId).ToList());
            CollectionAssert.AreEquivalent(new object[] { FirstForExperience, FirstDemons }, _logs.SelectMany(s => s.Arguments).ToList());
        }

        [TestMethod]
        public async Task HoldingTheFirstPlaceTakesMorePointsOffEachMonth()
        {
            foreach (var (month, points) in new[] { (6, 1000), (7, 900), (8, 800), (9, 700), (10, 600), (11, 500), (12, 500) })
            {
                World.Clock.Reset(ServerTime.At(2026, month, 15, 12, 0));
                await _service.CloseRankingMonthIfDueAsync(Now);
                await _service.AddExperienceAsync(_familyId, MemberId, MemberName, 1000, Earned());

                Assert.AreEqual(points, (await FamilyAsync()).NotNull().RankedExperience());
            }
        }

        [TestMethod]
        public async Task LatePointsCountWithTheReductionUntilTheFirstFamiliesAreNamed()
        {
            World.Clock.Reset(ServerTime.At(2026, 11, 15, 12, 0));
            await _service.AddExperienceAsync(_familyId, MemberId, MemberName, 1000, Earned());
            World.Clock.Reset(ServerTime.At(2026, 12, 15, 12, 0));
            await _service.CloseRankingMonthIfDueAsync(Now);
            await _service.AddExperienceAsync(_familyId, MemberId, MemberName, 1000, Earned());
            var late = Earned();
            var tooLate = Earned();
            World.Clock.Reset(ServerTime.At(2027, 1, 1, 5, 4));
            await _service.CloseRankingMonthIfDueAsync(Now);
            Assert.AreEqual((1, 0), Lead(await FamilyAsync()));

            await _service.AddExperienceAsync(_familyId, MemberId, MemberName, 50, Earned());
            await _service.AddExperienceAsync(_familyId, MemberId, MemberName, 100, late);
            Assert.AreEqual(990, (await FamilyAsync()).NotNull().RankedLastMonthExperience(Now));

            World.Clock.Reset(ServerTime.At(2027, 1, 1, 5, 5));
            await _service.CloseRankingMonthIfDueAsync(Now);
            await _service.AddExperienceAsync(_familyId, MemberId, MemberName, 100, tooLate);

            Assert.AreEqual(990, (await FamilyAsync()).NotNull().RankedLastMonthExperience(Now));
            Assert.AreEqual((2, 0), Lead(await FamilyAsync()));
        }

        [TestMethod]
        public async Task LosingTheFirstPlaceLiftsTheReduction()
        {
            var rival = await AFamilyAsync("Rival", FactionType.Angel);
            World.Clock.Reset(ServerTime.At(2026, 11, 15, 12, 0));
            await _service.CloseRankingMonthIfDueAsync(Now);
            await _service.AddExperienceAsync(_familyId, MemberId, MemberName, 1000, Earned());
            World.Clock.Reset(ServerTime.At(2026, 12, 15, 12, 0));
            await _service.CloseRankingMonthIfDueAsync(Now);
            var row = (await _familyDao.FirstOrDefaultAsync(s => s.FamilyId == rival)).NotNull();
            row.MonthlyExperience = 950;
            await _familyDao.TryInsertOrUpdateAsync(row).OrThrowAsync();
            await _service.AddExperienceAsync(_familyId, MemberId, MemberName, 1000, Earned());

            World.Clock.Reset(ServerTime.At(2027, 1, 15, 12, 0));
            await _service.CloseRankingMonthIfDueAsync(Now);

            var family = (await FamilyAsync()).NotNull();
            Assert.AreEqual((900, 0), (family.LastMonthExperience, family.ExperienceLeadMonths));
        }

        [TestMethod]
        public async Task NobodyComesFirstInAMonthWithoutPoints()
        {
            await _service.CloseRankingMonthIfDueAsync(Now);

            Assert.IsNull(Quest(FirstForExperience));
            Assert.AreEqual((0, 0), Lead(await FamilyAsync()));
            Assert.IsEmpty(_published);
        }

        private static (int Experience, int Pvp) Lead(FamilyDto? family) =>
            (family.NotNull().ExperienceLeadMonths, family.NotNull().PvpLeadMonths);

        private async Task<long> AFamilyAsync(string name, FactionType faction) =>
            (await _familyDao.TryInsertOrUpdateAsync(new FamilyDto
            {
                Name = name, FamilyLevel = 1, FamilyFaction = faction, MaxSize = 50, FamilyMessage = string.Empty
            })).NotNull().FamilyId;

        [TestMethod]
        public async Task ACompletedMissionIsAHistoryLineAndAnAchievementIsNot()
        {
            await _service.AdvanceQuestsAsync(_familyId, null, FamilyQuestObjective.DailyMessage, 2, null, Earned());
            await _service.AdvanceQuestsAsync(_familyId, null, FamilyQuestObjective.Raid, 2, MotherCuby, Earned());

            var (type, arguments) = _logs.Single();
            Assert.AreEqual(FamilyLogType.MissionCompleted, type);
            CollectionAssert.AreEqual(new object[] { MotherCubyRaids }, arguments);
        }

        [TestMethod]
        public async Task FillingTheBarLevelsTheFamilyUp()
        {
            var bar = (int)_curve.GetFamilyExperience(1);

            var gain = (await _service.AddExperienceAsync(_familyId, MemberId, MemberName, bar + 400, Earned())).NotNull();

            Assert.IsTrue(gain.LeveledUp);
            Assert.AreEqual(2, gain.FamilyLevel);
            var family = (await FamilyAsync()).NotNull();
            Assert.AreEqual(2, family.FamilyLevel);
            Assert.AreEqual(400, family.FamilyExperience);
        }

        [TestMethod]
        public async Task TheLastLevelKeepsAFullBar()
        {
            var family = (await FamilyAsync()).NotNull();
            family.FamilyLevel = 30;
            await _familyDao.TryInsertOrUpdateAsync(family).OrThrowAsync();

            var gain = (await _service.AddExperienceAsync(_familyId, MemberId, MemberName, (int)_curve.GetFamilyExperience(30), Earned())).NotNull();

            Assert.IsFalse(gain.LeveledUp);
            Assert.AreEqual(30, gain.FamilyLevel);
        }

        [TestMethod]
        public async Task SomeoneOutsideTheFamilyAddsNothing()
        {
            var gain = await _service.AddExperienceAsync(_familyId, OutsiderId, MemberName, 600, Earned());

            Assert.IsNull(gain);
            Assert.AreEqual(0, (await FamilyAsync()).NotNull().FamilyExperience);
        }

        [TestMethod]
        public async Task LevellingUpUnlocksTheAchievementForThatLevel()
        {
            var gain = (await _service.AddExperienceAsync(_familyId, MemberId, MemberName, (int)_curve.GetFamilyExperience(1), Earned())).NotNull();

            CollectionAssert.AreEqual(new[] { LevelTwo }, gain.CompletedQuestIds.ToArray());
            Assert.IsNotNull(Quest(LevelTwo).NotNull().CompletedAt);
            Assert.IsNull(Quest(LevelThree));
        }

        [TestMethod]
        public async Task SkippingALevelUnlocksEveryAchievementOnTheWay()
        {
            var bar = (int)(_curve.GetFamilyExperience(1) + _curve.GetFamilyExperience(2));

            var gain = (await _service.AddExperienceAsync(_familyId, MemberId, MemberName, bar, Earned())).NotNull();

            CollectionAssert.AreEqual(new[] { LevelTwo, LevelThree }, gain.CompletedQuestIds.ToArray());
        }

        [TestMethod]
        public async Task EachDailyMessageCountsTowardsTheQuoteAchievement()
        {
            var gain = (await _service.AdvanceQuestsAsync(_familyId, null, FamilyQuestObjective.DailyMessage, 1, null, Earned())).NotNull();

            Assert.AreEqual(0, gain.CompletedQuestIds.Count);
            Assert.AreEqual(1, Quest(FirstQuotes).NotNull().Progress);
            Assert.IsNull(Quest(FirstQuotes).NotNull().CompletedAt);
        }

        [TestMethod]
        public async Task ReachingTheTargetUnlocksItGrantsItsExperienceAndCarriesTheCountOn()
        {
            await _service.AdvanceQuestsAsync(_familyId, null, FamilyQuestObjective.DailyMessage, 1, null, Earned());

            var gain = (await _service.AdvanceQuestsAsync(_familyId, null, FamilyQuestObjective.DailyMessage, 1, null, Earned())).NotNull();

            CollectionAssert.AreEqual(new[] { FirstQuotes }, gain.CompletedQuestIds.ToArray());
            Assert.AreEqual(QuoteReward, (await FamilyAsync()).NotNull().FamilyExperience);
            Assert.AreEqual(2, Quest(MoreQuotes).NotNull().Progress);
            Assert.AreEqual(0, (await _familyCharacterDao.FirstOrDefaultAsync(s => s.CharacterId == MemberId)).NotNull().Experience);
        }

        [TestMethod]
        public async Task AnUnlockedAchievementIsNotUnlockedAgain()
        {
            await _service.AdvanceQuestsAsync(_familyId, null, FamilyQuestObjective.DailyMessage, 2, null, Earned());

            var gain = (await _service.AdvanceQuestsAsync(_familyId, null, FamilyQuestObjective.DailyMessage, 1, null, Earned())).NotNull();

            Assert.AreEqual(0, gain.CompletedQuestIds.Count);
            Assert.AreEqual(1, Quest(FirstQuotes).NotNull().TotalCompletions);
            Assert.AreEqual(3, Quest(MoreQuotes).NotNull().Progress);
        }

        [TestMethod]
        public async Task AnAchievementRewardThatLevelsTheFamilyUnlocksTheLevelAchievementToo()
        {
            _quests[2].Experience = (int)_curve.GetFamilyExperience(1);

            var gain = (await _service.AdvanceQuestsAsync(_familyId, null, FamilyQuestObjective.DailyMessage, 2, null, Earned())).NotNull();

            Assert.IsTrue(gain.LeveledUp);
            CollectionAssert.AreEquivalent(new[] { FirstQuotes, LevelTwo }, gain.CompletedQuestIds.ToArray());
        }

        [TestMethod]
        public async Task AFailedSaveIsNeitherWrittenNorShown()
        {
            var familyCharacterDao = DaoMock.Create<FamilyCharacterDto, long>();
            familyCharacterDao.Setup(s => s.FirstOrDefaultAsync(It.IsAny<System.Linq.Expressions.Expression<System.Func<FamilyCharacterDto, bool>>>()))
                .ReturnsAsync(new FamilyCharacterDto { CharacterId = MemberId, FamilyId = _familyId });
#nullable disable
            familyCharacterDao.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<FamilyCharacterDto>()))
                .Returns(Task.FromResult<FamilyCharacterDto>(null));
#nullable restore
            var service = new FamilyProgressionService(_familyDao, familyCharacterDao.Object, _questProgressDao,
                DaoMock.Create<FamilyQuestContributionDto, long>().Object, _quests, _curve,
                new Mock<IDaoTransactionScope> { DefaultValue = DefaultValue.Mock }.Object, _familyLog.Object,
                World.PubSubHub.Object, HandledReports());

            await Assert.ThrowsExactlyAsync<DaoWriteFailedException>(() => service.AddExperienceAsync(_familyId, MemberId, MemberName, 600, Earned()));
            Assert.AreEqual(0, _logs.Count);
            Assert.AreEqual(0, _published.Count);
        }

        [TestMethod]
        public async Task AReportReadTwiceCountsOnce()
        {
            var earned = Earned();
            await _service.AddExperienceAsync(_familyId, MemberId, MemberName, 600, earned);
            var again = await _service.AddExperienceAsync(_familyId, MemberId, MemberName, 600, earned);

            Assert.IsNull(again);
            Assert.AreEqual(600, (await FamilyAsync()).NotNull().FamilyExperience);
            Assert.AreEqual(1, _logs.Count);
        }

        [TestMethod]
        public async Task TheChannelsAreToldAgainWhenAReportIsReadTwice()
        {
            var earned = Earned();
            await _service.AdvanceQuestsAsync(_familyId, null, FamilyQuestObjective.DailyMessage, 2, null, earned);
            _published.Clear();

            await _service.AdvanceQuestsAsync(_familyId, null, FamilyQuestObjective.DailyMessage, 2, null, earned);

            var change = (FamilyChangedData)_published.Single();
            Assert.AreEqual(_familyId, change.FamilyId);
            Assert.AreEqual(0, change.UnlockedAchievements.Count);
        }

        [TestMethod]
        public async Task SavedExperienceIsWrittenToTheHistoryAndShownFromTheMaster()
        {
            await _service.AddExperienceAsync(_familyId, MemberId, MemberName, 600, Earned());

            CollectionAssert.AreEqual(new object[] { MemberName, 600 }, _logs.Single(s => s.Type == FamilyLogType.FamilyXp).Arguments);
            var change = (FamilyChangedData)_published.Single();
            Assert.AreEqual(_familyId, change.FamilyId);
            Assert.IsNull(change.ReachedFamilyLevel);
        }

        [TestMethod]
        public async Task ALevelUpIsWrittenToTheHistoryAndAnnouncedFromTheMaster()
        {
            await _service.AddExperienceAsync(_familyId, MemberId, MemberName, (int)_curve.GetFamilyExperience(1), Earned());

            CollectionAssert.AreEqual(new object[] { (byte)2 }, _logs.Single(s => s.Type == FamilyLogType.FamilyLevelUp).Arguments);
            Assert.AreEqual((byte)2, ((FamilyChangedData)_published.Single()).ReachedFamilyLevel);
        }

        [TestMethod]
        public async Task AnUnlockedAchievementIsSharedFromTheMasterWithTheFamilysName()
        {
            await _service.AdvanceQuestsAsync(_familyId, null, FamilyQuestObjective.DailyMessage, 2, null, Earned());

            var change = (FamilyChangedData)_published.Single();
            CollectionAssert.AreEqual(new[] { NameOf(FirstQuotes) }, change.UnlockedAchievements);
            Assert.AreEqual("Testers", change.FamilyName);
            Assert.AreEqual(0, _logs.Count);
        }

        [TestMethod]
        public async Task SomeoneOutsideTheFamilyIsNeitherWrittenNorShown()
        {
            await _service.AddExperienceAsync(_familyId, OutsiderId, MemberName, 600, Earned());

            Assert.AreEqual(0, _logs.Count);
            Assert.AreEqual(0, _published.Count);
        }

        private Task<FamilyExperienceGain?> WinAsync(long characterId) =>
            _service.AdvanceQuestsAsync(_familyId, characterId, FamilyQuestObjective.InstantCombat, 1, null, Earned());

        [TestMethod]
        public async Task WinningInstantCombatsCompletesTheDailyMission()
        {
            await WinAsync(MemberId);

            var gain = (await WinAsync(OtherMemberId)).NotNull();

            CollectionAssert.AreEqual(new[] { InstantCombats }, gain.CompletedQuestIds.ToArray());
            Assert.AreEqual(MissionReward, (await FamilyAsync()).NotNull().FamilyExperience);
        }

        [TestMethod]
        public async Task AMemberCountsOnceADayTowardsTheMission()
        {
            await WinAsync(MemberId);

            var gain = (await WinAsync(MemberId)).NotNull();

            Assert.AreEqual(0, gain.CompletedQuestIds.Count);
            Assert.AreEqual(1, Quest(InstantCombats).NotNull().Progress);
        }

        [TestMethod]
        public async Task EachMemberEarnsTheirOwnContributionOnceADay()
        {
            await MemberJoinsAsync(OtherMemberId);
            var gain = (await _service.AdvanceMembersQuestsAsync(_familyId, [MemberId, OtherMemberId, MemberId],
                FamilyQuestObjective.InstantCombat, null, Earned())).NotNull();

            CollectionAssert.AreEqual(new[] { new MissionContribution(MemberId, 200), new MissionContribution(OtherMemberId, 200) },
                gain.Contributions.ToArray());
            CollectionAssert.AreEqual(gain.Contributions.ToArray(), ((FamilyChangedData)_published.Single()).Contributions);
            Assert.AreEqual(200, await ContributionOfAsync(MemberId));

            World.Clock.AdvanceDays(1);
            await WinAsync(MemberId);

            Assert.AreEqual(400, await ContributionOfAsync(MemberId));
        }

        [TestMethod]
        public async Task AMemberStillEarnsTheirShareOnceTheFamilyHasFinishedTheMission()
        {
            await MemberJoinsAsync(ThirdMemberId);
            await _service.AdvanceMembersQuestsAsync(_familyId, [MemberId, OtherMemberId], FamilyQuestObjective.InstantCombat, null, Earned());

            var gain = (await WinAsync(ThirdMemberId)).NotNull();

            CollectionAssert.AreEqual(new[] { new MissionContribution(ThirdMemberId, 200) }, gain.Contributions.ToArray());
            Assert.AreEqual(0, gain.CompletedQuestIds.Count);
            Assert.AreEqual(2, Quest(InstantCombats).NotNull().Progress);
        }

        [TestMethod]
        public async Task AMissionThatIsNotCountedPerMemberEarnsThemNothing()
        {
            var gain = (await _service.AdvanceQuestsAsync(_familyId, MemberId, FamilyQuestObjective.Raid, 1, MotherCuby, Earned())).NotNull();

            Assert.AreEqual(0, gain.Contributions.Count);
            Assert.AreEqual(0, await ContributionOfAsync(MemberId));
        }

        private Task MemberJoinsAsync(long characterId) => _familyCharacterDao.TryInsertOrUpdateAsync(new FamilyCharacterDto
        {
            FamilyId = _familyId, CharacterId = characterId, Authority = FamilyAuthority.Member, DailyMessage = string.Empty
        }).OrThrowAsync();

        private async Task<long> ContributionOfAsync(long characterId) =>
            (await _familyCharacterDao.FirstOrDefaultAsync(s => s.CharacterId == characterId)).NotNull().Experience;

        [TestMethod]
        public async Task AnUnfinishedDailyMissionCarriesOnTheNextDay()
        {
            await WinAsync(MemberId);
            World.Clock.AdvanceDays(1);

            var gain = (await WinAsync(MemberId)).NotNull();

            CollectionAssert.AreEqual(new[] { InstantCombats }, gain.CompletedQuestIds.ToArray());
            Assert.AreEqual(2, Quest(InstantCombats).NotNull().Progress);
        }

        [TestMethod]
        public async Task ACompletedDailyMissionIsCompletedAgainTheNextDayOnly()
        {
            await WinAsync(MemberId);
            await WinAsync(OtherMemberId);
            await WinAsync(ThirdMemberId);
            World.Clock.AdvanceDays(1);
            await WinAsync(MemberId);

            var gain = (await WinAsync(OtherMemberId)).NotNull();

            CollectionAssert.AreEqual(new[] { InstantCombats }, gain.CompletedQuestIds.ToArray());
            Assert.AreEqual(2, Quest(InstantCombats).NotNull().TotalCompletions);
            Assert.AreEqual(2 * MissionReward, (await FamilyAsync()).NotNull().FamilyExperience);
        }

        private Task<FamilyExperienceGain?> WonAsync(long characterId, Instant earnedAt) =>
            _service.AdvanceQuestsAsync(_familyId, characterId, FamilyQuestObjective.InstantCombat, 1, null, new Occurrence(Guid.NewGuid(), earnedAt));

        [TestMethod]
        public async Task AWinReportedTheNextDayStillCompletesTheMissionOfItsDay()
        {
            var earlier = Now;
            await WonAsync(MemberId, earlier);
            World.Clock.AdvanceDays(1);

            var late = (await WonAsync(OtherMemberId, earlier)).NotNull();
            var today = (await WonAsync(OtherMemberId, Now)).NotNull();

            CollectionAssert.AreEqual(new[] { InstantCombats }, late.CompletedQuestIds.ToArray());
            Assert.AreEqual(0, today.CompletedQuestIds.Count);
            Assert.AreEqual(1, Quest(InstantCombats).NotNull().Progress);
        }

        [TestMethod]
        public async Task AWinReportedOnceTheNextMissionHasBegunLeavesThatOneAlone()
        {
            var earlier = Now;
            World.Clock.AdvanceDays(1);
            await WonAsync(MemberId, Now);

            var late = (await WonAsync(OtherMemberId, earlier)).NotNull();

            Assert.AreEqual(0, late.CompletedQuestIds.Count);
            Assert.AreEqual(1, Quest(InstantCombats).NotNull().Progress);
        }

        [TestMethod]
        public async Task ARaidWinOnlyCountsTowardsTheMissionForThatRaid()
        {
            await _service.AdvanceQuestsAsync(_familyId, null, FamilyQuestObjective.Raid, 1, MotherCuby, Earned());

            var gain = (await _service.AdvanceQuestsAsync(_familyId, null, FamilyQuestObjective.Raid, 1, MotherCuby, Earned())).NotNull();

            CollectionAssert.AreEqual(new[] { MotherCubyRaids }, gain.CompletedQuestIds.ToArray());
            Assert.IsNull(Quest(GinsengRaids));
            Assert.AreEqual(MissionReward, (await FamilyAsync()).NotNull().FamilyExperience);
        }

        [TestMethod]
        public async Task ATeamCountsEachOfItsMembersInOneRequest()
        {
            var gain = (await _service.AdvanceMembersQuestsAsync(_familyId, [MemberId, OtherMemberId, MemberId],
                FamilyQuestObjective.InstantCombat, null, Earned())).NotNull();

            CollectionAssert.AreEqual(new[] { InstantCombats }, gain.CompletedQuestIds.ToArray());
            Assert.AreEqual(2, Quest(InstantCombats).NotNull().Progress);
            Assert.AreEqual(MissionReward, (await FamilyAsync()).NotNull().FamilyExperience);
        }

        [TestMethod]
        public async Task ATeamsMissionIsAnnouncedOnceAndUnlocksNothing()
        {
            await _service.AdvanceMembersQuestsAsync(_familyId, [MemberId, OtherMemberId], FamilyQuestObjective.InstantCombat, null, Earned());

            Assert.AreEqual(0, ((FamilyChangedData)_published.Single()).UnlockedAchievements.Count);
        }
    }
}
