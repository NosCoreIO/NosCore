//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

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
    public class RefillSpPointsHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            World.WorldConfiguration.Value.MaxSpPoints = 10000;
            World.Clock.Reset(Instant.FromUtc(2026, 12, 2, 0, 0, 30));
        }

        [TestMethod]
        public async Task ANewDayRefillsBasicPointsAndKeepsAdditionalOnes()
        {
            await new Spec("A new day refills an online character's basic points and leaves the additional ones")
                .Given(TheCharacterWasLastRefilledAt, Instant.FromUtc(2026, 12, 1, 18, 0))
                .And(TheCharacterHas_BasicAnd_AdditionalPoints, 1200, 300)
                .WhenAsync(TheRefillJobRuns)
                .Then(TheCharacterShouldHave_BasicAnd_AdditionalPoints, 10000, 300)
                .And(TheCharacterShouldBeToldItHas_BasicPoints, 10000)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACharacterAlreadyRefilledTodayKeepsWhatItSpent()
        {
            await new Spec("A character already refilled today keeps what it spent since")
                .Given(TheCharacterWasLastRefilledAt, Instant.FromUtc(2026, 12, 2, 0, 0, 10))
                .And(TheCharacterHas_BasicAnd_AdditionalPoints, 1200, 300)
                .WhenAsync(TheRefillJobRuns)
                .Then(TheCharacterShouldHave_BasicAnd_AdditionalPoints, 1200, 300)
                .And(TheCharacterShouldNotBeSentItsPoints)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PointsAboveTheMaximumAreKept()
        {
            await new Spec("Basic points already above the maximum are not lowered")
                .Given(TheCharacterWasLastRefilledAt, Instant.FromUtc(2026, 12, 1, 18, 0))
                .And(TheCharacterHas_BasicAnd_AdditionalPoints, 12000, 0)
                .WhenAsync(TheRefillJobRuns)
                .Then(TheCharacterShouldHave_BasicAnd_AdditionalPoints, 12000, 0)
                .ExecuteAsync();
        }

        private void TheCharacterWasLastRefilledAt(Instant at) => Session.Character.CharacterDto.SpPointRefilledAt = at;

        private void TheCharacterHas_BasicAnd_AdditionalPoints(int basic, int additional)
        {
            Session.Character.SpPoint = basic;
            Session.Character.SpAdditionPoint = additional;
        }

        private Task TheRefillJobRuns() => World.Create<RefillSpPointsHandler>().Handle(new RefillSpPointsMessage());

        private void TheCharacterShouldHave_BasicAnd_AdditionalPoints(int basic, int additional)
        {
            Assert.AreEqual(basic, Session.Character.SpPoint);
            Assert.AreEqual(additional, Session.Character.SpAdditionPoint);
        }

        private void TheCharacterShouldBeToldItHas_BasicPoints(int basic) =>
            Assert.AreEqual(basic, Session.LastPackets.OfType<SpPacket>().Single().SpPoint);

        private void TheCharacterShouldNotBeSentItsPoints() =>
            Assert.IsFalse(Session.LastPackets.OfType<SpPacket>().Any());
    }
}
