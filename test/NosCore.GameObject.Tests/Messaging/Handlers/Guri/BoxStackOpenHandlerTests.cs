//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Guri;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using ClientGuriPacket = NosCore.Packets.ClientPackets.UI.GuriPacket;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Guri
{
    [TestClass]
    public class BoxStackOpenHandlerTests
    {
        private TestWorld World;
        private const short BoxVNum = 1112;
        private const short BoxSlot = 4;
        private ClientSession _session;
        private Mock<IGameEventDispatcher> _gameEvents;
        private BoxStackOpenHandler _handler;
        private InventoryItemInstance _box;
        private bool _boxesCanOpen = true;
        private Mock<IBuffService> _buffs;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _gameEvents = World.Freeze<Mock<IGameEventDispatcher>>();
            _gameEvents.Setup(e => e.RaiseAsync(It.IsAny<ItemUsedEvent>()))
                .Callback<ItemUsedEvent>(e =>
                {
                    if (_boxesCanOpen)
                    {
                        _session.Character.Inventory.TryConsume(e.InventoryItem, 1);
                    }
                })
                .Returns(Task.CompletedTask);
            _buffs = World.Freeze<Mock<IBuffService>>();
            _handler = World.Create<BoxStackOpenHandler>();
        }

        [TestMethod]
        public async Task TheChosenCountOfBoxesIsOpened()
        {
            await new Spec("Each box of the chosen count is used once")
                .Given(CharacterHas_Boxes, 5)
                .WhenAsync(Opening_Boxes, "3")
                .Then(BoxesUsedShouldBe_, 3)
                .And(BoxCountShouldBe_, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSecondOpenerOpensTheChosenCountToo()
        {
            await new Spec("The raid inventory window sends guri 301 for a stack in the raid pocket and opens the chosen count, with a bar before each further box")
                .Given(CharacterHas_RaidPocketBoxes, 5)
                .WhenAsync(Opening_BoxesWithType_, "3", GuriPacketType.UseBoxItemStack)
                .And(RaidPocketBoxesUsedShouldBe_, 1)
                .AndAsync(TheBarFor_MoreRuns, 2)
                .AndAsync(TheBarFor_MoreRuns, 1)
                .And(NoBarShouldBeShown)
                .Then(RaidPocketBoxesUsedShouldBe_, 3)
                .And(BoxCountShouldBe_, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheNextRaidBoxWaitsForItsBar()
        {
            await new Spec("A raid box whose bar has not run its length stays closed")
                .Given(CharacterHas_RaidPocketBoxes, 5)
                .WhenAsync(Opening_BoxesWithType_, "3", GuriPacketType.UseBoxItemStack)
                .AndAsync(Opening_BoxesWithType_, "2", GuriPacketType.UseBoxItemStack)
                .Then(RaidPocketBoxesUsedShouldBe_, 1)
                .And(BoxCountShouldBe_, 4)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARaidStackThatRunsOutShowsNoMoreBars()
        {
            await new Spec("Asking for more raid boxes than there are ends with the last one")
                .Given(CharacterHas_RaidPocketBoxes, 1)
                .WhenAsync(Opening_BoxesWithType_, "3", GuriPacketType.UseBoxItemStack)
                .Then(RaidPocketBoxesUsedShouldBe_, 1)
                .And(NoBarShouldBeShown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheRaidInventoryWindowDoesNotOpenTheBagsStack()
        {
            await new Spec("A guri 301 names a raid pocket slot, so a stack in the bag's Main pocket is left alone")
                .Given(CharacterHas_Boxes, 5)
                .WhenAsync(Opening_BoxesWithType_, "3", GuriPacketType.UseBoxItemStack)
                .Then(BoxesUsedShouldBe_, 0)
                .And(BoxCountShouldBe_, 5)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheYesToTheQuestionOpensOneRaidBox()
        {
            await new Spec("The answer to the server's own question names no count and opens one box")
                .Given(CharacterHas_RaidPocketBoxes, 1)
                .WhenAsync(Opening_BoxesWithType_, (string?)null, GuriPacketType.UseBoxItemStack)
                .Then(RaidPocketBoxesUsedShouldBe_, 1)
                .And(BoxCountShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACountAboveTheStackStopsWhenItRunsOut()
        {
            await new Spec("Asking for more boxes than the stack holds opens the whole stack and stops")
                .Given(CharacterHas_Boxes, 2)
                .WhenAsync(Opening_Boxes, "9")
                .Then(BoxesUsedShouldBe_, 2)
                .And(BoxCountShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABoxThatDoesNotOpenStopsTheRest()
        {
            await new Spec("When a box stays closed, for lack of space for instance, the others are not tried")
                .Given(CharacterHas_Boxes, 5)
                .And(BoxesCannotOpen)
                .WhenAsync(Opening_Boxes, "3")
                .Then(BoxesUsedShouldBe_, 1)
                .And(BoxCountShouldBe_, 5)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NoBoxOpensWhileItemsCannotBeUsed()
        {
            await new Spec("A card that forbids using items also stops a stack from opening")
                .Given(CharacterHas_RaidPocketBoxes, 5)
                .And(ItemsCannotBeUsed)
                .WhenAsync(Opening_BoxesWithType_, "3", GuriPacketType.UseBoxItemStack)
                .Then(RaidPocketBoxesUsedShouldBe_, 0)
                .And(BoxCountShouldBe_, 5)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherItemInTheSlotIsNotUsed()
        {
            await new Spec("The slot must still hold the box the window was opened for")
                .Given(CharacterHas_Boxes, 5)
                .WhenAsync(Opening_BoxesOfVnum_, "3", (long)BoxVNum + 1)
                .Then(BoxesUsedShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemThatIsNotABoxIsNotUsed()
        {
            await new Spec("A stack that is not a box is left alone")
                .Given(CharacterHas_ItemsWithEffect_, 5, ItemEffectType.Teleport)
                .WhenAsync(Opening_Boxes, "3")
                .Then(BoxesUsedShouldBe_, 0)
                .ExecuteAsync();
        }

        private void CharacterHas_Boxes(int amount) => CharacterHas_ItemsWithEffect_(amount, ItemEffectType.BoxEffect);

        private void CharacterHas_RaidPocketBoxes(int amount)
        {
            CharacterHas_Boxes(amount);
            _box.Type = NoscorePocketType.Raid;
        }

        private void CharacterHas_ItemsWithEffect_(int amount, ItemEffectType effect)
        {
            var box = new ItemInstance(new Item { VNum = BoxVNum, Type = NoscorePocketType.Main, Effect = effect })
            {
                Amount = (short)amount
            };
            _box = _session.Character.Hold(box, NoscorePocketType.Main, BoxSlot);
        }

        private void BoxesCannotOpen() => _boxesCanOpen = false;

        private void ItemsCannotBeUsed() =>
            _buffs.Setup(b => b.HasEffect(It.IsAny<IAliveEntity>(), BCardEffect.TimeCircleSkillsItemCannotBeUsed)).Returns(true);

        private Task Opening_Boxes(string count) => Opening_BoxesOfVnum_(count, BoxVNum);

        private Task Opening_BoxesWithType_(string? count, GuriPacketType type) => Open(count, BoxVNum, type);

        private Task Opening_BoxesOfVnum_(string count, long vnum) => Open(count, vnum, GuriPacketType.UseBoxItem);

        private Task Open(string? count, long vnum, GuriPacketType type) =>
            _handler.HandleRoutedAsync(new GuriPacketReceivedEvent(_session, new ClientGuriPacket
            {
                Type = type,
                Argument = 304,
                VisualId = BoxSlot,
                Data = vnum,
                Value = count,
            }));

        private Task TheBarFor_MoreRuns(int left)
        {
            var bar = _session.LastPackets.OfType<DelayPacket>().Single();
            Assert.AreEqual((300, DelayPacketType.OpenChest), (bar.Delay, bar.Type));
            var next = (ClientGuriPacket)bar.Packet.NotNull();
            Assert.AreEqual(((int?)304, (long?)BoxSlot, (long?)BoxVNum, (string?)left.ToString()), (next.Argument, next.VisualId, next.Data, next.Value));
            _session.LastPackets.Clear();
            World.Clock.AdvanceSeconds(1);
            return _handler.HandleRoutedAsync(new GuriPacketReceivedEvent(_session, next));
        }

        private void NoBarShouldBeShown() => Assert.IsFalse(_session.LastPackets.OfType<DelayPacket>().Any());

        private void BoxesUsedShouldBe_(int count) =>
            _gameEvents.Verify(e => e.RaiseAsync(It.Is<ItemUsedEvent>(u => u.InventoryItem.Slot == BoxSlot
                && u.Packet.Slot == BoxSlot && u.Packet.Type == PocketType.Main)), Times.Exactly(count));

        private void RaidPocketBoxesUsedShouldBe_(int count) =>
            _gameEvents.Verify(e => e.RaiseAsync(It.Is<ItemUsedEvent>(u => u.InventoryItem.Slot == BoxSlot
                && u.Packet.Slot == BoxSlot && u.Packet.Type == PocketType.Raid)), Times.Exactly(count));

        private void BoxCountShouldBe_(int amount) =>
            Assert.AreEqual(amount, _session.Character.Inventory.Values
                .Where(i => i.ItemInstance.ItemVNum == BoxVNum).Sum(i => i.ItemInstance.Amount));
    }
}
