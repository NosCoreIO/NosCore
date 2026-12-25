//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.ChannelCommunicationService.Handlers;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Relations;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ChannelCommunicationService.Handlers
{
    [TestClass]
    public class FriendConnectionDataHandlerTests
    {
        private const long Traveller = 9999;
        private TestWorld World;
        private ClientSession _friend;
        private ClientSession _stranger;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _friend = await World.CreateSessionAsync();
            _stranger = await World.CreateSessionAsync();
            var sessions = new[] { _friend, _stranger };
            World.Freeze<Mock<ISessionRegistry>>().Setup(s => s.GetSessions(It.IsAny<Func<ClientSession, bool>?>()))
                .Returns((Func<ClientSession, bool>? predicate) => predicate == null ? sessions : sessions.Where(predicate));
            foreach (var session in sessions)
            {
                session.LastPackets.Clear();
            }
        }

        [TestMethod]
        public async Task ComingOnlineShowsTheChatLineThenTheListUpdate()
        {
            await TellAsync(true);

            Assert.HasCount(2, _friend.LastPackets);
            Assert.IsInstanceOfType<Sayi2Packet>(_friend.LastPackets.First());
            PacketAssert.AreEqual(new Sayi2Packet
            {
                VisualType = VisualType.Player,
                VisualId = _friend.Character.CharacterId,
                Type = SayColorType.Yellow,
                Message = Game18NConstString.IsOnline,
                ArgumentType = 1,
                Game18NArguments = { "Traveller" }
            }, _friend.LastPackets.OfType<Sayi2Packet>().Single());
            PacketAssert.AreEqual(ListUpdate(true), _friend.LastPackets.OfType<FinfoPacket>().Single());
            Assert.IsEmpty(_stranger.LastPackets);
        }

        [TestMethod]
        public async Task GoingOfflineShowsTheListUpdateAlone()
        {
            await TellAsync(false);

            Assert.HasCount(1, _friend.LastPackets);
            PacketAssert.AreEqual(ListUpdate(false), _friend.LastPackets.OfType<FinfoPacket>().Single());
            Assert.IsEmpty(_stranger.LastPackets);
        }

        private Task TellAsync(bool isConnected) =>
            World.Create<FriendConnectionDataMessageChannelCommunicationMessageHandler>().Handle(new FriendConnectionData
            {
                CharacterId = Traveller,
                Name = "Traveller",
                IsConnected = isConnected,
                FriendIds = [_friend.Character.CharacterId]
            });

        private static FinfoPacket ListUpdate(bool isConnected) => new()
        {
            FriendList = [new FinfoSubPackets { CharacterId = Traveller, IsConnected = isConnected, CharacterName = "Traveller" }]
        };
    }
}
