//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SpecialistHolderService;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared.BDD;
using SpecLight;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.SpecialistHolderService
{
    [TestClass]
    public class SpecialistHolderServiceTests : SpecBase
    {
        private const short CardVNum = 912;
        private const short HolderVNum = 4500;
        private const short PetBeadVNum = 4501;
        private const short CardSlot = 0;
        private const byte HolderSlot = 1;

        private GameObject.Services.SpecialistHolderService.SpecialistHolderService _service;
        private SpecialistStoreResult _result;
        private SpecialistHolderHandler _takeOut;
        private InventoryItemInstance _holder;

        [TestInitialize]
        public override async Task SetupAsync()
        {
            DefaultItems.Add(new Item
            {
                Type = NoscorePocketType.Equipment, VNum = HolderVNum, ItemType = ItemType.Box, ItemSubType = 2,
                Effect = ItemEffectType.Holder, EffectValue = (int)HolderEffectValue.SpecialistCard
            });
            DefaultItems.Add(new Item
            {
                Type = NoscorePocketType.Equipment, VNum = PetBeadVNum, ItemType = ItemType.Box, ItemSubType = 0
            });
            await base.SetupAsync();
            _service = new GameObject.Services.SpecialistHolderService.SpecialistHolderService(World.InventoryService, ItemProvider);
            _takeOut = new SpecialistHolderHandler(World.InventoryService, _service, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
        }

        [TestMethod]
        public async Task StoringACardKeepsItsUpgradePerfectionAndPoints()
        {
            await new Spec("Dropping a trained card on an empty holder moves all its progress into the holder")
                .Given(ACardInTheBag)
                .And(AnEmptyHolder)
                .When(TheCardIsDroppedOnTheHolder)
                .Then(TheCardIsGone)
                .And(TheHolderKeepsTheCard)
                .And(TheResultShouldNameTheCardAndHolderSlots)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TakingTheCardOutGivesItBackUnchanged()
        {
            await new Spec("Using the filled holder gives back the card as it went in and uses up the holder")
                .Given(ACardInTheBag)
                .And(AnEmptyHolder)
                .And(TheCardIsDroppedOnTheHolder)
                .WhenAsync(TheHolderIsUsed)
                .Then(TheHolderIsGone)
                .And(TheHolderSlotIsCleared)
                .And(TheCardCameBackUnchanged)
                .And(TheClientIsTold_, Game18NConstString.SpecialistOutOfHolder)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATimedCardKeepsItsEndTimeThroughTheHolder()
        {
            await new Spec("A timed card that was worn still ends at the same time after a stay in a holder")
                .Given(ACardInTheBag)
                .And(TheCardEndsInAnHour)
                .And(AnEmptyHolder)
                .And(TheCardIsDroppedOnTheHolder)
                .And(TheHolderEndsWithTheCard)
                .WhenAsync(TheHolderIsUsed)
                .Then(TheCardStillEndsInAnHour)
                .ExecuteAsync();
        }

        private NodaTime.Instant InAnHour => World.Clock.GetCurrentInstant() + NodaTime.Duration.FromHours(1);

        private void TheCardEndsInAnHour() =>
            CardIn(NoscorePocketType.Equipment).NotNull().ItemInstance.ItemDeleteTime = InAnHour;

        private void TheHolderEndsWithTheCard()
        {
            Assert.AreEqual(InAnHour, Holder.ItemDeleteTime);
            Assert.IsFalse(Holder.CanChangeHands());
        }

        private void TheCardStillEndsInAnHour() =>
            Assert.AreEqual(InAnHour, CardIn(NoscorePocketType.Equipment).NotNull().ItemInstance.ItemDeleteTime);

        [TestMethod]
        public async Task TheCardComesBackWithoutItsSkin()
        {
            await new Spec("A skin worn by a card does not survive the card holder")
                .Given(ACardInTheBag)
                .And(TheCardWearsASkin)
                .And(AnEmptyHolder)
                .And(TheCardIsDroppedOnTheHolder)
                .WhenAsync(TheHolderIsUsed)
                .Then(TheCardCameBackWithoutASkin)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWornCardIsRefused()
        {
            await new Spec("A card the character is wearing cannot be put in a holder")
                .Given(AWornCard)
                .And(AnEmptyHolder)
                .When(TheCardIsDroppedOnTheHolder)
                .Then(TheHolderIsStillEmpty)
                .And(TheWornCardStays)
                .And(TheOutcomeShouldBe_, SpecialistStoreOutcome.Ignored)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFullHolderIsRefused()
        {
            await new Spec("A holder that already keeps a card does not take a second one")
                .Given(ACardInTheBag)
                .And(AHolderKeepingAnotherCard)
                .When(TheCardIsDroppedOnTheHolder)
                .Then(TheCardStaysInTheBag)
                .And(TheHolderStillKeepsTheOtherCard)
                .And(TheOutcomeShouldBe_, SpecialistStoreOutcome.Ignored)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherKindOfHolderIsRefused()
        {
            await new Spec("A pet bead does not take a specialist card")
                .Given(ACardInTheBag)
                .And(APetBead)
                .When(TheCardIsDroppedOnTheHolder)
                .Then(TheCardStaysInTheBag)
                .And(TheOutcomeShouldBe_, SpecialistStoreOutcome.Ignored)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACardWithADestroyedSoulIsRefused()
        {
            await new Spec("A card whose soul was destroyed cannot be stored")
                .Given(ADestroyedCardInTheBag)
                .And(AnEmptyHolder)
                .When(TheCardIsDroppedOnTheHolder)
                .Then(TheCardStaysInTheBag)
                .And(TheHolderIsStillEmpty)
                .And(TheOutcomeShouldBe_, SpecialistStoreOutcome.CannotStore)
                .ExecuteAsync();
        }

        private SpecialistInstance PlaceCard(NoscorePocketType pocket, short slot)
        {
            var card = (SpecialistInstance)ItemProvider.Create(CardVNum, 1, 0, 12);
            card.SpLevel = 80;
            card.Xp = 123_456;
            card.SpStoneUpgrade = 37;
            card.SpDamage = 10;
            card.SpDefence = 9;
            card.SpElement = 8;
            card.SpHp = 7;
            card.SpFire = 6;
            card.SpWater = 5;
            card.SpLight = 4;
            card.SpDark = 3;
            card.SlDamage = 40;
            card.SlDefence = 30;
            card.SlElement = 20;
            card.SlHp = 10;
            World.InventoryService.AddItemToPocket(Session.Character,
                InventoryItemInstance.Create(card, Session.Character.CharacterId), pocket, slot);
            return card;
        }

        private void ACardInTheBag() => PlaceCard(NoscorePocketType.Equipment, CardSlot);

        private void TheCardWearsASkin() =>
            ((SpecialistInstance)CardIn(NoscorePocketType.Equipment).NotNull().ItemInstance).Skin = 37;

        private void TheCardCameBackWithoutASkin() =>
            Assert.AreEqual((short)0, ((SpecialistInstance)CardIn(NoscorePocketType.Equipment).NotNull().ItemInstance).Skin);

        private void ADestroyedCardInTheBag() =>
            PlaceCard(NoscorePocketType.Equipment, CardSlot).Rare = SpUpgradeOperationBase.DestroyedSoulRare;

        private void AWornCard() => PlaceCard(NoscorePocketType.Wear, (short)EquipmentType.Sp);

        private void PlaceHolder(short vnum)
        {
            _holder = World.InventoryService.AddItemToPocket(Session.Character,
                InventoryItemInstance.Create(ItemProvider.Create(vnum, 1), Session.Character.CharacterId),
                NoscorePocketType.Equipment, HolderSlot).NotNull().Single();
        }

        private void AnEmptyHolder() => PlaceHolder(HolderVNum);

        private void APetBead() => PlaceHolder(PetBeadVNum);

        private void AHolderKeepingAnotherCard()
        {
            PlaceHolder(HolderVNum);
            Holder.HoldingVNum = 901;
            Holder.Upgrade = 3;
        }

        private BoxInstance Holder => (BoxInstance)_holder.ItemInstance;

        private void TheCardIsDroppedOnTheHolder() =>
            _result = _service.StoreFromEquipment(Session.Character, CardSlot, HolderSlot);

        private Task TheHolderIsUsed() =>
            _takeOut.HandleRoutedAsync(ItemUse.By(Session, _holder, type: PocketType.Equipment, slot: HolderSlot));

        private InventoryItemInstance? CardIn(NoscorePocketType pocket) =>
            Session.Character.Inventory.Values.FirstOrDefault(i => i.Type == pocket && i.ItemInstance.ItemVNum == CardVNum);

        private void TheCardIsGone() => Assert.IsNull(CardIn(NoscorePocketType.Equipment));

        private void TheCardStaysInTheBag() => Assert.IsNotNull(CardIn(NoscorePocketType.Equipment));

        private void TheWornCardStays() => Assert.IsNotNull(CardIn(NoscorePocketType.Wear));

        private void TheHolderIsStillEmpty() => Assert.IsTrue((Holder.HoldingVNum ?? 0) == 0);

        private void TheHolderStillKeepsTheOtherCard()
        {
            Assert.AreEqual((short)901, Holder.HoldingVNum);
            Assert.AreEqual((byte)3, Holder.Upgrade);
        }

        private void TheHolderIsGone() =>
            Assert.IsFalse(Session.Character.Inventory.Values.Any(i => i.ItemInstance.ItemVNum == HolderVNum));

        private void TheHolderKeepsTheCard()
        {
            Assert.AreEqual(CardVNum, Holder.HoldingVNum);
            Assert.AreEqual((byte)12, Holder.Upgrade);
            Assert.AreEqual((byte)80, Holder.SpLevel);
            Assert.AreEqual((byte)37, Holder.SpStoneUpgrade);
            Assert.AreEqual((short)40, Holder.SlDamage);
        }

        private void TheCardCameBackUnchanged()
        {
            var card = (SpecialistInstance)CardIn(NoscorePocketType.Equipment).NotNull().ItemInstance;
            Assert.AreEqual((byte)12, card.Upgrade);
            Assert.AreEqual((byte)80, card.SpLevel);
            Assert.AreEqual(123_456L, card.Xp);
            Assert.AreEqual((byte)37, card.SpStoneUpgrade);
            CollectionAssert.AreEqual(new byte[] { 10, 9, 8, 7, 6, 5, 4, 3 },
                new[] { card.SpDamage, card.SpDefence, card.SpElement, card.SpHp, card.SpFire, card.SpWater, card.SpLight, card.SpDark });
            CollectionAssert.AreEqual(new short[] { 40, 30, 20, 10 },
                new[] { card.SlDamage, card.SlDefence, card.SlElement, card.SlHp });
        }

        private IvnSubPacket LastRedrawOf(short slot) =>
            Session.LastPackets.OfType<IvnPacket>().SelectMany(p => p.IvnSubPackets ?? []).OfType<IvnSubPacket>().Last(i => i.Slot == slot);

        private void TheOutcomeShouldBe_(SpecialistStoreOutcome outcome) => Assert.AreEqual(outcome, _result.Value);

        private void TheResultShouldNameTheCardAndHolderSlots()
        {
            if (_result.Value is not SpecialistStored stored)
            {
                Assert.Fail();
                return;
            }

            Assert.AreEqual(CardSlot, stored.Card.Slot);
            Assert.IsNull(stored.Remaining);
            Assert.AreEqual((short)HolderSlot, stored.Holder.Slot);
        }

        private void TheHolderSlotIsCleared() => Assert.AreNotEqual(HolderVNum, LastRedrawOf(HolderSlot).VNum);

        private void TheClientIsTold_(Game18NConstString message) =>
            Assert.IsTrue(Session.LastPackets.OfType<MsgiPacket>().Any(m => m.Message == message));
    }
}
