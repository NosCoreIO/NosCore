//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Guri;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.UI;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using GuriPacket = NosCore.Packets.ClientPackets.UI.GuriPacket;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using UseItemTitleHandler = NosCore.GameObject.Messaging.Handlers.UseItem.TitleHandler;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Guri
{
    [TestClass]
    public class TitleHandlerTests
    {
        private const short TitleVNum = 9054;
        private const short OtherVNum = 1012;
        private TestWorld World;
        private ClientSession _session;
        private ClientSession _bystander;
        private InventoryItemInstance _item;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.ItemList.Add(new Item { Type = NoscorePocketType.Main, VNum = TitleVNum, ItemType = ItemType.Title });
            _session = await World.CreateSessionAsync();
            _bystander = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(1);
            _bystander.Character.MapInstance = World.GetBaseMap(1);
        }

        [TestMethod]
        public async Task ConfirmingATitleItemAddsTheTitle()
        {
            await new Spec("Confirming a title item adds a hidden, inactive title and uses up the item")
                .Given(TheCharacterHolds_, TitleVNum)
                .WhenAsync(ConfirmingTheItemInSlot_, (long?)0)
                .Then(TheCharacterHasTheTitle)
                .And(TheyAreTold_, Game18NConstString.TitleChangedOrHidden)
                .And(TheItemIsUsedUp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConfirmingAnItemThatIsNotATitleDoesNothing()
        {
            await new Spec("A title confirmation pointing at an item that is not a title does nothing")
                .Given(TheCharacterHolds_, OtherVNum)
                .WhenAsync(ConfirmingTheItemInSlot_, (long?)0)
                .Then(TheCharacterHasNoTitle)
                .And(TheItemIsKept)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATitleAlreadyOwnedIsNotAddedTwice()
        {
            await new Spec("A title the character already has is not added again and the item is kept")
                .Given(TheCharacterHolds_, TitleVNum)
                .And(TheCharacterAlreadyHasTheTitle)
                .WhenAsync(ConfirmingTheItemInSlot_, (long?)0)
                .Then(TheCharacterHas_Titles, 1)
                .And(TheItemIsKept)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEmptySlotDoesNothing()
        {
            await new Spec("A title confirmation pointing at an empty slot does nothing")
                .Given(TheCharacterHolds_, TitleVNum)
                .WhenAsync(ConfirmingTheItemInSlot_, (long?)5)
                .Then(TheCharacterHasNoTitle)
                .And(TheItemIsKept)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherGuriTypeIsIgnored()
        {
            await new Spec("A guri of another type does not add a title")
                .Given(TheCharacterHolds_, TitleVNum)
                .WhenAsync(SendingAGuriOfAnotherType)
                .Then(TheCharacterHasNoTitle)
                .And(TheItemIsKept)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheUseItemQuestionLeadsBackToTheTitleItem()
        {
            await new Spec("Answering yes to the use-item question adds the title of the item that was used")
                .Given(TheCharacterHolds_InSlot_, TitleVNum, (short)1)
                .WhenAsync(UsingTheItemAndAnsweringYes)
                .Then(TheCharacterHasTheTitle)
                .And(TheSlot_IsEmpty, (short)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyTheOwnerReceivesItsTitleList()
        {
            await new Spec("The new title list goes to its owner alone, not to the players around")
                .Given(TheCharacterHolds_, TitleVNum)
                .WhenAsync(ConfirmingTheItemInSlot_, (long?)0)
                .Then(TheOwnerReceivesOneTitleList)
                .And(TheBystanderReceivesNoTitleList)
                .ExecuteAsync();
        }

        private void TheCharacterHolds_(short vnum) => TheCharacterHolds_InSlot_(vnum, 0);

        private void TheCharacterHolds_InSlot_(short vnum, short slot)
        {
            _item = InventoryItemInstance.Create(World.GenerateItemProvider().Create(vnum, 1), _session.Character.CharacterId);
            _session.Character.InventoryService.AddItemToPocket(_item, NoscorePocketType.Main, slot);
        }

        private void TheCharacterAlreadyHasTheTitle() =>
            _session.Character.Titles.Add(new TitleDto { Id = Guid.NewGuid(), TitleType = TitleVNum });

        private Task ConfirmingTheItemInSlot_(long? slot) =>
            World.Create<TitleHandler>().HandleRoutedAsync(new GuriPacketReceivedEvent(_session,
                new GuriPacket { Type = GuriPacketType.Title, Argument = TitleVNum, VisualId = slot }));

        private Task SendingAGuriOfAnotherType() =>
            World.Create<TitleHandler>().HandleRoutedAsync(new GuriPacketReceivedEvent(_session,
                new GuriPacket { Type = GuriPacketType.TextInput, Argument = TitleVNum, VisualId = 0 }));

        private async Task UsingTheItemAndAnsweringYes()
        {
            await World.Create<UseItemTitleHandler>().HandleRoutedAsync(new ItemUsedEvent(_session, _item, new UseItemPacket
            {
                VisualType = VisualType.Player,
                VisualId = _session.Character.CharacterId,
                Type = PocketType.Main,
                Slot = (byte)_item.Slot,
            }));
            var yes = _session.LastPackets.OfType<QnaiPacket>().Single().YesPacket.NotNull();
            var line = new Serializer([typeof(NosCore.Packets.ServerPackets.UI.GuriPacket)]).Serialize(yes);
            var answer = (GuriPacket)new Deserializer([typeof(GuriPacket)]).Deserialize(line);
            await World.Create<TitleHandler>().HandleRoutedAsync(new GuriPacketReceivedEvent(_session, answer));
        }

        private void TheCharacterHasTheTitle()
        {
            var title = _session.Character.Titles.Single();
            Assert.AreEqual(TitleVNum, title.TitleType);
            Assert.IsFalse(title.Visible);
            Assert.IsFalse(title.Active);
        }

        private void TheCharacterHasNoTitle() => Assert.AreEqual(0, _session.Character.Titles.Count);

        private void TheCharacterHas_Titles(int count) => Assert.AreEqual(count, _session.Character.Titles.Count);

        private void TheyAreTold_(Game18NConstString message) =>
            PacketAssert.AreEqual(new InfoiPacket { Message = message }, _session.LastPackets.OfType<InfoiPacket>().Single());

        private void TheItemIsUsedUp() => TheSlot_IsEmpty(0);

        private void TheSlot_IsEmpty(short slot) =>
            Assert.IsNull(_session.Character.InventoryService.LoadBySlotAndType(slot, NoscorePocketType.Main));

        private void TheItemIsKept() =>
            Assert.IsNotNull(_session.Character.InventoryService.LoadBySlotAndType(0, NoscorePocketType.Main));

        private void TheOwnerReceivesOneTitleList() => Assert.AreEqual(1, _session.LastPackets.OfType<TitlePacket>().Count());

        private void TheBystanderReceivesNoTitleList() => Assert.IsFalse(_bystander.LastPackets.OfType<TitlePacket>().Any());
    }
}
