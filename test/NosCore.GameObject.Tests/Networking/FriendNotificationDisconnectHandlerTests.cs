//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;
using NosCore.GameObject.Services.FriendService;
using NosCore.Packets;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Relations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Networking
{
    [TestClass]
    public class FriendNotificationDisconnectHandlerTests
    {
        private TestWorld World;
        [TestMethod]
        public async Task FriendsAreToldWhoWentOfflineByName()
        {
            World = await TestWorld.CreateAsync();
            var session = await World.CreateSessionAsync();
            var characterId = session.Character.CharacterId;
            var friendHub = new Mock<IFriendHub>();
            friendHub.Setup(s => s.GetFriendsAsync(characterId)).ReturnsAsync(new List<CharacterRelationStatus>
            {
                new() { CharacterId = 2, RelationType = CharacterRelationType.Friend },
            });
            var pubSubHub = new Mock<IPubSubHub>();
            List<IMessage>? sent = null;
            pubSubHub.Setup(s => s.SendMessagesAsync(It.IsAny<List<IMessage>>()))
                .Callback<List<IMessage>>(m => sent = m)
                .ReturnsAsync(true);
            var packetTypes = new[] { typeof(FinfoPacket), typeof(FinfoSubPackets) };
            var serializer = new Serializer(packetTypes);

            await new FriendNotificationDisconnectHandler(new FriendStatusService(friendHub.Object, pubSubHub.Object, serializer))
                .HandleDisconnectAsync(session);

            var posted = (PostedPacket)sent.NotNull().Single();
            PacketAssert.AreEqual(new FinfoPacket
            {
                FriendList = [new FinfoSubPackets { CharacterId = characterId, IsConnected = false, CharacterName = session.Character.Name }],
            }, (FinfoPacket)new Deserializer(packetTypes).Deserialize(posted.Packet.NotNull()));
        }

        [TestMethod]
        public async Task FriendsAreNotToldOfAMoveToAnotherChannel()
        {
            World = await TestWorld.CreateAsync();
            var session = await World.CreateSessionAsync();
            var characterId = session.Character.CharacterId;
            var friendHub = World.Freeze<Mock<IFriendHub>>();
            friendHub.Setup(s => s.GetFriendsAsync(characterId)).ReturnsAsync(new List<CharacterRelationStatus>
            {
                new() { CharacterId = 2, RelationType = CharacterRelationType.Friend },
            });
            await session.HandOverAsync();

            await World.Create<FriendNotificationDisconnectHandler>().HandleDisconnectAsync(session);

            World.PubSubHub.Verify(s => s.SendMessagesAsync(It.IsAny<List<IMessage>>()), Times.Never);
        }
    }
}
