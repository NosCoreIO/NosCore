//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Dao;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Tests.Shared;
using SpecLight;
using ClientGuriPacket = NosCore.Packets.ClientPackets.UI.GuriPacket;
using ServerGuriPacket = NosCore.Packets.ServerPackets.UI.GuriPacket;
using TextReplyHandler = NosCore.GameObject.Messaging.Handlers.Guri.SpeechBubbleHandler;
using UseBubbleHandler = NosCore.GameObject.Messaging.Handlers.UseItem.SpeechBubbleHandler;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Guri
{
    [TestClass]
    public class SpeechBubbleHandlerTests
    {
        private const short BubbleVNum = 2174;

        private TestWorld World;
        private ClientSession _session;
        private InventoryItemInstance _bubble;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
        }

        [TestMethod]
        public async Task UsingTheBubbleOpensItsTextWindow()
        {
            await new Spec("Using a speech bubble opens the window to type its text")
                .Given(ABubbleInTheInventory)
                .WhenAsync(UsingTheBubble)
                .Then(TheTextWindowShouldOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheTypedTextBecomesTheBubble()
        {
            await new Spec("The typed text goes over the character for 30 minutes and uses up the bubble")
                .Given(ABubbleInTheInventory)
                .WhenAsync(Typing_, "Hello there")
                .Then(TheClientShouldBeGivenTheBubble_, "Hello there")
                .And(TheBubbleShouldLastUntil_MinutesFromNow, 30)
                .And(BubblesLeftShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WithoutABubbleTheTextIsIgnored()
        {
            await new Spec("Text typed without a bubble in the inventory puts nothing over the character")
                .WhenAsync(Typing_, "Hello there")
                .Then(NoBubbleShouldBeGiven)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEmptyTextKeepsTheBubble()
        {
            await new Spec("Confirming the window without text keeps the bubble")
                .Given(ABubbleInTheInventory)
                .WhenAsync(Typing_, " ")
                .Then(NoBubbleShouldBeGiven)
                .And(BubblesLeftShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMutedPlayersTextIsNotShownAndTheBubbleIsKept()
        {
            await new Spec("A muted player puts no text over the character, keeps the bubble and is told how long is left")
                .Given(ABubbleInTheInventory)
                .AndAsync(ThePlayerIsMutedFor_Minutes, 45)
                .WhenAsync(Typing_, "Hello there")
                .Then(NoBubbleShouldBeGiven)
                .And(BubblesLeftShouldBe_, 1)
                .And(ThePlayerIsToldOf_MinutesLeft, 45L)
                .ExecuteAsync();
        }

        private async Task ThePlayerIsMutedFor_Minutes(int minutes)
        {
            var now = World.Clock.GetCurrentInstant();
            await World.PenaltyLogDao.TryInsertOrUpdateAsync(new PenaltyLogDto
            {
                AccountId = _session.Account.AccountId,
                Penalty = PenaltyType.Muted,
                DateStart = now,
                DateEnd = now + Duration.FromMinutes(minutes),
                AdminName = "admin",
                Reason = "test",
            }).OrThrowAsync();
            World.UseReal<IPenaltyService, PenaltyService>();
        }

        private void ThePlayerIsToldOf_MinutesLeft(long minutes) =>
            PacketAssert.AreEqual(_session.Character.GenerateSayi(SayColorType.Red, Game18NConstString.RemainingPunishment, 4, minutes),
                _session.LastPackets.OfType<SayiPacket>().Single());

        private void ABubbleInTheInventory()
        {
            var item = new Item
            {
                VNum = BubbleVNum,
                Type = NoscorePocketType.Etc,
                ItemType = ItemType.Magical,
                Effect = ItemEffectType.SpeechBubble,
                EffectValue = 30,
            };
            _bubble = _session.Character.Hold(new ItemInstance(item) { Amount = 1 }, NoscorePocketType.Etc, 7);
        }

        private Task UsingTheBubble() =>
            new UseBubbleHandler().HandleRoutedAsync(ItemUse.By(_session, _bubble, type: PocketType.Etc, slot: _bubble.Slot));

        private Task Typing_(string text) =>
            World.Create<TextReplyHandler>().HandleRoutedAsync(new GuriPacketReceivedEvent(_session, new ClientGuriPacket
            {
                Type = GuriPacketType.TextInputReply,
                Argument = (int)TextReplyHandler.TextInputArgument,
                VisualId = 0,
                Data = 0,
                Value = text,
            }));

        private void TheTextWindowShouldOpen() =>
            Assert.IsTrue(_session.LastPackets.OfType<ServerGuriPacket>().Any(g =>
                g.Type == GuriPacketType.TextInput && g.Argument == TextReplyHandler.TextInputArgument));

        private void TheClientShouldBeGivenTheBubble_(string text)
        {
            Assert.AreEqual(text, _session.LastPackets.OfType<BubbleReplyPacket>().Single().Message);
            Assert.AreEqual(text, _session.Character.SpeechBubble);
        }

        private void TheBubbleShouldLastUntil_MinutesFromNow(int minutes) =>
            Assert.AreEqual(World.Clock.GetCurrentInstant() + Duration.FromMinutes(minutes),
                _session.Character.SpeechBubbleExpiresAt);

        private void NoBubbleShouldBeGiven()
        {
            Assert.IsFalse(_session.LastPackets.OfType<BubbleReplyPacket>().Any());
            Assert.IsNull(_session.Character.SpeechBubble);
        }

        private void BubblesLeftShouldBe_(int count) =>
            Assert.AreEqual(count, _session.Character.Inventory.CountItem(BubbleVNum));
    }
}
