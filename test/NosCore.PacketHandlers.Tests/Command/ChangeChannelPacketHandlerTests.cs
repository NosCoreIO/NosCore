//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.Enumerations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.CommandPackets;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ChannelService;
using NosCore.PacketHandlers.Command;
using NosCore.Tests.Shared;
using SpecLight;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Command
{
    [TestClass]
    public class ChangeChannelPacketHandlerTests
    {
        private TestWorld World;
        private ChangeChannelPacketHandler Handler;
        private ClientSession Session;
        private Mock<IChannelService> ChannelService;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            ChannelService = World.Freeze<Mock<IChannelService>>();
            Handler = World.Create<ChangeChannelPacketHandler>();
        }

        [TestMethod]
        public async Task ChangeChannelForwardsTheRequestedChannelNumberToChannelService()
        {
            await new Spec("Change-channel forwards the packet's channel number through to IChannelService.MoveChannelAsync")
                .WhenAsync(ChangingChannelTo_, 3)
                .Then(MoveChannelAsyncShouldBeCalledWith_, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChannelThatDoesNotExistIsNotFound()
        {
            await ChangingChannelTo_(99);

            Assert.AreEqual(Game18NConstString.CanNotFind, Session.LastPackets.OfType<Infoi2Packet>().Single().Message);
        }

        private async Task ChangingChannelTo_(int channelNumber)
        {
            await Handler.ExecuteAsync(new ChangeChannelPacket { ChannelNumber = channelNumber }, Session);
        }

        private void MoveChannelAsyncShouldBeCalledWith_(int expectedChannelNumber)
        {
            ChannelService.Verify(x => x.MoveChannelAsync(Session, expectedChannelNumber), Times.Once);
        }
    }
}
