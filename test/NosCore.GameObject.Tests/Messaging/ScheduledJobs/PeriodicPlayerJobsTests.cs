//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.MinilandPointService;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.GameObject.Messaging.ScheduledJobs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.TransformationService;
using NosCore.Packets.ServerPackets.Miniland;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.ScheduledJobs
{
    [TestClass]
    public class PeriodicPlayerJobsTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IMinilandRegistry> Minilands;
        private Mock<ISpecialistTransformationService> Specialists;
        private Miniland TheMiniland;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Minilands = World.Freeze<Mock<IMinilandRegistry>>();
            Specialists = World.Freeze<Mock<ISpecialistTransformationService>>();
            Session.Character.Reputation = 1000;
        }

        [TestMethod]
        public async Task TheDailyResetPaysTheOwnerForYesterdaysVisits()
        {
            await new Spec("A new day refills the miniland points and turns its visits into reputation")
                .Given(TheMinilandHad_VisitsAndWasLastRefreshed_HoursAgo, 7, 25)
                .WhenAsync(TheMinilandPointsAreRefreshedAsync)
                .Then(TheReputationShouldBe_, 1014L)
                .And(TheMinilandShouldHold_Points, new MinilandPointService().DailyPoints)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheDailyResetShowsTheRefilledPoints()
        {
            await new Spec("The daily reset shows the owner their refilled points")
                .Given(TheMinilandHad_VisitsAndWasLastRefreshed_HoursAgo, 0, 25)
                .WhenAsync(TheMinilandPointsAreRefreshedAsync)
                .Then(ThePointsShownShouldBe_, new MinilandPointService().DailyPoints)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NoPointsAreShownWhenNoResetIsDue()
        {
            await new Spec("No points are shown when no reset is due")
                .Given(TheMinilandHad_VisitsAndWasLastRefreshed_HoursAgo, 7, 0)
                .WhenAsync(TheMinilandPointsAreRefreshedAsync)
                .Then(NoPointsShouldBeShown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NoResetIsDueTwiceInADay()
        {
            await new Spec("A miniland already refreshed today is left alone")
                .Given(TheMinilandHad_VisitsAndWasLastRefreshed_HoursAgo, 7, 0)
                .WhenAsync(TheMinilandPointsAreRefreshedAsync)
                .Then(TheReputationShouldBe_, 1000L)
                .And(TheMinilandShouldHold_Points, 10L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADayWithoutVisitsEarnsNothing()
        {
            await new Spec("A reset after a day nobody visited refills the points but earns no reputation")
                .Given(TheMinilandHad_VisitsAndWasLastRefreshed_HoursAgo, 0, 25)
                .WhenAsync(TheMinilandPointsAreRefreshedAsync)
                .Then(TheReputationShouldBe_, 1000L)
                .And(TheMinilandShouldHold_Points, new MinilandPointService().DailyPoints)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWithoutAMinilandIsSkipped()
        {
            await new Spec("A player whose miniland is not loaded keeps their reputation")
                .WhenAsync(TheMinilandPointsAreRefreshedAsync)
                .Then(TheReputationShouldBe_, 1000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EveryPlayerSpecialistIsDrained()
        {
            await new Spec("The specialist drain runs for each player in the world")
                .WhenAsync(TheSpecialistPointsAreDrainedAsync)
                .Then(TheSessionsSpecialistShouldBeDrainedOnce)
                .ExecuteAsync();
        }

        private void TheMinilandHad_VisitsAndWasLastRefreshed_HoursAgo(int visits, int hours)
        {
            World.Clock.Reset(Instant.FromUtc(2026, 11, 29, 12, 0));
            TheMiniland = new Miniland
            {
                DailyVisitCount = visits,
                MinilandPoint = 10,
                MinilandPointRefreshedAt = World.Clock.GetCurrentInstant() - Duration.FromHours(hours),
            };
            var characterId = Session.Character.CharacterId;
            Minilands.Setup(s => s.GetByCharacterId(characterId)).Returns(TheMiniland);
        }

        private Task TheMinilandPointsAreRefreshedAsync() =>
            World.Create<RefreshMinilandPointsHandler>().Handle(new RefreshMinilandPointsMessage());

        private Task TheSpecialistPointsAreDrainedAsync() =>
            World.Create<DrainSpecialistPointsHandler>().Handle(new DrainSpecialistPointsMessage());

        private void TheReputationShouldBe_(long reputation) => Assert.AreEqual(reputation, Session.Character.Reputation);

        private void TheMinilandShouldHold_Points(long points) => Assert.AreEqual(points, TheMiniland.MinilandPoint);

        private void ThePointsShownShouldBe_(long points) =>
            Assert.AreEqual(points, Session.LastPackets.OfType<MinilandPointPacket>().Single().MinilandPoint);

        private void NoPointsShouldBeShown() =>
            Assert.IsFalse(Session.LastPackets.OfType<MinilandPointPacket>().Any());

        private void TheSessionsSpecialistShouldBeDrainedOnce() =>
            Specialists.Verify(s => s.DrainPointsAsync(Session), Times.Once);
    }
}
