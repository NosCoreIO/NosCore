//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.CharacterSelectionScreen;
using NosCore.Packets.ClientPackets.Login;
using NosCore.Packets.Interfaces;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Networking
{
    [TestClass]
    public class LoginPacketHandlingStrategyTests
    {
        private TestWorld World;
        private ClientSession Session;
        private LoginPacketHandlingStrategy Strategy;
        private readonly List<string> Handled = [];

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync(
            [
                new RecordingHandler<NoS0575Packet>(Handled),
                new RecordingHandler<SelectPacket>(Handled),
            ]);
            Strategy = World.Create<LoginPacketHandlingStrategy>();
        }

        [TestMethod]
        public async Task ALoginPacketReachesItsHandler()
        {
            await new Spec("A login packet on the login screen runs its handler")
                .WhenAsync(_ArrivesAsync, (IPacket)new NoS0575Packet { Header = "NoS0575", Username = "someone", Password = "x" })
                .Then(_ShouldHaveRun, nameof(NoS0575Packet))
                .And(TheSessionShouldStayConnected)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWorldPacketIsIgnoredOnTheLoginScreen()
        {
            await new Spec("A packet that belongs to the world is not handled on the login screen")
                .WhenAsync(_ArrivesAsync, (IPacket)new SelectPacket { Header = "select", Slot = 1 })
                .Then(NothingShouldHaveRun)
                .And(TheSessionShouldStayConnected)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALoginPacketWithoutAHandlerIsIgnored()
        {
            await new Spec("A login packet nobody handles is dropped")
                .WhenAsync(_ArrivesAsync, (IPacket)new NoS0577Packet { Header = "NoS0577" })
                .Then(NothingShouldHaveRun)
                .And(TheSessionShouldStayConnected)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APacketWithoutAHeaderClosesTheConnection()
        {
            await new Spec("A packet without a header disconnects the client")
                .WhenAsync(_ArrivesAsync, (IPacket)new NoS0575Packet { Header = " " })
                .Then(NothingShouldHaveRun)
                .And(TheSessionShouldBeDisconnected)
                .ExecuteAsync();
        }

        private Task _ArrivesAsync(IPacket packet) => Strategy.HandlePacketAsync(packet, Session, true);

        private void _ShouldHaveRun(string packet) => CollectionAssert.AreEqual(new[] { packet }, Handled);

        private void NothingShouldHaveRun() => Assert.AreEqual(0, Handled.Count);

        private Mock<IChannel> Channel() => Mock.Get(Session.Channel.NotNull());

        private void TheSessionShouldStayConnected() => Channel().Verify(c => c.DisconnectAsync(), Times.Never);

        private void TheSessionShouldBeDisconnected() => Channel().Verify(c => c.DisconnectAsync(), Times.Once);

        private sealed class RecordingHandler<TPacket>(List<string> handled) : PacketHandler<TPacket>, ILoginPacketHandler
            where TPacket : IPacket
        {
            public override Task ExecuteAsync(TPacket packet, ClientSession clientSession)
            {
                handled.Add(typeof(TPacket).Name);
                return Task.CompletedTask;
            }
        }
    }
}
