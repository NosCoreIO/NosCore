//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.InterChannelCommunication
{
    [TestClass]
    public class CatchUpMonitorTests
    {
        private static readonly int Window = (int)ChannelHub.ReturnWindow.TotalSeconds;
        private TestWorld World;
        private MasterClientList Clients;
        private CatchUpMonitor Monitor;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Clients = new MasterClientList();
            World.Inject(Clients);
            Monitor = World.Create<CatchUpMonitor>();
        }

        [TestMethod]
        public async Task EveryChannelCatchesUpOnceAfterPlayersReturned()
        {
            await new Spec("Every channel catches up once after players returned")
                .Given(PlayersReturn)
                .And(_SecondsPass, Window)
                .WhenAsync(TheMonitorLooks)
                .AndAsync(TheMonitorLooks)
                .Then(TheChannelsShouldBeAsked_Times, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLastPlayersToReturnAreWaitedFor()
        {
            await new Spec("The last players to return are waited for")
                .Given(PlayersReturn)
                .And(_SecondsPass, Window - 1)
                .And(PlayersReturn)
                .And(_SecondsPass, Window - 1)
                .WhenAsync(TheMonitorLooks)
                .Then(TheChannelsShouldBeAsked_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AReplayedSignOutDoesNotDelayPlayersWhoReturned()
        {
            await new Spec("A replayed sign-out does not delay players who returned")
                .Given(PlayersReturn)
                .And(_SecondsPass, Window - 1)
                .And(AChannelRepeatsASignOut)
                .And(_SecondsPass, 1)
                .WhenAsync(TheMonitorLooks)
                .Then(TheChannelsShouldBeAsked_Times, 1)
                .ExecuteAsync();

            World.PubSubHub.Verify(h => h.SendMessageAsync(It.Is<CatchUpData>(d => !d.FriendsOnly)), Times.Once);
        }

        [TestMethod]
        public async Task RepeatedSignOutsShareTheFirstCatchUp()
        {
            await new Spec("Repeated sign-outs share the first catch-up")
                .Given(AChannelRepeatsASignOut)
                .And(_SecondsPass, Window - 1)
                .And(AChannelRepeatsASignOut)
                .And(_SecondsPass, 1)
                .WhenAsync(TheMonitorLooks)
                .Then(TheChannelsShouldBeAsked_Times, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RepeatingAFailedFriendRefreshDoesNotStartAFullRecovery()
        {
            World.PubSubHub.SetupSequence(h => h.SendMessageAsync(It.IsAny<CatchUpData>()))
                .ThrowsAsync(new TimeoutException()).ReturnsAsync(true);
            AChannelRepeatsASignOut();
            _SecondsPass(Window);
            await TheMonitorLooks();
            _SecondsPass(Window);
            await TheMonitorLooks();

            World.PubSubHub.Verify(h => h.SendMessageAsync(It.Is<CatchUpData>(d => d.FriendsOnly)), Times.Exactly(2));
        }

        private void AChannelRepeatsASignOut()
        {
            Clients.Channels["world"] = new ChannelInfo { Host = "127.0.0.1" };
            World.Create<ChannelHub>().PingChannel("world", [new ReleasedSession(7, Guid.Empty)]);
        }

        [TestMethod]
        public async Task NothingIsAskedWhileNobodyWasAway()
        {
            await new Spec("Nothing is asked while nobody was away")
                .Given(_SecondsPass, Window)
                .WhenAsync(TheMonitorLooks)
                .Then(TheChannelsShouldBeAsked_Times, 0)
                .ExecuteAsync();
        }

        private void PlayersReturn() => Clients.PlayersReturned(World.Clock.GetCurrentInstant());

        private void _SecondsPass(int seconds) => World.Clock.AdvanceSeconds(seconds);

        private Task TheMonitorLooks() => Monitor.SweepAsync();

        private void TheChannelsShouldBeAsked_Times(int times) =>
            World.PubSubHub.Verify(h => h.SendMessageAsync(It.IsAny<CatchUpData>()), Times.Exactly(times));
    }
}
