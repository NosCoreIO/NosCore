//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ChatService;
using NosCore.PacketHandlers.Chat;
using NosCore.Packets.ClientPackets.Chat;
using NosCore.Tests.Shared;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Chat
{
    // The rules are tested on ChatService; these check what each packet asks of it.
    [TestClass]
    public class ChatPacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IChatService> Chat;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Chat = World.Freeze<Mock<IChatService>>();
        }

        [TestMethod]
        public async Task ALineSaidIsHandedOverAsTyped()
        {
            await World.Create<ClientSayPacketHandler>().ExecuteAsync(new ClientSayPacket { Message = "hello there" }, Session);

            Chat.Verify(s => s.SayAsync(Session, "hello there"), Times.Once);
        }

        [TestMethod]
        public async Task AWhisperIsHandedOverWithItsReceiverName()
        {
            await World.Create<WhisperPacketHandler>().ExecuteAsync(new WhisperPacket { Message = "Someone hello" }, Session);

            Chat.Verify(s => s.WhisperAsync(Session, "Someone hello"), Times.Once);
        }

        [TestMethod]
        public async Task AFriendMessageNamesTheFriend()
        {
            await World.Create<BtkPacketHandler>().ExecuteAsync(new BtkPacket { CharacterId = 7, Message = "hello" }, Session);

            Chat.Verify(s => s.TalkToFriendAsync(Session, 7, "hello"), Times.Once);
        }
    }
}
