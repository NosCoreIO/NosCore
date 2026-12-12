//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Core.Dao;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Family;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Data.Enumerations.Interaction;
using Act4RaidType = NosCore.Packets.Enumerations.Act4RaidType;
using NosCore.GameObject.InterChannelCommunication.Hubs.FamilyHub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.FamilyService
{
    [TestClass]
    public class FamilyContributionServiceTests
    {
        private const long FamilyId = 3;
        private const long CharacterId = 7;
        private const string CharacterName = "Tester";

        private readonly List<(FamilyLogType Type, object[] Arguments)> _logs = new();
        private readonly List<IMessage> _published = new();
        private TestWorld World;
        private Mock<IFamilyHub> _hub;
        private FamilyContributionService _service;
        private bool _earned;
        private bool _boosted;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.Freeze<Mock<IFamilyLogService>>()
                .Setup(s => s.AddAsync(FamilyId, It.IsAny<FamilyLogType>(), It.IsAny<object[]>()))
                .Callback<long, FamilyLogType, object[]>((_, type, arguments) => _logs.Add((type, arguments)))
                .Returns(Task.CompletedTask);
            _hub = World.Freeze<Mock<IFamilyHub>>();
            _hub.Setup(s => s.AddExperienceAsync(FamilyId, CharacterId, It.IsAny<int>()))
                .ReturnsAsync(new FamilyExperienceGain(1, false));
            World.PubSubHub.Setup(s => s.SendMessageAsync(It.IsAny<IMessage>())).Callback<IMessage>(_published.Add).ReturnsAsync(true);
            _service = World.Create<FamilyContributionService>();
        }

        [TestMethod]
        public async Task ReachingATenthLevelAbove20GivesTwentyTimesTheLevel()
        {
            await new Spec("A member reaching level 30 earns the family 600 experience")
                .WhenAsync(TheMemberGoesFromLevel_To_, 29, 30)
                .Then(TheFamilyShouldHaveEarned_Once, 600)
                .And(TheHistoryShouldSayTheMemberEarned_, 600)
                .And(TheMembersShouldBeShownTheFamilyAgainWithoutALevelUp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFamilyExperienceBoosterDoublesWhatTheMemberEarns()
        {
            await new Spec("A member under an FXP Booster reaching level 30 earns the family 1 200 experience")
                .Given(TheMemberUsesAnFxpBooster)
                .WhenAsync(TheMemberGoesFromLevel_To_, 29, 30)
                .Then(TheFamilyShouldHaveEarned_Once, 1200)
                .And(TheHistoryShouldSayTheMemberEarned_, 1200)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OtherLevelsGiveNothing()
        {
            await new Spec("Level 20 and levels between two tenths earn the family nothing")
                .WhenAsync(TheMemberGoesFromLevel_To_, 18, 20)
                .AndAsync(TheMemberGoesFromLevel_To_, 30, 31)
                .Then(TheFamilyShouldHaveEarnedNothing)
                .And(NothingShouldBeWrittenOrShown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EveryTenthLevelPassedInOneGoIsRewarded()
        {
            await new Spec("A member going from level 29 to 41 at once earns the family 600 and 800")
                .WhenAsync(TheMemberGoesFromLevel_To_, 29, 41)
                .Then(TheFamilyShouldHaveEarned_Once, 600)
                .And(TheFamilyShouldHaveEarned_Once, 800)
                .And(TheHistoryShouldHold_ExperienceLines, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFamilyLevelUpIsLoggedAndAnnounced()
        {
            await new Spec("A gain that fills the bar is written to the history and told to the members")
                .Given(AGainOf_TakesTheFamilyToLevel_, 800, 4)
                .WhenAsync(TheMemberGoesFromLevel_To_, 39, 40)
                .Then(TheHistoryShouldSayTheFamilyReachedLevel_, 4)
                .And(TheMembersShouldBeToldTheFamilyReachedLevel_, 4)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WhatAMemberEarnsIsStoredWrittenAndShown()
        {
            await new Spec("Experience a member earns is added on the master, written to the history and shown")
                .WhenAsync(TheMemberEarns_, 250)
                .Then(TheFamilyShouldHaveEarned_Once, 250)
                .And(TheHistoryShouldSayTheMemberEarned_, 250)
                .And(TheMembersShouldBeShownTheFamilyAgainWithoutALevelUp)
                .And(TheGainShouldBeReportedAs_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SomeoneTheMasterRefusesEarnsNothing()
        {
            await new Spec("A gain the master does not store is neither written to the history nor shown")
                .Given(TheMasterStoresNothing)
                .WhenAsync(TheMemberEarns_, 250)
                .Then(NothingShouldBeWrittenOrShown)
                .And(TheGainShouldBeReportedAs_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberWhoseFamilyExperienceIsBlockedEarnsTheFamilyNothing()
        {
            await new Spec("A member under a family experience block earns the family nothing")
                .GivenAsync(TheMembersFamilyExperienceIsBlocked)
                .WhenAsync(TheMemberEarns_, 250)
                .Then(TheFamilyShouldHaveEarnedNothing)
                .And(NothingShouldBeWrittenOrShown)
                .And(TheGainShouldBeReportedAs_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWonRaidCountsForEveryMemberWithoutAHistoryLine()
        {
            await new Spec("Two members winning Mother Cuby advance its missions twice and write no history line")
                .WhenAsync(Members_And_WinRaid_, 7, 8, 0)
                .Then(EachOf_And_ShouldAdvanceRaid_, 7, 8, 0)
                .And(TheHistoryShouldStayEmpty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGlacernonRaidWinIsWrittenToTheHistoryAndCountedOnce()
        {
            await new Spec("Beating Lord Hatus writes a raid line and counts once towards the family raid and Hatus quests")
                .WhenAsync(TheFamilyBeats_, Act4RaidType.Hatus, false, false)
                .Then(TheHistoryShouldSayTheFamilyMastered_, Act4RaidType.Hatus)
                .And(TheFamilyShouldAdvance_With_Once, FamilyQuestObjective.GlacernonRaid, (int?)null)
                .And(TheFamilyShouldAdvance_With_Once, FamilyQuestObjective.GlacernonRaidBoss, (int?)Act4RaidType.Hatus)
                .And(TheFamilyShouldNotAdvance_, FamilyQuestObjective.GlacernonRaidInTenMinutes)
                .And(TheFamilyShouldNotAdvance_, FamilyQuestObjective.GlacernonRaidWithoutLoss)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AQuickGlacernonRaidWinWithoutLossCountsForThoseMissionsToo()
        {
            await new Spec("Beating Lady Calvinas within ten minutes and without anyone falling counts for both daily missions")
                .WhenAsync(TheFamilyBeats_, Act4RaidType.Calvina, true, true)
                .Then(TheFamilyShouldAdvance_With_Once, FamilyQuestObjective.GlacernonRaidInTenMinutes, (int?)null)
                .And(TheFamilyShouldAdvance_With_Once, FamilyQuestObjective.GlacernonRaidWithoutLoss, (int?)null)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADailyMessageCountsTowardsTheFamilyMissions()
        {
            await new Spec("A daily message advances the family's daily message missions and shares the completed ones")
                .Given(TheDailyMessageCompletesQuest_, (short)9037)
                .WhenAsync(AMemberWritesTheDailyMessage)
                .Then(TheFamilyShouldAdvance_With_Once, FamilyQuestObjective.DailyMessage, (int?)null)
                .And(QuestCompletionOf_ShouldBeShared, (short)9037)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGlacernonEnemyDefeatedCountsForTheMember()
        {
            await new Spec("A member defeating an enemy in Glacernon advances the family's enemy missions once, without a history line")
                .WhenAsync(TheMemberDefeatsAnEnemyInGlacernon)
                .Then(TheMemberShouldAdvance_Once, FamilyQuestObjective.GlacernonEnemy)
                .And(TheHistoryShouldStayEmpty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHeroicRaidWonWithoutLossCountsForTheNoLossMission()
        {
            await new Spec("Two members winning the heroic Paimon raid without anyone falling advance the no-loss mission each")
                .WhenAsync(Members_And_WinHeroicRaid_WithoutLoss_, 7, 8, 33, true)
                .Then(EachOf_And_ShouldAdvance_With_, 7, 8, FamilyQuestObjective.HeroicRaid, (int?)33)
                .And(EachOf_And_ShouldAdvance_With_, 7, 8, FamilyQuestObjective.HeroicRaidWithoutLoss, (int?)null)
                .And(TheHistoryShouldStayEmpty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHeroicRaidWithAFallDoesNotCountForTheNoLossMission()
        {
            await new Spec("A heroic raid won after someone fell counts as a heroic raid only")
                .WhenAsync(Members_And_WinHeroicRaid_WithoutLoss_, 7, 8, 33, false)
                .Then(EachOf_And_ShouldAdvance_With_, 7, 8, FamilyQuestObjective.HeroicRaid, (int?)33)
                .And(TheFamilyShouldNotAdvance_, FamilyQuestObjective.HeroicRaidWithoutLoss)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOrdinaryRaidWithoutLossDoesNotCountForTheHeroicMission()
        {
            await new Spec("An ordinary raid won without a fall leaves the heroic no-loss mission alone")
                .WhenAsync(Members_And_WinOrdinaryRaid_WithoutLoss, 7, 8, 0)
                .Then(TheFamilyShouldNotAdvance_, FamilyQuestObjective.HeroicRaidWithoutLoss)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHeroicBossDownInFiveMinutesCountsForTheBossRushMission()
        {
            await new Spec("Two members felling a heroic boss within five minutes of facing it advance the boss rush mission each")
                .WhenAsync(Members_And_WinHeroicRaid_BossInFiveMinutes_, 7, 8, 33, true)
                .Then(EachOf_And_ShouldAdvance_With_, 7, 8, FamilyQuestObjective.HeroicRaid, (int?)33)
                .And(EachOf_And_ShouldAdvance_With_, 7, 8, FamilyQuestObjective.HeroicRaidBossInFiveMinutes, (int?)null)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASlowHeroicBossDoesNotCountForTheBossRushMission()
        {
            await new Spec("A heroic raid whose boss took longer than five minutes counts as a heroic raid only")
                .WhenAsync(Members_And_WinHeroicRaid_BossInFiveMinutes_, 7, 8, 33, false)
                .Then(EachOf_And_ShouldAdvance_With_, 7, 8, FamilyQuestObjective.HeroicRaid, (int?)33)
                .And(TheFamilyShouldNotAdvance_, FamilyQuestObjective.HeroicRaidBossInFiveMinutes)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOrdinaryRaidBossInFiveMinutesDoesNotCountForTheBossRushMission()
        {
            await new Spec("An ordinary raid's boss felled quickly leaves the heroic boss rush mission alone")
                .WhenAsync(Members_And_WinOrdinaryRaid_BossInFiveMinutes, 7, 8, 0)
                .Then(TheFamilyShouldNotAdvance_, FamilyQuestObjective.HeroicRaidBossInFiveMinutes)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyTheRaidHelpersAdvanceTheRaidHelperMission()
        {
            await new Spec("Of two members winning a raid, only the one who helped above its level advances the raid helper mission")
                .WhenAsync(Members_And_WinRaid_HelpedBy_, 7, 8, 0, 8)
                .Then(Member_ShouldAdvance_Once, 8, FamilyQuestObjective.RaidHelper)
                .And(Member_ShouldNotAdvance_, 7, FamilyQuestObjective.RaidHelper)
                .And(EachOf_And_ShouldAdvanceRaid_, 7, 8, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARainbowBattleCountsForEveryFinisherAndItsWinners()
        {
            await new Spec("Two members finishing a Rainbow Battle each complete it, and only the one on the winning team wins it")
                .WhenAsync(Members_And_FinishARainbowBattleWonBy_, 7, 8, 7)
                .Then(EachOf_And_ShouldAdvance_With_, 7, 8, FamilyQuestObjective.RainbowBattle, (int?)null)
                .And(Member_ShouldAdvance_Once, 7, FamilyQuestObjective.RainbowBattleWon)
                .And(Member_ShouldNotAdvance_, 8, FamilyQuestObjective.RainbowBattleWon)
                .And(TheHistoryShouldStayEmpty)
                .ExecuteAsync();
        }

        private Task Members_And_WinHeroicRaid_WithoutLoss_(int first, int second, int raidId, bool withoutLoss) =>
            _service.RaidWonAsync(FamilyId, new long[] { first, second }, [], (short)raidId, true, withoutLoss, false);

        private Task Members_And_WinHeroicRaid_BossInFiveMinutes_(int first, int second, int raidId, bool inFiveMinutes) =>
            _service.RaidWonAsync(FamilyId, new long[] { first, second }, [], (short)raidId, true, false, inFiveMinutes);

        private Task Members_And_WinOrdinaryRaid_BossInFiveMinutes(int first, int second, int raidId) =>
            _service.RaidWonAsync(FamilyId, new long[] { first, second }, [], (short)raidId, false, false, true);

        private Task Members_And_WinOrdinaryRaid_WithoutLoss(int first, int second, int raidId) =>
            _service.RaidWonAsync(FamilyId, new long[] { first, second }, [], (short)raidId, false, true, false);

        private Task Members_And_FinishARainbowBattleWonBy_(int first, int second, int winner) =>
            _service.RainbowBattleEndedAsync(FamilyId, new long[] { first, second }, new long[] { winner });

        private void EachOf_And_ShouldAdvance_With_(int first, int second, FamilyQuestObjective objective, int? parameter)
        {
            _hub.Verify(s => s.AdvanceMembersQuestsAsync(FamilyId, It.Is<IReadOnlyList<long>>(ids => ids.SequenceEqual(new long[] { first, second })),
                objective, parameter), Times.Once);
        }

        private void Member_ShouldAdvance_Once(int characterId, FamilyQuestObjective objective) =>
            _hub.Verify(s => s.AdvanceMembersQuestsAsync(FamilyId, It.Is<IReadOnlyList<long>>(ids => ids.Count(id => id == characterId) == 1),
                objective, null), Times.Once);

        private void Member_ShouldNotAdvance_(int characterId, FamilyQuestObjective objective) =>
            _hub.Verify(s => s.AdvanceMembersQuestsAsync(FamilyId, It.Is<IReadOnlyList<long>>(ids => ids.Contains(characterId)),
                objective, It.IsAny<int?>()), Times.Never);

        private void TheDailyMessageCompletesQuest_(short questId) =>
            _hub.Setup(s => s.AdvanceQuestsAsync(FamilyId, null, FamilyQuestObjective.DailyMessage, 1, null))
                .ReturnsAsync(new FamilyExperienceGain(1, false) { CompletedQuestIds = [questId] });

        private Task AMemberWritesTheDailyMessage() => _service.DailyMessageWrittenAsync(FamilyId);

        private void QuestCompletionOf_ShouldBeShared(short questId) =>
            CollectionAssert.AreEqual(new[] { questId }, _published.OfType<FamilyChangedData>().Single().CompletedQuestIds);

        private Task TheMemberDefeatsAnEnemyInGlacernon() => _service.GlacernonEnemyDefeatedAsync(FamilyId, CharacterId);

        private void TheMemberShouldAdvance_Once(FamilyQuestObjective objective) =>
            _hub.Verify(s => s.AdvanceQuestsAsync(FamilyId, CharacterId, objective, 1, null), Times.Once);

        private Task TheFamilyBeats_(Act4RaidType raid, bool inTenMinutes, bool withoutLoss) =>
            _service.GlacernonRaidWonAsync(FamilyId, raid, inTenMinutes, withoutLoss);

        private void TheHistoryShouldSayTheFamilyMastered_(Act4RaidType raid) =>
            CollectionAssert.AreEqual(new object[] { (byte)raid }, _logs.Single(s => s.Type == FamilyLogType.RaidWon).Arguments);

        private void TheFamilyShouldAdvance_With_Once(FamilyQuestObjective objective, int? parameter) =>
            _hub.Verify(s => s.AdvanceQuestsAsync(FamilyId, null, objective, 1, parameter), Times.Once);

        private void TheFamilyShouldNotAdvance_(FamilyQuestObjective objective)
        {
            _hub.Verify(s => s.AdvanceQuestsAsync(It.IsAny<long>(), It.IsAny<long?>(), objective, It.IsAny<int>(), It.IsAny<int?>()), Times.Never);
            _hub.Verify(s => s.AdvanceMembersQuestsAsync(It.IsAny<long>(), It.IsAny<IReadOnlyList<long>>(), objective, It.IsAny<int?>()), Times.Never);
        }

        private Task Members_And_WinRaid_HelpedBy_(int first, int second, int raidId, int helper) =>
            _service.RaidWonAsync(FamilyId, new long[] { first, second }, new long[] { helper }, (short)raidId, false, false, false);

        private Task Members_And_WinRaid_(int first, int second, int raidId) =>
            _service.RaidWonAsync(FamilyId, new long[] { first, second }, [], (byte)raidId, false, false, false);

        private void TheHistoryShouldStayEmpty() => Assert.AreEqual(0, _logs.Count);

        private void EachOf_And_ShouldAdvanceRaid_(int first, int second, int raidId)
        {
            _hub.Verify(s => s.AdvanceMembersQuestsAsync(FamilyId, It.Is<IReadOnlyList<long>>(ids => ids.SequenceEqual(new long[] { first, second })),
                FamilyQuestObjective.Raid, raidId), Times.Once);
        }

        private void AGainOf_TakesTheFamilyToLevel_(int experience, int level) =>
            _hub.Setup(s => s.AddExperienceAsync(FamilyId, CharacterId, experience))
                .ReturnsAsync(new FamilyExperienceGain((byte)level, true));

        private void TheMemberUsesAnFxpBooster() => _boosted = true;

        private async Task TheMembersFamilyExperienceIsBlocked()
        {
            var member = await World.CreateSessionAsync();
            await World.CharacterDao.TryInsertOrUpdateAsync(new CharacterDto
            {
                CharacterId = CharacterId, Name = CharacterName, Slot = 2, AccountId = member.Account.AccountId,
                MapId = 1, State = CharacterState.Active,
            }).OrThrowAsync();
            await World.Create<IPenaltyService>().GiveAsync(member.Account.AccountId, PenaltyType.BlockFExp,
                World.Clock.GetCurrentInstant().Plus(Duration.FromMinutes(30)), "", "Moderator");
        }

        private void TheMasterStoresNothing() =>
            _hub.Setup(s => s.AddExperienceAsync(FamilyId, CharacterId, It.IsAny<int>()))
                .ReturnsAsync((FamilyExperienceGain?)null);

        private Task TheMemberGoesFromLevel_To_(int previous, int level) =>
            _service.CharacterLevelledUpAsync(FamilyId, CharacterId, CharacterName, (byte)previous, (byte)level, _boosted);

        private async Task TheMemberEarns_(int experience) =>
            _earned = await _service.ExperienceEarnedAsync(FamilyId, CharacterId, CharacterName, experience, _boosted);

        private void TheFamilyShouldHaveEarned_Once(int experience) =>
            _hub.Verify(s => s.AddExperienceAsync(FamilyId, CharacterId, experience), Times.Once);

        private void TheFamilyShouldHaveEarnedNothing() =>
            _hub.Verify(s => s.AddExperienceAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<int>()), Times.Never);

        private void TheHistoryShouldSayTheMemberEarned_(int experience) =>
            CollectionAssert.AreEqual(new object[] { CharacterName, experience },
                _logs.Single(s => s.Type == FamilyLogType.FamilyXp).Arguments);

        private void TheHistoryShouldHold_ExperienceLines(int count) =>
            Assert.AreEqual(count, _logs.Count(s => s.Type == FamilyLogType.FamilyXp));

        private void TheHistoryShouldSayTheFamilyReachedLevel_(int level) =>
            CollectionAssert.AreEqual(new object[] { (byte)level },
                _logs.Single(s => s.Type == FamilyLogType.FamilyLevelUp).Arguments);

        private void TheMembersShouldBeShownTheFamilyAgainWithoutALevelUp()
        {
            var change = (FamilyChangedData)_published.Single();
            Assert.AreEqual(FamilyId, change.FamilyId);
            Assert.IsNull(change.ReachedFamilyLevel);
        }

        private void TheMembersShouldBeToldTheFamilyReachedLevel_(int level) =>
            Assert.AreEqual((byte)level, ((FamilyChangedData)_published.Single()).ReachedFamilyLevel);

        private void NothingShouldBeWrittenOrShown()
        {
            Assert.AreEqual(0, _logs.Count);
            Assert.AreEqual(0, _published.Count);
        }

        private void TheGainShouldBeReportedAs_(bool earned) => Assert.AreEqual(earned, _earned);
    }
}
