//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Messaging.ScheduledJobs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterRankingService;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.ScheduledJobs
{
    [TestClass]
    public class ShowRenewedRankingsHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private ShowRenewedRankingsHandler Handler;
        private CharacterRankingBuildService Master;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            World.Clock.Reset(ServerTime.At(2026, 12, 10, 4, 58));
            World.UseReal<ICharacterRankingService, CharacterRankingService>();
            Master = World.Create<CharacterRankingBuildService>();
            Handler = World.Create<ShowRenewedRankingsHandler>();
        }

        [TestMethod]
        public async Task PlayersOnlineAtFiveSeeTheNewRankings()
        {
            await new Spec("A player online at 5 AM receives the three rankings once")
                .GivenAsync(TheJobRanAt_, 4, 59)
                .WhenAsync(TheJobRanAt_, 5, 0)
                .Then(TheyReceivedTheRankings_Times, 1)
                .WhenAsync(TheJobRanAt_, 5, 1)
                .Then(TheyReceivedTheRankings_Times, 0)
                .ExecuteAsync();
        }

        private async Task TheJobRanAt_(int hour, int minute)
        {
            World.Clock.Reset(ServerTime.At(2026, 12, 10, hour, minute));
            Session.LastPackets.Clear();
            await Master.BuildIfDueAsync();
            await Handler.Handle(new ShowRenewedRankingsMessage());
        }

        private void TheyReceivedTheRankings_Times(int times)
        {
            Assert.AreEqual(times, Session.LastPackets.OfType<ClinitPacket>().Count());
            Assert.AreEqual(times, Session.LastPackets.OfType<FlinitPacket>().Count());
            Assert.AreEqual(times, Session.LastPackets.OfType<KdlinitPacket>().Count());
        }
    }
}
