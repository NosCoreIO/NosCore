//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.Core;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.BlacklistHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.GameObject.Services.BlackListService;
using NosCore.GameObject.Services.SubscriberCacheService;
using NosCore.GameObject.Services.ChatService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets.ClientPackets.Chat;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using SpecLight;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Tests.Services.ChatService
{
    [TestClass]
    public class WhisperTests
    {
        private TestWorld World;
        private NosCore.GameObject.Services.ChatService.ChatService Chat;
        private ClientSession Session;
        private ClientSession TargetSession;
        private Mock<IBlacklistHub> BlacklistHub;
        private Mock<IPubSubHub> PubSubHub;
        private Mock<ISerializer> Serializer;
        private readonly Channel Channel = new() { ClientName = "TestChannel", Host = "localhost", Port = 1339 };
        private string? Delivered;
        private Mock<IChannelHub> ChannelHub;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            TargetSession = await World.CreateSessionAsync();
            BlacklistHub = World.Freeze<Mock<IBlacklistHub>>();
            PubSubHub = World.Freeze<Mock<IPubSubHub>>();
            ChannelHub = World.Freeze<Mock<IChannelHub>>();
            ChannelHub.Setup(x => x.GetCommunicationChannels()).ReturnsAsync(() =>
            [
                new ChannelInfo { Id = 3, Host = "localhost", Port = 1337, Type = ServerType.WorldServer },
                new ChannelInfo { Id = 4, Host = "localhost", Port = 1338, Type = ServerType.WorldServer, IsAct4 = true },
                new ChannelInfo { Id = 5, Host = "localhost", Port = 1339, Type = ServerType.WorldServer },
            ]);
            Serializer = new Mock<ISerializer>();

            BlacklistHub.Setup(x => x.GetBlacklistedAsync(It.IsAny<long>()))
                .Returns(Task.FromResult(new List<CharacterRelationStatus>()));

            PubSubHub.Setup(x => x.GetSubscribersAsync())
                .Returns(Task.FromResult(new List<Subscriber>()));

            Serializer.Setup(x => x.Serialize(It.IsAny<IPacket[]>()))
                .Callback<IEnumerable<IPacket>>(p => Delivered = (p.Single() as SpeakPacket)?.Message)
                .Returns("serialized");

            Chat = new NosCore.GameObject.Services.ChatService.ChatService(
                new Mock<ILogger<NosCore.GameObject.Services.ChatService.ChatService>>().Object,
                World.LogLanguageLocalizer,
                Serializer.Object,
                new Mock<IFriendHub>().Object,
                PubSubHub.Object,
                ChannelHub.Object,
                World.Create<NosCore.GameObject.Services.SubscriberCacheService.SubscriberCacheService>(),
                World.Create<BlacklistCacheService>(),
                Channel,
                World.GameLanguageLocalizer,
                World.SessionRegistry,
                World.Create<IPenaltyService>(),
                new Mock<IScriptedInstanceService>().Object);
        }

        [TestMethod]
        public async Task WhisperingToNonExistentPlayerShouldShowNotPlayingMessage()
        {
            await new Spec("Whispering to nonexistent player should show not playing message")
                .Given(CharacterIsOnMap)
                .WhenAsync(WhisperingToNonExistentPlayer)
                .Then(ShouldSeeTheWhisperBeforeTheNotPlayingMessage)
                .And(NoMessageShouldBeSentViaPubSub)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WhisperingToBlacklistedPlayerShouldShowBlacklistMessage()
        {
            await new Spec("Whispering to blacklisted player should show blacklist message")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnline)
                .And(TargetIsBlacklisted)
                .WhenAsync(WhisperingToTarget)
                .Then(ShouldReceiveBlacklistMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WhisperingToPlayerWhoBlacklistedTheSenderShouldBeRefused()
        {
            await new Spec("Whispering to a player who blacklisted the sender should be refused")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnline)
                .And(TargetBlacklistedTheSender)
                .WhenAsync(WhisperingToTarget)
                .Then(ShouldReceiveBlacklistMessage)
                .And(NoMessageShouldBeSentViaPubSub)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WhisperingToPlayerWhoBlacklistedSomeoneElseShouldSendMessage()
        {
            await new Spec("Whispering to a player who blacklisted someone else should send the message")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnline)
                .And(TargetBlacklistedSomeoneElse)
                .WhenAsync(WhisperingToTarget)
                .Then(MessageShouldBeSentViaPubSub)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WhisperingToOnlinePlayerShouldSendMessage()
        {
            await new Spec("Whispering to online player should send message")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnline)
                .WhenAsync(WhisperingToTarget)
                .Then(ShouldSeeTheWhisperOnce)
                .And(MessageShouldBeSentViaPubSub)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWhisperReachesThePlayerWhoseNameTheClientShowsWithItsOwnLetters()
        {
            await new Spec("A whisper reaches the player whose name the client shows with its own letters")
                .Given(CharacterIsOnMap)
                .And(APlayerIsOnlineAs_, "Łukasz")
                .WhenAsync(WhisperingTo_, "Lukasz")
                .Then(MessageShouldBeSentTo_, "Łukasz")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WhisperingToPlayerWhoBlocksWhispersShouldBeRefused()
        {
            await new Spec("Whispering to a player who blocks whispers should be refused")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnlineBlockingWhispers)
                .WhenAsync(WhisperingToTarget)
                .Then(ShouldReceiveOnlyTheRefusal)
                .And(NoMessageShouldBeSentViaPubSub)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheWhisperIsDeliveredWithoutATrailingSpace()
        {
            await new Spec("The whisper is delivered without a trailing space")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnline)
                .WhenAsync(WhisperingToTarget)
                .Then(TheWhisperShouldBe_, "Hello there!")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WhisperMessageShouldBeTruncatedIfTooLong()
        {
            await new Spec("Whisper message should be truncated if too long")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnline)
                .WhenAsync(WhisperingLongMessageToTarget)
                .Then(MessageShouldBeSentViaPubSub)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RepeatedWhispersWithinTheCacheWindowAskTheHubsOnce()
        {
            await new Spec("Repeated whispers within the cache window ask the hubs once")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnline)
                .WhenAsync(WhisperingToTarget)
                .AndAsync(WhisperingToTarget)
                .Then(HubsShouldBeAskedOnce)
                .And(BothMessagesShouldBeSentViaPubSub)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANewBlacklistEntryAppliesOnceTheCacheWindowHasPassed()
        {
            await new Spec("A new blacklist entry applies once the cache window has passed")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnline)
                .AndAsync(WhisperingToTarget)
                .And(TargetIsBlacklisted)
                .And(TheCacheWindowPasses)
                .WhenAsync(WhisperingToTarget)
                .Then(ShouldReceiveBlacklistMessage)
                .And(MessageShouldBeSentViaPubSub)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWhisperToSomeoneWhoArrivedInsideTheCacheWindowIsDelivered()
        {
            await new Spec("A whisper to someone who arrived inside the cache window is delivered")
                .Given(CharacterIsOnMap)
                .And(NobodyIsOnline)
                .AndAsync(WhisperingToTarget)
                .And(TargetIsOnline)
                .WhenAsync(WhisperingToTarget)
                .Then(MessageShouldBeSentViaPubSub)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WhisperingToYourselfIsNotDeliveredBack()
        {
            await new Spec("Whispering to yourself shows the line once and delivers nothing")
                .Given(CharacterIsOnMap)
                .And(TheSenderIsOnline)
                .WhenAsync(WhisperingToYourself)
                .Then(ShouldSeeTheWhisperOnce)
                .And(NoMessageShouldBeSentViaPubSub)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWhisperFromTheAct4ChannelNamesIt51()
        {
            await new Spec("A whisper from the Act 4 channel to another channel names it channel 51")
                .Given(CharacterIsOnMap)
                .And(TheSenderIsOnTheAct4Channel)
                .And(TheTargetIsOnAnotherChannel)
                .WhenAsync(WhisperingToTheFarawayTarget)
                .Then(TheWhisperShouldEndWith_, ": 51>")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWhisperFromAnOrdinaryChannelNamesItAsTheListDoes()
        {
            await new Spec("A whisper from an ordinary channel names it as the channel list does")
                .Given(CharacterIsOnMap)
                .And(TheTargetIsOnAnotherChannel)
                .WhenAsync(WhisperingToTheFarawayTarget)
                .Then(TheWhisperShouldEndWith_, ": 2>")
                .ExecuteAsync();
        }

        private void TheSenderIsOnTheAct4Channel()
        {
            Channel.Port = 1338;
            Channel.IsAct4 = true;
        }

        private void TheTargetIsOnAnotherChannel()
        {
            PubSubHub.Setup(x => x.GetSubscribersAsync())
                .Returns(Task.FromResult(new List<Subscriber>
                {
                    new Subscriber
                    {
                        ConnectedCharacter = new Data.WebApi.Character { Id = 999_999, Name = "Faraway" }
                    }
                }));
        }

        private async Task WhisperingToTheFarawayTarget()
        {
            await Chat.WhisperAsync(Session, "Faraway Hello there!");
        }

        private void TheWhisperShouldEndWith_(string suffix)
        {
            Assert.IsNotNull(Delivered);
            Assert.IsTrue(Delivered.EndsWith(suffix), Delivered);
        }

        private void TheWhisperShouldBe_(string expected)
        {
            Assert.AreEqual(expected, Delivered);
        }

        private void TheSenderIsOnline()
        {
            PubSubHub.Setup(x => x.GetSubscribersAsync())
                .Returns(Task.FromResult(new List<Subscriber>
                {
                    new Subscriber
                    {
                        ConnectedCharacter = new Data.WebApi.Character
                        {
                            Id = Session.Character.CharacterId,
                            Name = Session.Character.Name
                        }
                    }
                }));
        }

        private async Task WhisperingToYourself()
        {
            await Chat.WhisperAsync(Session, $"{Session.Character.Name} Hello there!");
        }

        private void NobodyIsOnline()
        {
            PubSubHub.Setup(x => x.GetSubscribersAsync()).Returns(Task.FromResult(new List<Subscriber>()));
        }

        private void TheCacheWindowPasses()
        {
            World.Clock.Advance(BlacklistCacheService.CacheDuration);
        }

        private void HubsShouldBeAskedOnce()
        {
            PubSubHub.Verify(x => x.GetSubscribersAsync(), Times.Once);
            var senderId = Session.Character.VisualId;
            var targetId = TargetSession.Character.CharacterId;
            BlacklistHub.Verify(x => x.GetBlacklistedAsync(senderId), Times.Once);
            BlacklistHub.Verify(x => x.GetBlacklistedAsync(targetId), Times.Once);
        }

        private void BothMessagesShouldBeSentViaPubSub()
        {
            PubSubHub.Verify(x => x.SendMessageAsync(It.IsAny<NosCore.GameObject.InterChannelCommunication.Messages.PostedPacket>()), Times.Exactly(2));
        }

        private void CharacterIsOnMap()
        {
            Session.Character.MapInstance = World.GetBaseMap(1);
        }

        private void TargetIsOnline() => APlayerIsOnlineAs_(TargetSession.Character.Name);

        private void APlayerIsOnlineAs_(string name)
        {
            PubSubHub.Setup(x => x.GetSubscribersAsync())
                .Returns(Task.FromResult(new List<Subscriber>
                {
                    new Subscriber
                    {
                        ConnectedCharacter = new Data.WebApi.Character
                        {
                            Id = TargetSession.Character.CharacterId,
                            Name = name
                        }
                    }
                }));
        }

        private void TargetIsOnlineBlockingWhispers()
        {
            PubSubHub.Setup(x => x.GetSubscribersAsync())
                .Returns(Task.FromResult(new List<Subscriber>
                {
                    new Subscriber
                    {
                        ConnectedCharacter = new Data.WebApi.Character
                        {
                            Id = TargetSession.Character.CharacterId,
                            Name = TargetSession.Character.Name,
                            WhisperBlocked = true
                        }
                    }
                }));
        }

        private void TargetIsBlacklisted()
        {
            BlacklistHub.Setup(x => x.GetBlacklistedAsync(It.IsAny<long>()))
                .Returns(Task.FromResult(new List<CharacterRelationStatus>
                {
                    new CharacterRelationStatus
                    {
                        CharacterId = TargetSession.Character.CharacterId
                    }
                }));
        }

        private void TargetBlacklistedTheSender()
        {
            var targetId = TargetSession.Character.CharacterId;
            BlacklistHub.Setup(x => x.GetBlacklistedAsync(targetId))
                .Returns(Task.FromResult(new List<CharacterRelationStatus>
                {
                    new CharacterRelationStatus { CharacterId = Session.Character.CharacterId }
                }));
        }

        private void TargetBlacklistedSomeoneElse()
        {
            var targetId = TargetSession.Character.CharacterId;
            BlacklistHub.Setup(x => x.GetBlacklistedAsync(targetId))
                .Returns(Task.FromResult(new List<CharacterRelationStatus>
                {
                    new CharacterRelationStatus { CharacterId = Session.Character.CharacterId + 1000 }
                }));
        }

        private async Task WhisperingToNonExistentPlayer()
        {
            await Chat.WhisperAsync(Session, "NonExistentPlayer Hello there!");
        }

        private Task WhisperingToTarget() => WhisperingTo_(TargetSession.Character.Name);

        private Task WhisperingTo_(string name) => Chat.WhisperAsync(Session, $"{name} Hello there!");

        private void MessageShouldBeSentTo_(string name) =>
            PubSubHub.Verify(x => x.SendMessageAsync(It.Is<NosCore.GameObject.InterChannelCommunication.Messages.PostedPacket>(
                p => p.ReceiverCharacter != null && p.ReceiverCharacter.Name == name)), Times.Once);

        private async Task WhisperingLongMessageToTarget()
        {
            var longMessage = new string('a', 100);
            await Chat.WhisperAsync(Session, $"{TargetSession.Character.Name} {longMessage}");
        }

        private SpeakPacket Echo => new()
        {
            VisualType = VisualType.Player,
            VisualId = Session.Character.VisualId,
            SpeakType = SpeakType.Player,
            EntityName = Session.Character.Name,
            Message = "Hello there!"
        };

        private void ShouldSeeTheWhisperOnce() => PacketAssert.AreEqual(Echo, Session.LastPackets.Single());

        private void ShouldSeeTheWhisperBeforeTheNotPlayingMessage()
        {
            var sent = Session.LastPackets.ToList();
            Assert.HasCount(2, sent);
            PacketAssert.AreEqual(Echo, sent[0]);
            PacketAssert.AreEqual(new Infoi2Packet
            {
                Message = Game18NConstString.IsNotPlaying,
                ArgumentType = 1,
                Game18NArguments = { "NonExistentPlayer" }
            }, sent[1]);
        }

        private void ShouldReceiveBlacklistMessage()
        {
            var packet = Session.LastPackets.OfType<InfoiPacket>().FirstOrDefault();
            Assert.IsNotNull(packet);
            Assert.AreEqual(Game18NConstString.AlreadyBlacklisted, packet.Message);
        }

        private void ShouldReceiveOnlyTheRefusal() =>
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.ThisPersonRefuseWhisper },
                Session.LastPackets.Single());

        private void NoMessageShouldBeSentViaPubSub()
        {
            PubSubHub.Verify(x => x.SendMessageAsync(It.IsAny<NosCore.GameObject.InterChannelCommunication.Messages.PostedPacket>()), Times.Never);
        }

        private void MessageShouldBeSentViaPubSub()
        {
            PubSubHub.Verify(x => x.SendMessageAsync(It.IsAny<NosCore.GameObject.InterChannelCommunication.Messages.PostedPacket>()), Times.Once);
        }
    }
}
