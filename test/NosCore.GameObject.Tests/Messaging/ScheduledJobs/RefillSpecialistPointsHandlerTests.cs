//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.ServerPackets.Quest;
using NosCore.GameObject.Services.QuestService;
using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.GameObject.Messaging.ScheduledJobs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ServerPackets.Specialists;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.ScheduledJobs
{
    [TestClass]
    public class RefillSpecialistPointsHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            World.Clock.Reset(ServerTime.At(2026, 12, 2, 0, 0, 30));
        }

        [TestMethod]
        public async Task ANewDayRefillsTheBasicPoints()
        {
            await new Spec("A new day brings the basic points back to the maximum and tells the client")
                .Given(ThePointsWereLastRefilledAt, ServerTime.At(2026, 12, 1, 23, 59))
                .And(TheCharacterHas_BasicAnd_AdditionalPoints, 120, 500)
                .WhenAsync(TheRefillJobRuns)
                .Then(TheCharacterShouldHaveFullBasicPointsAnd_AdditionalPoints, 500)
                .And(TheClientShouldBeSentTheFullPoints)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PointsSpentTodayAreNotRefilled()
        {
            await new Spec("Points spent since today's refill stay spent")
                .Given(ThePointsWereLastRefilledAt, ServerTime.At(2026, 12, 2, 0, 0, 10))
                .And(TheCharacterHas_BasicAnd_AdditionalPoints, 120, 500)
                .WhenAsync(TheRefillJobRuns)
                .Then(TheCharacterShouldHave_BasicPoints, 120)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheJobRefillsOnlyOnceADay()
        {
            await new Spec("Points spent after the job refilled them stay spent when it runs again that day")
                .Given(ThePointsWereLastRefilledAt, ServerTime.At(2026, 12, 1, 23, 59))
                .And(TheCharacterHas_BasicAnd_AdditionalPoints, 120, 500)
                .AndAsync(TheRefillJobRuns)
                .And(TheCharacterHas_BasicAnd_AdditionalPoints, 200, 500)
                .WhenAsync(TheRefillJobRuns)
                .Then(TheCharacterShouldHave_BasicPoints, 200)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACharacterNeverRefilledIsRefilled()
        {
            await new Spec("A character with no refill on record is refilled")
                .Given(ThePointsWereLastRefilledAt, default(Instant))
                .And(TheCharacterHas_BasicAnd_AdditionalPoints, 0, 0)
                .WhenAsync(TheRefillJobRuns)
                .Then(TheCharacterShouldHaveFullBasicPointsAnd_AdditionalPoints, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANewDayOffersYesterdaysDailyQuestsAgain()
        {
            await new Spec("A player online at midnight is told that the daily quest done before it can be taken again")
                .Given(ThePointsWereLastRefilledAt, ServerTime.At(2026, 12, 1, 0, 1))
                .And(TheDailyQuest_WasDoneAt, (short)6040, ServerTime.At(2026, 12, 1, 23, 50))
                .And(TheDailyQuest_WasDoneAt, (short)6041, ServerTime.At(2026, 12, 2, 0, 0, 20))
                .WhenAsync(TheRefillJobRuns)
                .AndAsync(TheRefillJobRuns)
                .Then(TheClientShouldOnceBeToldThatOnly_IsDone, 6041)
                .ExecuteAsync();
        }

        private void TheDailyQuest_WasDoneAt(short questId, Instant at) =>
            Session.Character.Quests.TryAdd(Guid.NewGuid(), new CharacterQuest
            {
                QuestId = questId,
                CompletedOn = at,
                Quest = new Quest { QuestId = questId, IsDaily = true, QuestObjectives = [] },
            });

        private void TheClientShouldOnceBeToldThatOnly_IsDone(int questId) =>
            Assert.AreEqual(SqstPacket.FromCompletedQuests(SqstPacket.BlockOf(questId), [questId]).Bitmap,
                Session.LastPackets.OfType<SqstPacket>().Single().Bitmap);

        private void ThePointsWereLastRefilledAt(Instant at) => Session.Character.SpPointsRefilledAt = at;

        private void TheCharacterHas_BasicAnd_AdditionalPoints(int basic, int additional)
        {
            Session.Character.SpPoint = basic;
            Session.Character.SpAdditionPoint = additional;
        }

        private Task TheRefillJobRuns() =>
            World.Create<RefillSpecialistPointsHandler>().Handle(new RefillSpecialistPointsMessage());

        private void TheCharacterShouldHaveFullBasicPointsAnd_AdditionalPoints(int additional)
        {
            Assert.AreEqual(World.WorldConfiguration.Value.MaxSpPoints, Session.Character.SpPoint);
            Assert.AreEqual(additional, Session.Character.SpAdditionPoint);
        }

        private void TheCharacterShouldHave_BasicPoints(int basic) => Assert.AreEqual(basic, Session.Character.SpPoint);

        private void TheClientShouldBeSentTheFullPoints() =>
            Assert.AreEqual(World.WorldConfiguration.Value.MaxSpPoints,
                Session.LastPackets.OfType<SpPacket>().Last().SpPoint);
    }
}
