//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Tests.Shared;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Packets.Enumerations;
using System.Linq;

namespace NosCore.GameObject.Tests.Services.FamilyService
{
    [TestClass]
    public class FamilyQuestPeriodTests
    {
        private static readonly Instant Yesterday = ServerTime.At(2026, 11, 13, 1, 0);
        private static readonly Instant Today = ServerTime.At(2026, 11, 13, 5, 1);

        private static FamilyQuestDto Quest(bool daily) => new()
        {
            QuestId = 9017, Kind = FamilyQuestKind.Mission, Target = 10, ResetsDaily = daily
        };

        private static FamilyQuestProgressDto Progress() => new()
        {
            FamilyId = 1, QuestId = 9017, Progress = 10, CompletedAt = Yesterday, TotalCompletions = 3, ProgressedAt = Yesterday
        };

        [TestMethod]
        public void ADailyMissionDoneBeforeFiveShowsAsNotStartedAfterIt()
        {
            var current = FamilyQuestPeriod.Current(Quest(daily: true), Progress(), Today);

            Assert.AreEqual(0, current.Progress);
            Assert.IsNull(current.CompletedAt);
            Assert.AreEqual(3, current.TotalCompletions);
        }

        [TestMethod]
        public void AnUnfinishedDailyMissionKeepsItsCount()
        {
            var progress = Progress();
            progress.Progress = 4;
            progress.CompletedAt = null;

            Assert.AreEqual(4, FamilyQuestPeriod.Current(Quest(daily: true), progress, Today).Progress);
        }

        [TestMethod]
        public void AQuestThatDoesNotResetKeepsItsProgress()
        {
            var current = FamilyQuestPeriod.Current(Quest(daily: false), Progress(), Today);

            Assert.AreEqual(10, current.Progress);
            Assert.AreEqual(Yesterday, current.CompletedAt);
        }

        [TestMethod]
        public void TheFamilysDayGoesOnPastMidnight()
        {
            var progress = Progress();
            progress.CompletedAt = progress.ProgressedAt = ServerTime.At(2026, 11, 12, 23, 0);

            Assert.IsFalse(FamilyQuestPeriod.HasExpired(Quest(daily: true), progress, ServerTime.At(2026, 11, 13, 4, 59)));
        }

        [TestMethod]
        public void ARankingMissionStartsAgainWithTheNextMonth()
        {
            var quest = new FamilyQuestDto { QuestId = 9000, Objective = FamilyQuestObjective.MonthlyExperienceRanking };

            Assert.IsFalse(FamilyQuestPeriod.HasExpired(quest, Progress(), ServerTime.At(2026, 12, 1, 4, 59)));
            Assert.IsTrue(FamilyQuestPeriod.HasExpired(quest, Progress(), ServerTime.At(2026, 12, 1, 5, 0)));
        }

        [TestMethod]
        public void SomethingEarnedBeforeTheMissionsLastDayComesTooLate()
        {
            var progress = Progress();
            progress.ProgressedAt = Today;

            Assert.IsTrue(FamilyQuestPeriod.IsOver(Quest(daily: true), progress, Yesterday));
            Assert.IsFalse(FamilyQuestPeriod.IsOver(Quest(daily: true), progress, Today));
        }

        [TestMethod]
        public void OnlyTheQuestsOpenToTheFamilyAreListed()
        {
            var family = new Family { FamilyId = 1, FamilyLevel = 4 };
            FamilyQuestDto[] quests =
            [
                new() { QuestId = 9000, FamilyLevelMinimum = 6 },
                new() { QuestId = 9002, FamilyLevelMinimum = 4 },
                new() { QuestId = 9037, Objective = FamilyQuestObjective.DailyMessage },
                new() { QuestId = 9038, Objective = FamilyQuestObjective.DailyMessage, PreviousQuestId = 9037 },
                new() { QuestId = 9039, Objective = FamilyQuestObjective.DailyMessage, PreviousQuestId = 9038 }
            ];

            family.LoadQuests(quests, [new FamilyQuestProgressDto { QuestId = 9037, Progress = 20, CompletedAt = Yesterday }], Today);

            CollectionAssert.AreEqual(new (short, int, bool)[] { (9002, 0, false), (9037, 20, true), (9038, 20, false) },
                family.Quests.Select(s => (s.Quest.QuestId, s.Progress.Progress, s.Progress.CompletedAt != null)).ToList());
        }
    }
}
