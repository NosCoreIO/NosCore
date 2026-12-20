//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ExchangeService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class WearHandlerTests
    {
        private TestWorld World;
        private const short ArmorVNum = 1;
        private const short MiniPetVNum = 8585;
        private const short AmuletVNum = 332;
        private ClientSession _session;
        private WearHandler _handler;
        private InventoryItemInstance _item;

        private Mock<IGameEventDispatcher> _gameEvents;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(1);
            _handler = new WearHandler(
                World.Clock,
                World.WorldConfiguration,
                new Mock<NosCore.GameObject.Services.BattleService.IVitalityService>().Object,
                new Mock<NosCore.GameObject.Services.BattleService.IBattleStatsProvider>().Object,
                (_gameEvents = new Mock<IGameEventDispatcher>()).Object);
        }

        [TestMethod]
        public async Task NonWearableItemTypeIsIgnored()
        {
            await new Spec("Wear handler returns early for item types that are not Weapon/Jewelery/Armor/Fashion/Specialist")
                .Given(ItemInInventoryOfType_, ItemType.Main)
                .WhenAsync(UsingTheItem)
                .Then(NoCanNotWearPacketSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LevelTooLowIsRejectedWithCanNotWearThat()
        {
            await new Spec("An item whose LevelMinimum exceeds character.Level is rejected with CanNotWearThat")
                .Given(ItemInInventoryOfType_, ItemType.Armor)
                .And(ItemRequiresLevel_, (byte)80)
                .And(CharacterIsLevel_, (byte)20)
                .WhenAsync(UsingTheItem)
                .Then(CanNotWearThatShouldHaveBeenSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MismatchingClassIsRejectedWithCanNotWearThat()
        {
            await new Spec("An item whose Class bitmask doesn't include the character's Class is rejected")
                .Given(ItemInInventoryOfType_, ItemType.Armor)
                .And(ItemIsRestrictedToClassBit_, (byte)4)
                .And(CharacterIsClass_, CharacterClassType.Adventurer)
                .WhenAsync(UsingTheItem)
                .Then(CanNotWearThatShouldHaveBeenSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MismatchingGenderIsRejectedWithCanNotWearThat()
        {
            await new Spec("An item whose Sex bitmask doesn't include the character's Gender is rejected (male-only item on a Female character)")
                .Given(ItemInInventoryOfType_, ItemType.Fashion)
                .And(ItemIsRestrictedToSexBit_, (byte)1)
                .And(CharacterGenderIs_, GenderType.Female)
                .WhenAsync(UsingTheItem)
                .Then(CanNotWearThatShouldHaveBeenSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RequireBindingModeZeroUnboundEmitsConfirmationDialog()
        {
            await new Spec("RequireBinding + Mode=0 + not yet bound prompts the client's cannot-trade-after-wearing question instead of equipping")
                .Given(ItemInInventoryOfType_, ItemType.Armor)
                .And(ItemRequiresBinding)
                .WhenAsync(UsingTheItemWithMode_, (byte)0)
                .Then(CannotTradeAskWearingQnaiShouldHaveBeenSent)
                .And(NoCanNotWearPacketSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemIsNotPutOnDuringATrade()
        {
            await new Spec("An item is not put on while its owner is trading")
                .Given(ItemInInventoryOfType_, ItemType.Armor)
                .And(CharacterIsLevel_, (byte)50)
                .And(CharacterIsTrading)
                .WhenAsync(UsingTheItemWithMode_, (byte)1)
                .Then(ItemShouldStillBeInTheBag)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemIsNotPutOnWhileThePrivateShopIsOpen()
        {
            await new Spec("An item is not put on while its owner's private shop is open")
                .Given(ItemInInventoryOfType_, ItemType.Armor)
                .And(CharacterIsLevel_, (byte)50)
                .And(CharacterHasAShopOpen)
                .WhenAsync(UsingTheItemWithMode_, (byte)1)
                .Then(ItemShouldStillBeInTheBag)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SuccessfulEquipBindsTheItemToTheCharacter()
        {
            await new Spec("Armour put on records its wearer as the owner of its shell options")
                .Given(ItemInInventoryOfType_, ItemType.Armor)
                .And(CharacterIsLevel_, (byte)50)
                .WhenAsync(UsingTheItemWithMode_, (byte)1)
                .Then(ItemShouldBeBoundToCharacter)
                .And(NoCanNotWearPacketSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOwnedWeaponKeepsItsOwnerWhenWorn()
        {
            await new Spec("A weapon worn by a player other than its owner keeps its owner, which only a perfume changes")
                .Given(ItemInInventoryOfType_, ItemType.Weapon)
                .And(CharacterIsLevel_, (byte)50)
                .And(ItemIsOwnedBy_, 99L)
                .WhenAsync(UsingTheItemWithMode_, (byte)1)
                .Then(ItemShouldBeOwnedBy_, 99L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACostumeThatDoesNotBindStaysUnbound()
        {
            await new Spec("A costume that does not bind on wear can still change hands after it was worn")
                .Given(ItemInInventoryOfType_, ItemType.Fashion)
                .And(CharacterIsLevel_, (byte)50)
                .WhenAsync(UsingTheItemWithMode_, (byte)1)
                .Then(ItemShouldBeUnbound)
                .And(NoCanNotWearPacketSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACostumeThatBindsIsBoundOnceConfirmed()
        {
            await new Spec("A costume that binds on wear is bound to its wearer once the question is answered")
                .Given(ItemInInventoryOfType_, ItemType.Fashion)
                .And(ItemRequiresBinding)
                .And(CharacterIsLevel_, (byte)50)
                .WhenAsync(UsingTheItemWithMode_, (byte)1)
                .Then(ItemShouldBeBoundToCharacter)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAmuletThatDoesNotBindStaysUnbound()
        {
            await new Spec("An amulet that Item.dat does not mark as binding on wear can still change hands after it was worn")
                .Given(ItemInInventoryOfType_, ItemType.Jewelery)
                .And(ItemGoesInSlot_, EquipmentType.Amulet)
                .And(CharacterIsLevel_, (byte)50)
                .WhenAsync(UsingTheItemWithMode_, (byte)1)
                .Then(ItemShouldBeUnbound)
                .And(NoCanNotWearPacketSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAmuletThatBindsIsBoundOnceConfirmed()
        {
            await new Spec("An amulet that Item.dat marks as binding on wear is bound to its wearer once the question is answered")
                .Given(ItemInInventoryOfType_, ItemType.Jewelery)
                .And(ItemGoesInSlot_, EquipmentType.Amulet)
                .And(ItemRequiresBinding)
                .And(CharacterIsLevel_, (byte)50)
                .WhenAsync(UsingTheItemWithMode_, (byte)1)
                .Then(ItemShouldBeBoundToCharacter)
                .ExecuteAsync();
        }

        private void ItemGoesInSlot_(EquipmentType slot) => _item.ItemInstance.Item.EquipmentSlot = slot;

        private void ItemIsOwnedBy_(long ownerId) => _item.ItemInstance.BoundCharacterId = ownerId;

        private void ItemShouldBeOwnedBy_(long ownerId) => Assert.AreEqual(ownerId, _item.ItemInstance.BoundCharacterId);

        private void ItemShouldBeUnbound() => Assert.IsNull(_item.ItemInstance.BoundCharacterId);

        [TestMethod]
        public async Task SuccessfulEquipAnnouncesTheWornItem()
        {
            await new Spec("Successful equip raises which item is now worn")
                .Given(ItemInInventoryOfType_, ItemType.Armor)
                .And(CharacterIsLevel_, (byte)50)
                .WhenAsync(UsingTheItemWithMode_, (byte)1)
                .Then(TheWornItemShouldBeRaised)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RefusedEquipAnnouncesNothing()
        {
            await new Spec("An item the character cannot wear raises nothing")
                .Given(ItemInInventoryOfType_, ItemType.Armor)
                .And(ItemRequiresLevel_, (byte)99)
                .And(CharacterIsLevel_, (byte)1)
                .WhenAsync(UsingTheItemWithMode_, (byte)1)
                .Then(NoWornItemShouldBeRaised)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SuccessfulEquipSendsTheGameSequenceWithoutAnEffect()
        {
            await new Spec("A piece of gear put on is answered with pairy, stat, sc, equip and ivn, in that order, and no effect, even when its maxima do not change")
                .Given(ItemInInventoryOfType_, ItemType.Armor)
                .And(CharacterIsLevel_, (byte)50)
                .WhenAsync(UsingTheItemWithMode_, (byte)1)
                .Then(TheEquipPacketsShouldFollowTheGameOrder)
                .And(NoEffectShouldHaveBeenSent)
                .And(TheMovementConditionShouldBeSentTwice)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GearOtherThanAFairyTellsOnlyTheWearerTheirFairy()
        {
            await new Spec("Armour put on sends the wearer an empty pairy, and nothing to the map")
                .Given(ItemInInventoryOfType_, ItemType.Armor)
                .And(CharacterIsLevel_, (byte)50)
                .WhenAsync(UsingTheItemWithMode_, (byte)1)
                .Then(TheWearerShouldBeToldThereIsNoFairy)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMiniPetPutOnIsShownToTheMap()
        {
            await new Spec("A mini pet put on is shown to everyone on the map")
                .Given(AMiniPetInTheBag)
                .And(CharacterIsLevel_, (byte)50)
                .WhenAsync(UsingTheItemWithMode_, (byte)1)
                .Then(TheMapShouldBeShownTheMiniPet)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAmuletPutOnStartsItsWornEffect()
        {
            await new Spec("An amulet put on makes its effect the wearer's ambient effect")
                .Given(AnAmuletWithEffect_InTheBag, (short)852)
                .And(CharacterIsLevel_, (byte)50)
                .WhenAsync(UsingTheItemWithMode_, (byte)1)
                .Then(TheWearersAmbientEffectShouldBe_, (short)852)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GearOtherThanAnAmuletLeavesNoWornEffect()
        {
            await new Spec("Armour put on gives the wearer no ambient effect")
                .Given(ItemInInventoryOfType_, ItemType.Armor)
                .And(CharacterIsLevel_, (byte)50)
                .WhenAsync(UsingTheItemWithMode_, (byte)1)
                .Then(TheWearersAmbientEffectShouldBe_, (short)0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GearOtherThanAMiniPetShowsNoMiniPet()
        {
            await new Spec("Armour put on sends no mini pet")
                .Given(ItemInInventoryOfType_, ItemType.Armor)
                .And(CharacterIsLevel_, (byte)50)
                .WhenAsync(UsingTheItemWithMode_, (byte)1)
                .Then(NoMiniPetShouldBeShown)
                .ExecuteAsync();
        }

        private void AMiniPetInTheBag()
        {
            var miniPet = new WearableInstance(new Item
            {
                VNum = MiniPetVNum,
                Type = NoscorePocketType.Equipment,
                ItemType = ItemType.Fashion,
                EquipmentSlot = EquipmentType.MiniPet,
            }, new Mock<ILogger<WearableInstance>>().Object, World.LogLanguageLocalizer) { ItemVNum = MiniPetVNum };
            _item = InventoryItemInstance.Create(miniPet, _session.Character.CharacterId);
            _item.Slot = 0;
            _item.Type = NoscorePocketType.Equipment;
            _session.Character.InventoryService[_item.ItemInstanceId] = _item;
        }

        private void AnAmuletWithEffect_InTheBag(short effect)
        {
            var amulet = new WearableInstance(new Item
            {
                VNum = AmuletVNum,
                Type = NoscorePocketType.Equipment,
                ItemType = ItemType.Jewelery,
                EquipmentSlot = EquipmentType.Amulet,
                WornEffect = effect,
            }, new Mock<ILogger<WearableInstance>>().Object, World.LogLanguageLocalizer) { ItemVNum = AmuletVNum };
            _item = InventoryItemInstance.Create(amulet, _session.Character.CharacterId);
            _item.Slot = 0;
            _item.Type = NoscorePocketType.Equipment;
            _session.Character.InventoryService[_item.ItemInstanceId] = _item;
        }

        private void TheWearersAmbientEffectShouldBe_(short effect) => Assert.AreEqual(effect, _session.Character.Effect);

        private void TheMapShouldBeShownTheMiniPet() =>
            PacketAssert.AreEqual(new MinipetPacket
            {
                VisualType = VisualType.Player,
                VisualId = _session.Character.CharacterId,
                MiniPetVNum = MiniPetVNum
            }, _session.Character.MapInstance.LastPackets.OfType<MinipetPacket>().Single());

        private void NoMiniPetShouldBeShown() =>
            Assert.IsFalse(_session.Character.MapInstance.LastPackets.OfType<MinipetPacket>().Any());

        private void TheEquipPacketsShouldFollowTheGameOrder()
        {
            var sent = _session.LastPackets.ToList();
            var order = new[]
            {
                sent.FindIndex(p => p is PairyPacket),
                sent.FindIndex(p => p is StatPacket),
                sent.FindIndex(p => p is ScPacket),
                sent.FindIndex(p => p is EquipPacket),
                sent.FindIndex(p => p is IvnPacket),
            };
            Assert.IsTrue(order.All(i => i >= 0), "pairy, stat, sc, equip and ivn are all sent");
            CollectionAssert.AreEqual(order.OrderBy(i => i).ToList(), order.ToList(), "pairy, stat, sc, equip, ivn");
        }

        private void NoEffectShouldHaveBeenSent() =>
            Assert.IsFalse(_session.LastPackets.OfType<EffectPacket>().Any());

        private void TheMovementConditionShouldBeSentTwice() =>
            _gameEvents.Verify(b => b.RaiseAsync(It.IsAny<MovementConditionChangedEvent>()), Times.Exactly(2));

        private void TheWearerShouldBeToldThereIsNoFairy()
        {
            PacketAssert.AreEqual(new PairyPacket
            {
                VisualType = VisualType.Player,
                VisualId = _session.Character.CharacterId,
            }, _session.LastPackets.OfType<PairyPacket>().Single());
            Assert.IsFalse(_session.Character.MapInstance.LastPackets.OfType<PairyPacket>().Any());
        }

        private void TheWornItemShouldBeRaised() =>
            _gameEvents.Verify(b => b.RaiseAsync(
                It.Is<NosCore.GameObject.Messaging.Events.ItemWornEvent>(e => e.VNum == _item.ItemInstance.ItemVNum)), Times.Once);

        private void NoWornItemShouldBeRaised() =>
            _gameEvents.Verify(b => b.RaiseAsync(
                It.IsAny<NosCore.GameObject.Messaging.Events.ItemWornEvent>()), Times.Never);

        [TestMethod]
        public async Task SuccessfulEquipWithValidTimeStampsItemDeleteTime()
        {
            await new Spec("Item with ItemValidTime > 0 gets an ItemDeleteTime stamped on successful equip (countdown starts on bind)")
                .Given(ItemInInventoryOfType_, ItemType.Armor)
                .And(ItemHasValidTime_, 3600)
                .And(CharacterIsLevel_, (byte)50)
                .WhenAsync(UsingTheItemWithMode_, (byte)1)
                .Then(ItemDeleteTimeShouldBeSet)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WearingAgainKeepsTheRunningDeleteTime()
        {
            await new Spec("Taking a timed item off and wearing it again does not restart its countdown")
                .Given(ItemInInventoryOfType_, ItemType.Armor)
                .And(ItemHasValidTime_, 3600)
                .And(ItemAlreadyExpiresAt_, AlreadyRunningDeleteTime)
                .And(CharacterIsLevel_, (byte)50)
                .WhenAsync(UsingTheItemWithMode_, (byte)1)
                .Then(ItemDeleteTimeShouldBe_, AlreadyRunningDeleteTime)
                .ExecuteAsync();
        }

        private static readonly Instant AlreadyRunningDeleteTime = Instant.FromUtc(2000, 1, 1, 0, 0);

        private void ItemAlreadyExpiresAt_(Instant deleteTime) => _item.ItemInstance.ItemDeleteTime = deleteTime;

        private void ItemDeleteTimeShouldBe_(Instant expected) => Assert.AreEqual(expected, _item.ItemInstance.ItemDeleteTime);

        [TestMethod]
        public async Task LowJobLevelIsRejectedWithTheJobLevelMessage()
        {
            await new Spec("An item whose LevelJobMinimum exceeds character.JobLevel is rejected, and the message says so - the class message belongs to the combined gate above")
                .Given(ItemInInventoryOfType_, ItemType.Specialist)
                .And(ItemRequiresJobLevel_, (byte)55)
                .And(CharacterIsJobLevel_, (byte)1)
                .WhenAsync(UsingTheItem)
                .Then(LowJobLevelShouldHaveBeenSent)
                .And(NoDifferentClassPacketSent)
                .ExecuteAsync();
        }

        private void ItemHasValidTime_(int seconds)
        {
            _item.ItemInstance.Item.ItemValidTime = seconds;
        }

        private void CharacterIsTrading() =>
            _session.Character.Exchange = ExchangeData.Pair(_session.Character.VisualId, 0).Initiator;

        private void CharacterHasAShopOpen() => _session.Character.InShop = true;

        private void ItemShouldStillBeInTheBag()
        {
            Assert.AreEqual(NoscorePocketType.Equipment, _item.Type);
            Assert.IsNull(_session.Character.InventoryService.LoadBySlotAndType((short)EquipmentType.Armor, NoscorePocketType.Wear));
        }

        private void ItemShouldBeBoundToCharacter() =>
            Assert.AreEqual(_session.Character.CharacterId, _item.ItemInstance.BoundCharacterId);

        private void ItemDeleteTimeShouldBeSet() =>
            Assert.IsNotNull(_item.ItemInstance.ItemDeleteTime);

        private void ItemInInventoryOfType_(ItemType itemType)
        {
            var item = new Item
            {
                VNum = ArmorVNum,
                Type = NoscorePocketType.Equipment,
                ItemType = itemType,
                EquipmentSlot = EquipmentType.Armor,
            };
            var inst = new ItemInstanceForTest(ArmorVNum) { Item = item };
            _item = InventoryItemInstance.Create(inst, _session.Character.CharacterId);
            _item.Slot = 0;
            _item.Type = NoscorePocketType.Equipment;
            _session.Character.InventoryService[_item.ItemInstanceId] = _item;
        }

        private void ItemRequiresLevel_(byte level)
        {
            _item.ItemInstance.Item.LevelMinimum = level;
        }

        private void ItemIsRestrictedToClassBit_(byte classBit)
        {
            _item.ItemInstance.Item.Class = classBit;
        }

        private void ItemIsRestrictedToSexBit_(byte sexBit)
        {
            _item.ItemInstance.Item.Sex = sexBit;
        }

        private void ItemRequiresBinding()
        {
            _item.ItemInstance.Item.RequireBinding = true;
            _item.ItemInstance.BoundCharacterId = null;
        }

        private void CharacterIsLevel_(byte level)
        {
            _session.Character.Level = level;
        }

        private void CharacterIsClass_(CharacterClassType cls)
        {
            _session.Character.Class = cls;
        }

        private void CharacterGenderIs_(GenderType gender)
        {
            _session.Character.Gender = gender;
        }

        private void ItemRequiresJobLevel_(byte level)
        {
            _item.ItemInstance.Item.LevelJobMinimum = level;
        }

        private void CharacterIsJobLevel_(byte level)
        {
            _session.Character.JobLevel = level;
        }

        private void LowJobLevelShouldHaveBeenSent()
        {
            var msg = _session.LastPackets.OfType<MsgiPacket>()
                .FirstOrDefault(p => p.Message == Game18NConstString.CanNotBeWornLowJobLevel);
            Assert.IsNotNull(msg);
        }

        // The failure this guards against sends a real message on the right condition, so it
        // raises nothing: the player is simply told the wrong reason.
        private void NoDifferentClassPacketSent()
        {
            var msg = _session.LastPackets.OfType<MsgiPacket>()
                .FirstOrDefault(p => p.Message == Game18NConstString.CanNotBeWornDifferentClass);
            Assert.IsNull(msg);
        }

        private async Task UsingTheItem() => await UsingTheItemWithMode_(1);

        private async Task UsingTheItemWithMode_(byte mode)
        {
            var packet = new UseItemPacket
            {
                VisualType = VisualType.Player,
                VisualId = _session.Character.CharacterId,
                Type = PocketType.Equipment,
                Slot = 0,
                Mode = mode,
                Parameter = 0,
            };
            await _handler.HandleRoutedAsync(new ItemUsedEvent(_session, _item, packet));
        }

        private void CanNotWearThatShouldHaveBeenSent()
        {
            var say = _session.LastPackets.OfType<SayiPacket>()
                .FirstOrDefault(p => p.Message == Game18NConstString.CanNotWearThat);
            Assert.IsNotNull(say);
        }

        private void NoCanNotWearPacketSent()
        {
            var say = _session.LastPackets.OfType<SayiPacket>()
                .FirstOrDefault(p => p.Message == Game18NConstString.CanNotWearThat);
            Assert.IsNull(say);
        }

        private void CannotTradeAskWearingQnaiShouldHaveBeenSent()
        {
            var qnai = _session.LastPackets.OfType<QnaiPacket>().SingleOrDefault();
            Assert.IsNotNull(qnai);
            Assert.AreEqual(Game18NConstString.CannotTradeAskWearing, qnai.Question);
            var yes = qnai.YesPacket as UseItemPacket;
            Assert.IsNotNull(yes);
            Assert.AreEqual(1, yes.Mode);
            Assert.IsFalse(_session.LastPackets.OfType<QnaPacket>().Any());
        }

        private sealed class ItemInstanceForTest(short vnum) : NosCore.Data.Dto.ItemInstanceDto, IItemInstance
        {
            public new Guid Id { get; set; } = Guid.NewGuid();
            public new short ItemVNum { get; set; } = vnum;
            public Item Item { get; set; } = new() { VNum = vnum, Type = NoscorePocketType.Equipment };
            public object Clone() => MemberwiseClone();
        }
    }
}
