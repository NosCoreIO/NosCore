//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.InterChannelCommunication.Messages;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Guri;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SaveService;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using ClientGuriPacket = NosCore.Packets.ClientPackets.UI.GuriPacket;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Marriage
{
    [TestClass]
    public class MarriageHandlerTests
    {
        private const short ArrowVNum = 1981;
        private const short LetterVNum = 1982;

        private TestWorld World;
        private ClientSession _proposer;
        private ClientSession _beloved;
        private Mock<IFriendHub> _friendHub;
        private Mock<ISessionRegistry> _sessionRegistry;
        private long _proposerId;
        private long _belovedId;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.UseReal<IItemDeliveryService, ItemDeliveryService>();
            _proposer = await World.CreateSessionAsync();
            _beloved = await World.CreateSessionAsync();
            _proposerId = _proposer.Character.CharacterId;
            _belovedId = _beloved.Character.CharacterId;
            _friendHub = World.Freeze<Mock<IFriendHub>>();
            _friendHub.Setup(s => s.GetFriendsAsync(It.IsAny<long>())).ReturnsAsync(new List<CharacterRelationStatus>());
            World.Freeze<Mock<IPubSubHub>>().Setup(s => s.GetSubscribersAsync()).ReturnsAsync(new List<Subscriber>());
            _sessionRegistry = World.Freeze<Mock<ISessionRegistry>>();
            _sessionRegistry.Setup(s => s.GetSessionByCharacterId(_proposerId)).Returns(_proposer);
            _sessionRegistry.Setup(s => s.GetSessionByCharacterId(_belovedId)).Returns(_beloved);
            _sessionRegistry.Setup(s => s.GetSessions(It.IsAny<Func<ClientSession, bool>?>())).Returns([_proposer, _beloved]);
        }

        [TestMethod]
        public async Task TheArrowAsksBeforeProposing()
        {
            Befriend();
            var arrow = Give(_proposer, ArrowVNum, ItemEffectType.MarriageProposal);

            await ProposeAsync(arrow, 0);

            var question = _proposer.LastPackets.OfType<Qnai2Packet>().Single();
            Assert.AreEqual(Game18NConstString.AskPropose, question.Question);
            Assert.AreEqual(1, _proposer.Character.Inventory.CountItem(ArrowVNum));
            Assert.IsFalse(_beloved.LastPackets.OfType<Dlgi2Packet>().Any());
        }

        [TestMethod]
        public async Task AConfirmedProposalUsesTheArrowAndAsksTheBeloved()
        {
            Befriend();
            var arrow = Give(_proposer, ArrowVNum, ItemEffectType.MarriageProposal);

            await ProposeAsync(arrow, 2);

            Assert.AreEqual(0, _proposer.Character.Inventory.CountItem(ArrowVNum));
            var dialog = _beloved.LastPackets.OfType<Dlgi2Packet>().Single();
            Assert.AreEqual(Game18NConstString.AskAcceptPropose, dialog.Question);
            var yes = (ClientGuriPacket)dialog.YesPacket.NotNull();
            Assert.AreEqual(GuriPacketType.Wedding, yes.Type);
            Assert.AreEqual(1, yes.Argument);
            Assert.AreEqual(_proposerId, yes.VisualId);
        }

        [TestMethod]
        public async Task OnlyAFriendCanBeProposedTo()
        {
            var arrow = Give(_proposer, ArrowVNum, ItemEffectType.MarriageProposal);

            await ProposeAsync(arrow, 2);

            Assert.AreEqual(1, _proposer.Character.Inventory.CountItem(ArrowVNum));
            Assert.IsTrue(_proposer.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.SelectAppropriateTarget));
        }

        [TestMethod]
        public async Task AMarriedPlayerCannotPropose()
        {
            _friendHub.Setup(s => s.GetFriendsAsync(_proposerId)).ReturnsAsync(new List<CharacterRelationStatus>
            {
                new() { CharacterId = _belovedId, RelationType = CharacterRelationType.Friend },
                new() { CharacterId = 99, RelationType = CharacterRelationType.Spouse }
            });
            var arrow = Give(_proposer, ArrowVNum, ItemEffectType.MarriageProposal);

            await ProposeAsync(arrow, 2);

            Assert.AreEqual(1, _proposer.Character.Inventory.CountItem(ArrowVNum));
            Assert.IsTrue(_proposer.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.AlreadyMarried));
        }

        [TestMethod]
        public async Task AcceptingTheProposalMarriesTheCouple()
        {
            Befriend();
            _friendHub.Setup(s => s.MarryAsync(It.IsAny<long>(), It.IsAny<long>())).ReturnsAsync(true);
            await ProposeAsync(Give(_proposer, ArrowVNum, ItemEffectType.MarriageProposal), 2);

            await AnswerAsync(1);

            _friendHub.Verify(s => s.MarryAsync(_proposerId, _belovedId), Times.Once);
            var announcement = _proposer.LastPackets.OfType<Msgi2Packet>().Single(p => p.Message == Game18NConstString.PlayersMarried);
            CollectionAssert.AreEqual(new object[] { _proposer.Character.Name, _beloved.Character.Name }, announcement.Game18NArguments.ToList());
        }

        [TestMethod]
        public async Task TheCoupleKnowEachOtherAsSpousesUntilTheySeparate()
        {
            Befriend();
            _friendHub.Setup(s => s.MarryAsync(_proposerId, _belovedId)).Callback(Marry).ReturnsAsync(true);
            _friendHub.Setup(s => s.SeparateAsync(_proposerId)).Callback(Befriend).ReturnsAsync(_belovedId);

            await ProposeAsync(Give(_proposer, ArrowVNum, ItemEffectType.MarriageProposal), 2);
            await AnswerAsync(1);

            Assert.AreEqual(_belovedId, _proposer.Character.SpouseId);
            Assert.AreEqual(_proposerId, _beloved.Character.SpouseId);

            await SeparateAsync(Give(_proposer, LetterVNum, ItemEffectType.MarriageSeparation), 1);

            Assert.IsNull(_proposer.Character.SpouseId);
            Assert.IsNull(_beloved.Character.SpouseId);
        }

        [TestMethod]
        public async Task DecliningTheProposalMarriesNobody()
        {
            Befriend();
            await ProposeAsync(Give(_proposer, ArrowVNum, ItemEffectType.MarriageProposal), 2);

            await AnswerAsync(0);

            _friendHub.Verify(s => s.MarryAsync(It.IsAny<long>(), It.IsAny<long>()), Times.Never);
            Assert.IsTrue(_proposer.LastPackets.OfType<Msgi2Packet>().Any(p => p.Message == Game18NConstString.ProposalDeclined));
        }

        [TestMethod]
        [DataRow(1, true)]
        [DataRow(0, false)]
        public async Task OnlyAYesToAProposalThatIsGoneIsRefused(int answer, bool told)
        {
            await AnswerAsync(answer);

            _friendHub.Verify(s => s.MarryAsync(It.IsAny<long>(), It.IsAny<long>()), Times.Never);
            Assert.AreEqual(told, _beloved.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.CannotAcceptProposal));
        }

        [TestMethod]
        public async Task AcceptingAProposerWhoLeftTheGameIsRefused()
        {
            Befriend();
            await ProposeAsync(Give(_proposer, ArrowVNum, ItemEffectType.MarriageProposal), 2);
            _sessionRegistry.Setup(s => s.GetSessionByCharacterId(_proposerId)).Returns(() => null);

            await AnswerAsync(1);

            _friendHub.Verify(s => s.MarryAsync(It.IsAny<long>(), It.IsAny<long>()), Times.Never);
            Assert.IsTrue(_beloved.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.CannotAcceptProposal));
        }

        [TestMethod]
        public async Task AProposalIsAnsweredOnlyOnce()
        {
            Befriend();
            _friendHub.Setup(s => s.MarryAsync(It.IsAny<long>(), It.IsAny<long>())).ReturnsAsync(true);
            await ProposeAsync(Give(_proposer, ArrowVNum, ItemEffectType.MarriageProposal), 2);

            await AnswerAsync(1);
            await AnswerAsync(1);

            _friendHub.Verify(s => s.MarryAsync(It.IsAny<long>(), It.IsAny<long>()), Times.Once);
        }

        [TestMethod]
        public async Task TheLetterAsksBeforeSeparating()
        {
            Marry();
            var letter = Give(_proposer, LetterVNum, ItemEffectType.MarriageSeparation);

            await SeparateAsync(letter, 0);

            Assert.AreEqual(Game18NConstString.AskSeparateSpouse, _proposer.LastPackets.OfType<QnaiPacket>().Single().Question);
            _friendHub.Verify(s => s.SeparateAsync(It.IsAny<long>()), Times.Never);
        }

        [TestMethod]
        public async Task TheLetterSeparatesTheCouple()
        {
            Marry();
            _friendHub.Setup(s => s.SeparateAsync(_proposerId)).ReturnsAsync(_belovedId);
            var letter = Give(_proposer, LetterVNum, ItemEffectType.MarriageSeparation);

            await SeparateAsync(letter, 1);

            Assert.AreEqual(0, _proposer.Character.Inventory.CountItem(LetterVNum));
            Assert.IsTrue(_proposer.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.SpouseSeparated));
        }

        [TestMethod]
        public async Task TheLetterSeparatesACoupleWhoseOtherHalfIsLeaving()
        {
            Marry();
            _friendHub.Setup(s => s.SeparateAsync(_proposerId)).ReturnsAsync(_belovedId);
            var letter = Give(_proposer, LetterVNum, ItemEffectType.MarriageSeparation);
            await _beloved.ClearPlayerEntityAsync();

            await SeparateAsync(letter, 1);

            World.Freeze<Mock<IPubSubHub>>().Verify(s => s.SendMessageAsync(It.Is<IMessage>(m => m is RelationsChangedData)), Times.Once);
        }

        [TestMethod]
        public async Task TheLetterIsStoredAsUsedBeforeTheSeparation()
        {
            Marry();
            var lettersWhenSeparating = -1;
            _friendHub.Setup(s => s.SeparateAsync(_proposerId)).ReturnsAsync(() =>
            {
                lettersWhenSeparating = _proposer.Character.Inventory.CountItem(LetterVNum);
                return _belovedId;
            });

            await SeparateAsync(Give(_proposer, LetterVNum, ItemEffectType.MarriageSeparation), 1);

            Assert.AreEqual(0, lettersWhenSeparating);
            Mock.Get(World.Create<ISaveService>()).Verify(s => s.SaveAsync(_proposer), Times.Once);
        }

        [TestMethod]
        public async Task TheArrowIsStoredAsUsedBeforeTheBelovedIsAsked()
        {
            Befriend();
            Mock.Get(World.Create<ISaveService>()).Setup(s => s.SaveAsync(_proposer)).ReturnsAsync(false);

            await ProposeAsync(Give(_proposer, ArrowVNum, ItemEffectType.MarriageProposal), 2);

            Assert.AreEqual(1, _proposer.Character.Inventory.CountItem(ArrowVNum));
            Assert.IsFalse(_beloved.LastPackets.OfType<Dlgi2Packet>().Any());
        }

        [TestMethod]
        public async Task TheLetterIsKeptWithoutASpouse()
        {
            var letter = Give(_proposer, LetterVNum, ItemEffectType.MarriageSeparation);

            await SeparateAsync(letter, 1);

            Assert.AreEqual(1, _proposer.Character.Inventory.CountItem(LetterVNum));
            _friendHub.Verify(s => s.SeparateAsync(It.IsAny<long>()), Times.Never);
        }

        [TestMethod]
        public async Task AnArrowAimedAtOneselfIsRefused()
        {
            Befriend();
            var arrow = Give(_proposer, ArrowVNum, ItemEffectType.MarriageProposal);

            await ProposeToAsync(arrow, _proposerId, 2);

            Assert.AreEqual(1, _proposer.Character.Inventory.CountItem(ArrowVNum));
            Assert.IsTrue(_proposer.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.SelectAppropriateTarget));
        }

        [TestMethod]
        public async Task AnArrowAimedAtSomeoneOfflineIsRefused()
        {
            Befriend();
            var arrow = Give(_proposer, ArrowVNum, ItemEffectType.MarriageProposal);

            await ProposeToAsync(arrow, 999, 2);

            Assert.AreEqual(1, _proposer.Character.Inventory.CountItem(ArrowVNum));
            Assert.IsTrue(_proposer.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.SelectAppropriateTarget));
        }

        [TestMethod]
        public async Task AMarriedBelovedCannotBeProposedTo()
        {
            Befriend();
            _friendHub.Setup(s => s.GetFriendsAsync(_belovedId)).ReturnsAsync(new List<CharacterRelationStatus>
            {
                new() { CharacterId = _proposerId, RelationType = CharacterRelationType.Friend },
                new() { CharacterId = 99, RelationType = CharacterRelationType.Spouse }
            });
            var arrow = Give(_proposer, ArrowVNum, ItemEffectType.MarriageProposal);

            await ProposeAsync(arrow, 2);

            Assert.AreEqual(1, _proposer.Character.Inventory.CountItem(ArrowVNum));
            Assert.IsTrue(_proposer.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.PlayerAlreadyMarried));
            Assert.IsFalse(_beloved.LastPackets.OfType<Dlgi2Packet>().Any());
        }

        [TestMethod]
        public async Task AnotherItemIsNotAnArrow()
        {
            Befriend();
            var item = Give(_proposer, ArrowVNum, ItemEffectType.MarriageSeparation);

            await ProposeAsync(item, 2);

            Assert.AreEqual(1, _proposer.Character.Inventory.CountItem(ArrowVNum));
            Assert.IsFalse(_proposer.LastPackets.OfType<MsgiPacket>().Any());
            Assert.IsFalse(_beloved.LastPackets.OfType<Dlgi2Packet>().Any());
        }

        [TestMethod]
        public async Task TheLetterIsKeptWhenTheSeparationFails()
        {
            Marry();
            _friendHub.Setup(s => s.SeparateAsync(_proposerId)).ReturnsAsync((long?)null);
            var letter = Give(_proposer, LetterVNum, ItemEffectType.MarriageSeparation);

            await SeparateAsync(letter, 1);

            Assert.AreEqual(1, _proposer.Character.Inventory.CountItem(LetterVNum));
            Assert.IsFalse(_proposer.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.SpouseSeparated));
        }

        private void Befriend()
        {
            _friendHub.Setup(s => s.GetFriendsAsync(_proposerId)).ReturnsAsync(new List<CharacterRelationStatus>
            {
                new() { CharacterId = _belovedId, RelationType = CharacterRelationType.Friend }
            });
            _friendHub.Setup(s => s.GetFriendsAsync(_belovedId)).ReturnsAsync(new List<CharacterRelationStatus>
            {
                new() { CharacterId = _proposerId, RelationType = CharacterRelationType.Friend }
            });
        }

        private void Marry()
        {
            _friendHub.Setup(s => s.GetFriendsAsync(_proposerId)).ReturnsAsync(new List<CharacterRelationStatus>
            {
                new() { CharacterId = _belovedId, RelationType = CharacterRelationType.Spouse }
            });
            _friendHub.Setup(s => s.GetFriendsAsync(_belovedId)).ReturnsAsync(new List<CharacterRelationStatus>
            {
                new() { CharacterId = _proposerId, RelationType = CharacterRelationType.Spouse }
            });
        }

        private Task ProposeAsync(InventoryItemInstance arrow, byte mode) => ProposeToAsync(arrow, _belovedId, mode);

        private Task ProposeToAsync(InventoryItemInstance arrow, long targetId, byte mode) =>
            World.Create<MarriageProposalHandler>().HandleRoutedAsync(new ItemUsedEvent(_proposer, arrow, new UseItemPacket
            {
                VisualType = VisualType.Player,
                VisualId = targetId,
                Type = PocketType.Main,
                Slot = arrow.Slot,
                Mode = mode
            }));

        private Task SeparateAsync(InventoryItemInstance letter, byte mode) =>
            World.Create<SeparationLetterHandler>().HandleRoutedAsync(new ItemUsedEvent(_proposer, letter, new UseItemPacket
            {
                VisualType = VisualType.Player,
                VisualId = _proposerId,
                Type = PocketType.Main,
                Slot = letter.Slot,
                Mode = mode
            }));

        private Task AnswerAsync(int argument) =>
            World.Create<WeddingHandler>().HandleRoutedAsync(new GuriPacketReceivedEvent(_beloved, new ClientGuriPacket
            {
                Type = GuriPacketType.Wedding,
                Argument = argument,
                VisualId = _proposerId
            }));

        private static InventoryItemInstance Give(ClientSession session, short vnum, ItemEffectType effect)
        {
            var item = new Item { VNum = vnum, Type = NoscorePocketType.Main, Effect = effect };
            var instance = session.Character.Hold(new ItemInstance(item) { Amount = 1 }, NoscorePocketType.Main, 0);
            return instance;
        }
    }
}
