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
using NosCore.GameObject.Services.FriendService;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Relations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.FriendService
{
    [TestClass]
    public class FriendStatusServiceTests
    {
        private const long FriendId = 42;
        private TestWorld World;
        private ClientSession Session;
        private readonly List<List<IPacket>> _posts = [];
        private readonly List<long> _receivers = [];
        private Mock<IFriendHub> _friends;
        private Mock<IPubSubHub> _pubSub;
        private Mock<ISerializer> _serializer;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            var characterId = Session.Character.VisualId;
            _friends = new Mock<IFriendHub>();
            _friends.Setup(f => f.GetFriendsAsync(characterId)).ReturnsAsync(
            [
                new CharacterRelationStatus { CharacterId = FriendId, CharacterName = "Friend", IsConnected = true }
            ]);
            _serializer = new Mock<ISerializer>();
            _serializer.Setup(s => s.Serialize(It.IsAny<IEnumerable<IPacket>>()))
                .Callback((IEnumerable<IPacket> packets) => _posts.Add([.. packets]))
                .Returns(string.Empty);
            _pubSub = new Mock<IPubSubHub>();
            _pubSub.Setup(p => p.SendMessagesAsync(It.IsAny<List<IMessage>>()))
                .Callback((List<IMessage> messages) => _receivers.AddRange(messages.Select(m => ((PostedPacket)m).ReceiverCharacter?.Id ?? 0)))
                .ReturnsAsync(true);
        }

        [TestMethod]
        public async Task ComingOnlinePostsTheChatLineAndTheListUpdateApart()
        {
            await new Spec("A friend is sent the online line and the friend-list update as two posts")
                .WhenAsync(TheCharacterComesOnline)
                .Then(TheFriendShouldGetTheChatLineThenTheListUpdateInSeparatePosts)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GoingOfflinePostsTheListUpdateAlone()
        {
            await new Spec("A friend is sent only the friend-list update when the character leaves")
                .WhenAsync(TheCharacterGoesOffline)
                .Then(TheFriendShouldGetOnlyTheListUpdate)
                .ExecuteAsync();
        }

        private Task TheCharacterComesOnline() =>
            new FriendStatusService(_friends.Object, _pubSub.Object, _serializer.Object).NotifyFriendsAsync(Session.Character, true);

        private Task TheCharacterGoesOffline() =>
            new FriendStatusService(_friends.Object, _pubSub.Object, _serializer.Object).NotifyFriendsAsync(Session.Character, false);

        private void TheFriendShouldGetTheChatLineThenTheListUpdateInSeparatePosts()
        {
            Assert.AreEqual(2, _posts.Count);
            Assert.IsTrue(_posts.All(p => p.Count == 1));
            Assert.IsInstanceOfType<Sayi2Packet>(_posts[0][0]);
            Assert.IsInstanceOfType<FinfoPacket>(_posts[1][0]);
            CollectionAssert.AreEqual(new[] { FriendId, FriendId }, _receivers);
        }

        private void TheFriendShouldGetOnlyTheListUpdate()
        {
            Assert.AreEqual(1, _posts.Count);
            Assert.IsInstanceOfType<FinfoPacket>(_posts.Single().Single());
        }
    }
}
