//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Dao;
using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Guri;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ItemInfoService;
using NosCore.Packets.ClientPackets.UI;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Guri
{
    [TestClass]
    public class SpeakerHandlerTests
    {
        private TestWorld World;
        private const short SpeakerVNum = 2173;
        private const short SpeakerSlot = 4;
        private const short LinkedVNum = 1219;
        private const short LinkedSlot = 5;
        private ClientSession _speaker;
        private ClientSession _listener;
        private SpeakerHandler _handler;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _speaker = await World.CreateSessionAsync();
            _listener = await World.CreateSessionAsync();
            Register(_speaker);
            Register(_listener);
            GiveSpeakerItem();
            World.Inject<IItemInfoService>(World.Create<ItemInfoService>());
            _handler = World.Create<SpeakerHandler>();
        }

        [TestMethod]
        public async Task ACodeGivenBeforeTheCharacterListIsNotASpeakerMessage()
        {
            await new Spec("A code given before the character list is not a speaker message")
                .Given(TheSpeakerHasNoCharacterYet)
                .WhenAsync(AnswerIsReceived)
                .Then(ListenerShouldNotHearIt)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ListenerBlockingHeroChatDoesNotHearTheSpeaker()
        {
            await new Spec("A player who blocks hero chat does not hear the speaker")
                .Given(ListenerBlocksHeroChat)
                .WhenAsync(SpeakerIsUsed)
                .Then(ListenerShouldNotHearIt)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ListenerAllowingHeroChatHearsTheSpeaker()
        {
            await new Spec("A player who allows hero chat hears the speaker")
                .Given(ListenerAllowsHeroChat)
                .WhenAsync(SpeakerIsUsed)
                .Then(ListenerShouldHearIt)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSpeakerSeesTheirOwnLine()
        {
            await new Spec("The player who used the speaker sees their own line too")
                .Given(ListenerAllowsHeroChat)
                .WhenAsync(SpeakerIsUsed)
                .Then(TheSpeakerShouldSeeTheirLine)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheAnswerUsesUpTheSpeakerWhoseWindowWasOpen()
        {
            await new Spec("The client's answer uses up the speaker whose window was open")
                .Given(ListenerAllowsHeroChat)
                .WhenAsync(SpeakerIsUsed)
                .Then(ListenerShouldHearIt)
                .And(TheSpeakerItemIsUsedUp)
                .And(NoSpeakerWindowIsOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASecondSpeakerWaitsForAMinute()
        {
            await new Spec("A speaker within a minute of the last one is kept, and the player reads the seconds left")
                .Given(ListenerAllowsHeroChat)
                .And(TheLastSpeakerWasUsed_SecondsAgo, 20)
                .WhenAsync(SpeakerIsUsed)
                .Then(ListenerShouldNotHearIt)
                .And(TheSpeakerItemIsStillThere)
                .And(TheWaitShouldBe_Seconds, 40)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASpeakerWorksAgainAfterAMinute()
        {
            await new Spec("Once the minute is over the next speaker is heard")
                .Given(ListenerAllowsHeroChat)
                .And(TheLastSpeakerWasUsed_SecondsAgo, 60)
                .WhenAsync(SpeakerIsUsed)
                .Then(ListenerShouldHearIt)
                .ExecuteAsync();
        }

        private void TheLastSpeakerWasUsed_SecondsAgo(int seconds) =>
            _speaker.Character.SpeakerReadyAt = World.Clock.GetCurrentInstant().Plus(Duration.FromSeconds(60 - seconds));

        private void TheWaitShouldBe_Seconds(int seconds) =>
            PacketAssert.AreEqual(_speaker.Character.GenerateSayi(SayColorType.Green, Game18NConstString.RemainingCooldownSeconds, 4, seconds),
                _speaker.LastPackets.OfType<SayiPacket>().Single());

        [TestMethod]
        public async Task AnAnswerWithoutAnOpenSpeakerWindowIsIgnored()
        {
            await new Spec("An answer without an open speaker window reaches nobody")
                .Given(ListenerAllowsHeroChat)
                .WhenAsync(AnswerIsReceived)
                .Then(ListenerShouldNotHearIt)
                .And(TheSpeakerItemIsStillThere)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALinkedItemReachesTheListenerWithItsInfo()
        {
            await new Spec("A speaker message with a linked item reaches the listener with the item's info")
                .Given(ListenerAllowsHeroChat)
                .And(TheSpeakerHasAnItemToLink)
                .WhenAsync(SpeakerIsUsedWithTheLinkedItem)
                .Then(ListenerShouldSeeTheLinkedItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PercentSignsInALinkedMessageAreNotReadAsFormatting()
        {
            await new Spec("Percent signs typed around a linked item reach the listener as text")
                .Given(ListenerAllowsHeroChat)
                .And(TheSpeakerHasAnItemToLink)
                .WhenAsync(SpeakerIsUsedWithPercentSignsAroundTheLinkedItem)
                .Then(OnlyTheItemsPlaceIsFormatted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALinkedMessageWithoutTheItemsNameKeepsItsText()
        {
            await new Spec("A linked message whose text lost the item's name is still sent as plain text")
                .Given(ListenerAllowsHeroChat)
                .And(TheSpeakerHasAnItemToLink)
                .WhenAsync(SpeakerIsUsedWithoutTheItemsNameInTheText)
                .Then(NothingIsFormatted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMutedPlayersSpeakerIsKeptAndNobodyHearsIt()
        {
            await new Spec("A muted player's speaker is kept and nobody hears it")
                .Given(ListenerAllowsHeroChat)
                .AndAsync(TheSpeakerIsMuted)
                .WhenAsync(SpeakerIsUsed)
                .Then(ListenerShouldNotHearIt)
                .And(TheSpeakerItemIsStillThere)
                .And(TheSpeakerIsToldThePunishmentLeft)
                .ExecuteAsync();
        }

        private async Task TheSpeakerIsMuted()
        {
            var now = World.Clock.GetCurrentInstant();
            await World.PenaltyLogDao.TryInsertOrUpdateAsync(new NosCore.Data.Dto.PenaltyLogDto
            {
                AccountId = _speaker.Account.AccountId,
                Penalty = NosCore.Data.Enumerations.Interaction.PenaltyType.Muted,
                DateStart = now,
                DateEnd = now.Plus(NodaTime.Duration.FromMinutes(45)),
                AdminName = "admin",
                Reason = "test",
            }).OrThrowAsync();
            World.Inject<NosCore.GameObject.Services.PenaltyService.IPenaltyService>(
                World.Create<NosCore.GameObject.Services.PenaltyService.PenaltyService>());
            _handler = World.Create<SpeakerHandler>();
        }

        private void TheSpeakerItemIsStillThere() =>
            Assert.IsNotNull(_speaker.Character.Inventory.LoadBySlotAndType(SpeakerSlot, NoscorePocketType.Etc));

        private void TheSpeakerItemIsUsedUp() =>
            Assert.IsNull(_speaker.Character.Inventory.LoadBySlotAndType(SpeakerSlot, NoscorePocketType.Etc));

        private void NoSpeakerWindowIsOpen() =>
            Assert.IsNull(_speaker.Character.OpenSpeakerSlot);

        private void TheSpeakerIsToldThePunishmentLeft()
        {
            var told = _speaker.LastPackets.OfType<SayiPacket>().Single();
            Assert.AreEqual(Game18NConstString.RemainingPunishment, told.Message);
            Assert.AreEqual(45L, told.Game18NArguments[0]);
        }

        private void Register(ClientSession session) =>
            World.SessionRegistry.Register(new SessionInfo
            {
                ChannelId = session.Channel.NotNull().Id,
                SessionId = session.SessionId,
                Sender = session,
                AccountName = session.Account.Name,
                Disconnect = () => Task.CompletedTask,
                CharacterId = session.Character.CharacterId,
                MapInstanceId = session.Character.MapInstance.MapInstanceId,
            });

        private void GiveSpeakerItem()
        {
            var item = new Item
            {
                VNum = SpeakerVNum,
                Type = NoscorePocketType.Etc,
                ItemType = ItemType.Magical,
                Effect = ItemEffectType.Speaker,
            };
            var instance = new ItemInstance(item) { Amount = 1 };
            var inventoryItem = InventoryItemInstance.Create(instance, _speaker.Character.CharacterId);
            inventoryItem.Slot = SpeakerSlot;
            inventoryItem.Type = NoscorePocketType.Etc;
            _speaker.Character.Inventory[inventoryItem.ItemInstanceId] = inventoryItem;
        }

        private void TheSpeakerHasNoCharacterYet() => _speaker = World.Reconnect(_speaker);

        private void ListenerBlocksHeroChat() => _listener.Character.HeroChatBlocked = true;

        private void ListenerAllowsHeroChat() => _listener.Character.HeroChatBlocked = false;

        private Task SpeakerIsUsed()
        {
            _speaker.Character.OpenSpeakerSlot = SpeakerSlot;
            return AnswerIsReceived();
        }

        private Task AnswerIsReceived() =>
            _handler.HandleRoutedAsync(new GuriPacketReceivedEvent(_speaker, new GuriPacket
            {
                Type = GuriPacketType.TextInputReply,
                Argument = 3,
                VisualId = 0,
                Data = 0,
                Value = "hello",
            }));

        private void TheSpeakerHasAnItemToLink()
        {
            var instance = new ItemInstance(new Item { VNum = LinkedVNum, Type = NoscorePocketType.Etc }) { Amount = 1 };
            var inventoryItem = InventoryItemInstance.Create(instance, _speaker.Character.CharacterId);
            inventoryItem.Slot = LinkedSlot;
            inventoryItem.Type = NoscorePocketType.Etc;
            _speaker.Character.Inventory[inventoryItem.ItemInstanceId] = inventoryItem;
        }

        private Task SpeakerIsUsedWithTheLinkedItem() => SpeakerLinksTheItemWith("WTS {Linked Sword} cheap");

        private Task SpeakerIsUsedWithPercentSignsAroundTheLinkedItem() =>
            SpeakerLinksTheItemWith("50% off {Linked Sword} %s %d");

        private Task SpeakerIsUsedWithoutTheItemsNameInTheText() => SpeakerLinksTheItemWith("100% cheap");

        private Task SpeakerLinksTheItemWith(string text)
        {
            _speaker.Character.OpenSpeakerSlot = SpeakerSlot;
            return _handler.HandleRoutedAsync(new GuriPacketReceivedEvent(_speaker, new GuriPacket
            {
                Type = GuriPacketType.TextInputReply,
                Argument = 3,
                VisualId = 0,
                Data = 999,
                LinkedItemPocket = PocketType.Etc,
                LinkedItemSlot = LinkedSlot,
                Value = text,
            }));
        }

        private void ListenerShouldSeeTheLinkedItem()
        {
            var said = _listener.LastPackets.OfType<SayItemtPacket>().Single();
            Assert.AreEqual(_speaker.Character.Name, said.VisualName);
            Assert.AreEqual(LinkedVNum, said.ItemVNum);
            Assert.AreEqual("WTS {%s} cheap", said.Message);
            Assert.AreEqual(LinkedVNum, (said.ItemInfo as IconInfoPacket)?.IconId);
        }

        private void OnlyTheItemsPlaceIsFormatted() =>
            Assert.AreEqual("50%% off {%s} %%s %%d", _listener.LastPackets.OfType<SayItemtPacket>().Single().Message);

        private void NothingIsFormatted() =>
            Assert.AreEqual("100%% cheap", _listener.LastPackets.OfType<SayItemtPacket>().Single().Message);

        private void ListenerShouldNotHearIt() =>
            Assert.IsFalse(_listener.LastPackets.OfType<SaytPacket>().Any());

        private void TheSpeakerShouldSeeTheirLine() =>
            Assert.AreEqual("hello", _speaker.LastPackets.OfType<SaytPacket>().Single().Message);

        private void ListenerShouldHearIt()
        {
            var said = _listener.LastPackets.OfType<SaytPacket>().Single();
            Assert.AreEqual(_speaker.Character.Name, said.VisualName);
            Assert.AreEqual("hello", said.Message);
        }
    }
}
