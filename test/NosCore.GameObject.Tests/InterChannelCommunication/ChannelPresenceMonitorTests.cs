//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Core;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.InterChannelCommunication
{
    [TestClass]
    public class ChannelPresenceMonitorTests
    {
        private const string Silent = "world-silent";
        private const string Talking = "world-talking";

        private TestWorld World;
        private MasterClientList Clients;
        private ChannelHub Hub;
        private ChannelPresenceMonitor Monitor;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Clients = new MasterClientList();
            World.Inject(Clients);
            Hub = World.Create<ChannelHub>();
            World.Inject(Hub);
            Monitor = World.Create<ChannelPresenceMonitor>();
        }

        [TestCleanup]
        public async Task CleanupAsync()
        {
            await Monitor.StopAsync(CancellationToken.None);
            Monitor.Dispose();
        }

        [TestMethod]
        public async Task AChannelThatStopsPingingIsDropped()
        {
            await new Spec("A channel that stops pinging is dropped")
                .Given(Channel_IsBound, Silent)
                .AndAsync(TheMonitorIsRunning)
                .WhenAsync(_SecondsPass, 20)
                .ThenAsync(Channel_ShouldBeDropped, Silent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChannelThatKeepsPingingStays()
        {
            await new Spec("A channel that keeps pinging stays")
                .Given(Channel_IsBound, Silent)
                .And(Channel_IsBound, Talking)
                .AndAsync(TheMonitorIsRunning)
                .WhenAsync(_SecondsPassWhile_Pings, 20, Talking)
                .And(TheMonitorSweeps)
                .ThenAsync(Channel_ShouldBeDropped, Silent)
                .And(Channel_ShouldBeKept, Talking)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChannelIsKeptWithinTheGracePeriod()
        {
            await new Spec("A channel is kept within the grace period")
                .Given(Channel_IsBound, Silent)
                .AndAsync(TheMonitorIsRunning)
                .WhenAsync(_SecondsPass, 10)
                .And(TheMonitorSweeps)
                .Then(Channel_ShouldBeKept, Silent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePlayersOfADroppedChannelAreExpectedBackForAWhile()
        {
            var character = new Data.WebApi.Character { Id = 5, Name = "Alice" };
            await new Spec("The players of a dropped channel are expected back for a while")
                .Given(Channel_IsBound, Silent)
                .And(_IsOn_, character, Silent)
                .When(Channel_IsDropped, Silent)
                .Then(_ShouldBeExpectedUntilTheChannelsHadTimeToReturn, character)
                .ExecuteAsync();
        }

        private void _IsOn_(Data.WebApi.Character character, string key) =>
            Clients.ConnectedAccounts[key][1] = new Data.WebApi.Subscriber { Id = 1, Name = "account", ConnectedCharacter = character };

        private void Channel_IsDropped(string key) => Hub.RemoveChannel(key);

        private void _ShouldBeExpectedUntilTheChannelsHadTimeToReturn(Data.WebApi.Character character) =>
            Assert.AreEqual(new ExpectedCharacter(character, World.Clock.GetCurrentInstant() + ChannelHub.ReturnWindow), Clients.Expected[character.Id]);

        private void Channel_IsBound(string key)
        {
            _ = Hub.Bind(key, new Channel
            {
                ClientName = key, Host = "127.0.0.1", Port = 1337, ClientType = ServerType.WorldServer,
            });
        }

        private async Task TheMonitorIsRunning()
        {
            var armed = World.Clock.ArmedTimers;
            await Monitor.StartAsync(CancellationToken.None);
            await World.Clock.WhenArmedAsync(armed);
        }

        private async Task _SecondsPass(int seconds)
        {
            for (var i = 0; i < seconds; i++)
            {
                World.Clock.AdvanceSeconds(1);
                await Task.Yield();
            }
        }

        private async Task _SecondsPassWhile_Pings(int seconds, string key)
        {
            for (var i = 0; i < seconds; i++)
            {
                World.Clock.AdvanceSeconds(1);
                Hub.PingChannel(key);
                await Task.Yield();
            }
        }

        private async Task Channel_ShouldBeDropped(string key)
        {
            for (var wait = 0; Clients.Channels.ContainsKey(key) && wait < 500; wait++)
            {
                await Task.Delay(10);
            }

            Assert.IsFalse(Clients.Channels.ContainsKey(key));
        }

        private void TheMonitorSweeps() => Monitor.Sweep();

        private void Channel_ShouldBeKept(string key) => Assert.IsTrue(Clients.Channels.ContainsKey(key));
    }
}
