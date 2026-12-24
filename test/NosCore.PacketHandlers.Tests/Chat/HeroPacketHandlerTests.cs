//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterRankingService;
using NosCore.PacketHandlers.Chat;
using NosCore.Packets.ClientPackets.Chat;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Chat
{
    [TestClass]
    public class HeroPacketHandlerTests
    {
        private TestWorld World;
        private HeroPacketHandler Handler;
        private ClientSession Session;
        private Mock<IPubSubHub> PubSubHub;
        private Mock<ICharacterRankingService> Ranking;
        private readonly List<IPacket> Serialized = new();
        private readonly List<PostedPacket> Posted = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            PubSubHub = new Mock<IPubSubHub>();
            Ranking = new Mock<ICharacterRankingService>();
            var serializer = new Mock<ISerializer>();

            serializer.Setup(x => x.Serialize(It.IsAny<IEnumerable<IPacket>>()))
                .Callback<IEnumerable<IPacket>>(packets => Serialized.AddRange(packets))
                .Returns("serialized");
            PubSubHub.Setup(x => x.SendMessageAsync(It.IsAny<IMessage>()))
                .Callback<IMessage>(message => Posted.Add((PostedPacket)message))
                .ReturnsAsync(true);

            Handler = new HeroPacketHandler(serializer.Object, PubSubHub.Object, Ranking.Object,
                World.Create<GameObject.Services.PenaltyService.PenaltyService>());
        }

        [TestMethod]
        public async Task TopThreePlayerMessageIsBroadcastToEveryChannel()
        {
            await new Spec("Top three player message is broadcast to every channel")
                .Given(SenderIsTopThree)
                .WhenAsync(SendingAHeroMessage)
                .Then(HeroMessageShouldBePostedToPlayersAllowingHeroChat)
                .And(SenderShouldNotBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PlayerOutsideTopThreeIsRefused()
        {
            await new Spec("Player outside top three is refused")
                .Given(SenderIsNotTopThree)
                .WhenAsync(SendingAHeroMessage)
                .Then(SenderShouldBeRefused)
                .And(NothingShouldBePosted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EmptyMessageIsIgnored()
        {
            await new Spec("Empty message is ignored")
                .Given(SenderIsTopThree)
                .WhenAsync(SendingAnEmptyHeroMessage)
                .Then(NothingShouldBePosted)
                .And(SenderShouldNotBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BlankMessageIsIgnored()
        {
            await new Spec("Blank message is ignored")
                .Given(SenderIsTopThree)
                .WhenAsync(SendingABlankHeroMessage)
                .Then(NothingShouldBePosted)
                .And(SenderShouldNotBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UnrankedPlayerIsRefused()
        {
            await new Spec("Unranked player is refused")
                .Given(SenderIsUnranked)
                .WhenAsync(SendingAHeroMessage)
                .Then(SenderShouldBeRefused)
                .And(NothingShouldBePosted)
                .ExecuteAsync();
        }

        private void SenderIsTopThree() => SetPlace(3);

        private void SenderIsNotTopThree() => SetPlace(4);

        private void SenderIsUnranked() => SetPlace(null);

        private void SetPlace(int? place)
        {
            var characterId = Session.Character.CharacterId;
            Ranking.Setup(x => x.GetReputationPlace(characterId)).Returns(place);
        }

        private Task SendingAHeroMessage() =>
            Handler.ExecuteAsync(new HeroPacket { Message = "  Hello heroes  " }, Session);

        private Task SendingAnEmptyHeroMessage() =>
            Handler.ExecuteAsync(new HeroPacket { Message = "" }, Session);

        private Task SendingABlankHeroMessage() =>
            Handler.ExecuteAsync(new HeroPacket { Message = "   " }, Session);

        private void HeroMessageShouldBePostedToPlayersAllowingHeroChat()
        {
            Assert.AreEqual(1, Posted.Count);
            Assert.AreEqual(ReceiverType.AllNoHeroBlocked, Posted[0].ReceiverType);
            Assert.AreEqual(Session.Character.CharacterId, Posted[0].SenderCharacter.NotNull().Id);
#pragma warning disable CS0618
            var msg = Serialized.OfType<MsgPacket>().Single();
#pragma warning restore CS0618
            Assert.AreEqual(MessageType.Hero, msg.Type);
            Assert.AreEqual($"[{Session.Character.Name}]:Hello heroes", msg.Message);
        }

        private void SenderShouldBeRefused()
        {
            var packet = Session.LastPackets.OfType<SayiPacket>().Single();
            Assert.AreEqual(Game18NConstString.OnlyTheTopThreePlayers, packet.Message);
            Assert.AreEqual(SayColorType.Red, packet.Type);
        }

        private void SenderShouldNotBeRefused() =>
            Assert.IsFalse(Session.LastPackets.OfType<SayiPacket>().Any());

        private void NothingShouldBePosted() =>
            PubSubHub.Verify(x => x.SendMessageAsync(It.IsAny<IMessage>()), Times.Never);
    }
}
