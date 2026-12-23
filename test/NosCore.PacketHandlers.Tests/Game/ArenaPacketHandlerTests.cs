//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ArenaService;
using NosCore.PacketHandlers.Game;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Tests.Shared;

namespace NosCore.PacketHandlers.Tests.Game
{
    [TestClass]
    public class ArenaPacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IArenaEntryService> ArenaEntry;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            ArenaEntry = World.Freeze<Mock<IArenaEntryService>>();
        }

        [TestMethod]
        public async Task AYesAnswerEntersTheArenaOfThatType()
        {
            await World.Create<ArenaPacketHandler>().ExecuteAsync(new ArenaPacket { Type = 1, Confirmed = true }, Session);

            ArenaEntry.Verify(x => x.EnterAsync(Session, 1), Times.Once);
        }

        [TestMethod]
        public async Task ANoAnswerEntersNothing()
        {
            await World.Create<ArenaPacketHandler>().ExecuteAsync(new ArenaPacket { Type = 1, Confirmed = false }, Session);

            ArenaEntry.Verify(x => x.EnterAsync(It.IsAny<ClientSession>(), It.IsAny<short>()), Times.Never);
        }
    }
}
