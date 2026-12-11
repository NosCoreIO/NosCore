//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Specialists;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class MateSlotExpansionHandlerTests
    {
        private TestWorld World;
        private const short ExpansionVNum = 5130;
        private ClientSession _session;
        private MateSlotExpansionHandler _handler;
        private InventoryItemInstance _item;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.CharacterDto.MaxMateCount = 10;
            _handler = World.Create<MateSlotExpansionHandler>();
        }

        [TestMethod]
        public async Task FirstUseAsksBeforeExpanding()
        {
            await new Spec("The first use asks the client's own question with the slot count")
                .Given(AnExpansionInTheBag)
                .WhenAsync(UsingTheItemWithMode_, (byte)0)
                .Then(PetSlotsShouldBe_, 10)
                .And(ItemStackCountShouldBe_, (short)1)
                .And(TheExpansionQuestionShouldBeAsked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConfirmedUseAddsTenPetSlots()
        {
            await new Spec("Confirming adds ten pet slots, uses the item and sends the new page count")
                .Given(AnExpansionInTheBag)
                .WhenAsync(UsingTheItemWithMode_, (byte)1)
                .Then(PetSlotsShouldBe_, 20)
                .And(ItemStackCountShouldBe_, (short)0)
                .And(Message_ShouldBeSent, Game18NConstString.PetSlotsIncreased)
                .And(PetPageCountShouldBeSent_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ExpansionPastTheCapIsRefused()
        {
            await new Spec("A character already at 200 pet slots keeps the item")
                .Given(AnExpansionInTheBag)
                .And(PetSlotsAre_, 200)
                .WhenAsync(UsingTheItemWithMode_, (byte)1)
                .Then(PetSlotsShouldBe_, 200)
                .And(ItemStackCountShouldBe_, (short)1)
                .And(Message_ShouldBeSent, Game18NConstString.MaxPetSlots)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConfirmedPartnerExpansionAddsOnePartnerSlot()
        {
            await new Spec("A Partner Slot Expansion adds one partner slot and sends it in the page count")
                .Given(APartnerExpansionInTheBag)
                .WhenAsync(UsingTheItemWithMode_, (byte)1)
                .Then(PartnerSlotsShouldBe_, 4)
                .And(Message_ShouldBeSent, Game18NConstString.PartnerSlotsIncreased)
                .And(TheExtraPartnerSlotsShouldBeSent_, (byte)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PartnerExpansionPastTwelveIsRefused()
        {
            await new Spec("A character with twelve partner slots keeps the item")
                .Given(APartnerExpansionInTheBag)
                .And(PartnerSlotsAre_, 12)
                .WhenAsync(UsingTheItemWithMode_, (byte)1)
                .Then(PartnerSlotsShouldBe_, 12)
                .And(Message_ShouldBeSent, Game18NConstString.MaximumPartnerSlots)
                .ExecuteAsync();
        }

        private void APartnerExpansionInTheBag()
        {
            AnExpansionInTheBag();
            _item.ItemInstance.Item.Effect = ItemEffectType.PartnerSlotExpansion;
            _item.ItemInstance.Item.EffectValue = 1;
        }

        private void PartnerSlotsAre_(int slots) => _session.Character.CharacterDto.MaxPartnerCount = (byte)slots;

        private void PartnerSlotsShouldBe_(int expected) =>
            Assert.AreEqual(expected, (int)_session.Character.CharacterDto.MaxPartnerCount);

        private void TheExtraPartnerSlotsShouldBeSent_(byte extra) =>
            Assert.AreEqual(extra, _session.LastPackets.OfType<ScPStcPacket>().Single().ExtraPartnerSlots);

        private void AnExpansionInTheBag()
        {
            var item = new Item
            {
                VNum = ExpansionVNum,
                Type = NoscorePocketType.Main,
                Effect = ItemEffectType.PetSpaceUpgrade,
                EffectValue = 10,
            };
            var inst = new ItemInstanceForTest(ExpansionVNum) { Amount = 1, Item = item };
            _item = InventoryItemInstance.Create(inst, _session.Character.CharacterId);
            _item.Slot = 0;
            _item.Type = NoscorePocketType.Main;
            _session.Character.InventoryService[_item.ItemInstanceId] = _item;
        }

        private void PetSlotsAre_(int slots) => _session.Character.CharacterDto.MaxMateCount = (byte)slots;

        private async Task UsingTheItemWithMode_(byte mode)
        {
            var packet = new UseItemPacket
            {
                VisualType = VisualType.Player,
                VisualId = _session.Character.CharacterId,
                Type = PocketType.Main,
                Slot = 0,
                Mode = mode,
                Parameter = 0,
            };
            await _handler.Handle(new ItemUsedEvent(_session, _item, packet));
        }

        private void PetSlotsShouldBe_(int expected) =>
            Assert.AreEqual(expected, (int)_session.Character.CharacterDto.MaxMateCount);

        private void ItemStackCountShouldBe_(short expected) =>
            Assert.AreEqual(expected, _session.Character.InventoryService.CountItem(ExpansionVNum));

        private void Message_ShouldBeSent(Game18NConstString message) =>
            Assert.IsTrue(_session.LastPackets.OfType<MsgiPacket>().Any(m => m.Message == message));

        private void PetPageCountShouldBeSent_(int extraPages) =>
            PacketAssert.AreEqual(new ScPStcPacket { ExtraPetPages = extraPages },
                _session.LastPackets.OfType<ScPStcPacket>().Single());

        private void TheExpansionQuestionShouldBeAsked()
        {
            var qna = _session.LastPackets.OfType<QnaiPacket>().Single();
            Assert.AreEqual(Game18NConstString.AskIncreasePetSlots, qna.Question);
            Assert.AreEqual((byte)1, ((UseItemPacket)qna.YesPacket.NotNull()).Mode);
        }

        private sealed class ItemInstanceForTest(short vnum) : NosCore.Data.Dto.ItemInstanceDto, IItemInstance
        {
            public new Guid Id { get; set; } = Guid.NewGuid();
            public new short ItemVNum { get; set; } = vnum;
            public Item Item { get; set; } = new() { VNum = vnum, Type = NoscorePocketType.Main };
            public object Clone() => MemberwiseClone();
        }
    }
}
