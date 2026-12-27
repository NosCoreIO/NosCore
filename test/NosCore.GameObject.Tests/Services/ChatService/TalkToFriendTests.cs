//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.Services.BlackListService;
using NosCore.Core;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.GameObject.Services.SubscriberCacheService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.ChatService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets.ClientPackets.Chat;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using SpecLight;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ChatService
{
    [TestClass]
    public class TalkToFriendTests
    {
        private TestWorld World;
        private NosCore.GameObject.Services.ChatService.ChatService Chat;
        private ClientSession Session;
        private ClientSession FriendSession;
        private Mock<IFriendHub> FriendHub;
        private Mock<IPubSubHub> PubSubHub;
        private Mock<ISerializer> Serializer;
        private Mock<ISessionRegistry> SessionRegistry;
        private NosCore.GameObject.Services.SubscriberCacheService.SubscriberCacheService SubscriberCache;
        private const long LeavingSessionId = 4242;
        private const long OfflineFriendId = 99998;
        private const long DifferentChannelFriendId = 99997;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            FriendSession = await World.CreateSessionAsync();
            FriendHub = new Mock<IFriendHub>();
            PubSubHub = World.Freeze<Mock<IPubSubHub>>();
            Serializer = new Mock<ISerializer>();
            SessionRegistry = new Mock<ISessionRegistry>();

            FriendHub.Setup(x => x.GetFriendsAsync(It.IsAny<long>()))
                .Returns(Task.FromResult(new List<CharacterRelationStatus>()));

            PubSubHub.Setup(x => x.GetSubscribersAsync())
                .Returns(Task.FromResult(new List<Subscriber>()));

            Serializer.Setup(x => x.Serialize(It.IsAny<IPacket[]>()))
                .Returns("serialized");

            SubscriberCache = World.Create<NosCore.GameObject.Services.SubscriberCacheService.SubscriberCacheService>();
            var channel = new Channel { ChannelId = 1, ClientName = "TestChannel", Host = "localhost" };

            Chat = new NosCore.GameObject.Services.ChatService.ChatService(
                new Mock<ILogger<NosCore.GameObject.Services.ChatService.ChatService>>().Object,
                World.LogLanguageLocalizer,
                Serializer.Object,
                FriendHub.Object,
                PubSubHub.Object,
                new Mock<IChannelHub>().Object,
                SubscriberCache,
                new Mock<IBlacklistCacheService>().Object,
                channel,
                World.GameLanguageLocalizer,
                SessionRegistry.Object,
                World.Create<IPenaltyService>(),
                new Mock<IScriptedInstanceService>().Object);
        }

        [TestMethod]
        public async Task SendingMessageToNonFriendShouldSayTheyAreNoFriend()
        {
            await new Spec("Sending message to non friend should say they are no friend")
                .Given(CharacterIsOnMap)
                .WhenAsync(SendingMessageToNonFriendAsync)
                .Then(ShouldBeToldTheyAreNoFriend)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SendingMessageToOfflineFriendShouldShowOfflineMessage()
        {
            await new Spec("Sending message to offline friend should show offline message")
                .Given(CharacterIsOnMap)
                .And(OfflineTargetIsFriend)
                .WhenAsync(SendingMessageToOfflineFriendAsync)
                .Then(ShouldReceiveFriendOfflineMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SendingMessageToFriendOnSameChannelShouldSendDirectly()
        {
            await new Spec("Sending message to friend on same channel should send directly")
                .Given(CharacterIsOnMap)
                .And(TargetIsFriend)
                .And(FriendIsOnSameChannel)
                .WhenAsync(SendingMessageToFriendAsync)
                .Then(FriendShouldReceiveMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SendingMessageToFriendOnDifferentChannelShouldUsePubSub()
        {
            await new Spec("Sending message to friend on different channel should use pubsub")
                .Given(CharacterIsOnMap)
                .And(DifferentChannelTargetIsFriend)
                .And(FriendIsOnDifferentChannel)
                .WhenAsync(SendingMessageToFriendOnDifferentChannelAsync)
                .Then(MessageShouldBeSentViaPubSub)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SendingMessageToFriendWhoIsLoggingOutShouldShowOfflineMessage()
        {
            await new Spec("Sending message to friend who is logging out should show offline message")
                .Given(CharacterIsOnMap)
                .And(TargetIsFriend)
                .And(FriendIsOnSameChannel)
                .And(FriendIsLoggingOut)
                .WhenAsync(SendingMessageToFriendAsync)
                .Then(ShouldReceiveFriendOfflineMessage)
                .And(FriendShouldNotReceiveMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SendingMessageToFriendWhoJustLeftThisChannelShouldShowOfflineMessage()
        {
            await new Spec("Sending message to friend who just left this channel should show offline message")
                .Given(CharacterIsOnMap)
                .And(DifferentChannelTargetIsFriend)
                .And(FriendIsStillListedAfterLeavingThisChannel)
                .WhenAsync(SendingMessageToFriendOnDifferentChannelAsync)
                .Then(ShouldReceiveFriendOfflineMessage)
                .And(NothingShouldBeSentViaPubSub)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LongMessageShouldBeTruncated()
        {
            await new Spec("Long message should be truncated")
                .Given(CharacterIsOnMap)
                .And(TargetIsFriend)
                .And(FriendIsOnSameChannel)
                .WhenAsync(SendingLongMessageToFriendAsync)
                .Then(FriendShouldReceiveMessage)
                .ExecuteAsync();
        }

        private void CharacterIsOnMap()
        {
            Session.Character.MapInstance = World.GetBaseMap(1);
        }

        private void TargetIsFriend()
        {
            FriendHub.Setup(x => x.GetFriendsAsync(It.IsAny<long>()))
                .Returns(Task.FromResult(new List<CharacterRelationStatus>
                {
                    new CharacterRelationStatus
                    {
                        CharacterId = FriendSession.Character.CharacterId
                    }
                }));
        }

        private void OfflineTargetIsFriend()
        {
            FriendHub.Setup(x => x.GetFriendsAsync(It.IsAny<long>()))
                .Returns(Task.FromResult(new List<CharacterRelationStatus>
                {
                    new CharacterRelationStatus
                    {
                        CharacterId = OfflineFriendId
                    }
                }));
        }

        private void DifferentChannelTargetIsFriend()
        {
            FriendHub.Setup(x => x.GetFriendsAsync(It.IsAny<long>()))
                .Returns(Task.FromResult(new List<CharacterRelationStatus>
                {
                    new CharacterRelationStatus
                    {
                        CharacterId = DifferentChannelFriendId
                    }
                }));
        }

        private void FriendIsOnSameChannel()
        {
            var friendCharacter = FriendSession.Character;
            SessionRegistry.Setup(x => x.TryGetCharacter(It.IsAny<System.Func<PlayerComponentBundle, bool>>(), out friendCharacter))
                .Returns(true);
        }

        private void FriendIsOnDifferentChannel()
        {
            PubSubHub.Setup(x => x.GetSubscribersAsync())
                .Returns(Task.FromResult(new List<Subscriber>
                {
                    new Subscriber
                    {
                        ConnectedCharacter = new Data.WebApi.Character
                        {
                            Id = DifferentChannelFriendId,
                            Name = "DifferentChannelFriend"
                        }
                    }
                }));
        }

        private void FriendIsLoggingOut()
        {
            FriendSession.Character.IsDisconnecting = true;
        }

        private void FriendIsStillListedAfterLeavingThisChannel()
        {
            SubscriberCache.Forget(LeavingSessionId);
            PubSubHub.Setup(x => x.GetSubscribersAsync())
                .Returns(Task.FromResult(new List<Subscriber>
                {
                    new Subscriber
                    {
                        Id = LeavingSessionId,
                        ConnectedCharacter = new Data.WebApi.Character
                        {
                            Id = DifferentChannelFriendId,
                            Name = "LeavingFriend"
                        }
                    }
                }));
        }

        private async Task SendingMessageToNonFriendAsync()
        {
            await Chat.TalkToFriendAsync(Session, 99999, "Hello friend!");
        }

        private async Task SendingMessageToOfflineFriendAsync()
        {
            await Chat.TalkToFriendAsync(Session, OfflineFriendId, "Hello friend!");
        }

        private async Task SendingMessageToFriendAsync()
        {
            await Chat.TalkToFriendAsync(Session, FriendSession.Character.CharacterId, "Hello friend!");
        }

        private async Task SendingMessageToFriendOnDifferentChannelAsync()
        {
            await Chat.TalkToFriendAsync(Session, DifferentChannelFriendId, "Hello friend!");
        }

        private async Task SendingLongMessageToFriendAsync()
        {
            var longMessage = new string('a', 100);
            await Chat.TalkToFriendAsync(Session, FriendSession.Character.CharacterId, longMessage);
        }

        private void ShouldBeToldTheyAreNoFriend()
        {
            Assert.AreEqual(World.GameLanguageLocalizer[LanguageKey.NOT_IN_FRIENDLIST, Session.Account.Language], Session.LastPackets.OfType<InfoPacket>().Single().Message);
        }

        private void ShouldReceiveFriendOfflineMessage()
        {
            var packet = Session.LastPackets.OfType<InfoiPacket>().FirstOrDefault();
            Assert.IsNotNull(packet);
            Assert.AreEqual(Game18NConstString.FriendOffline, packet.Message);
        }

        private void FriendShouldReceiveMessage()
        {
            Assert.IsTrue(FriendSession.LastPackets.Count > 0);
        }

        private void FriendShouldNotReceiveMessage()
        {
            Assert.AreEqual(0, FriendSession.LastPackets.Count);
        }

        private void NothingShouldBeSentViaPubSub()
        {
            PubSubHub.Verify(x => x.SendMessageAsync(It.IsAny<NosCore.GameObject.InterChannelCommunication.Messages.PostedPacket>()), Times.Never);
        }

        private void MessageShouldBeSentViaPubSub()
        {
            PubSubHub.Verify(x => x.SendMessageAsync(It.IsAny<NosCore.GameObject.InterChannelCommunication.Messages.PostedPacket>()), Times.Once);
        }
    }
}
