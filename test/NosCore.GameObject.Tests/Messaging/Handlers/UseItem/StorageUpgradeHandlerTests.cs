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
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class StorageUpgradeHandlerTests
    {
        private TestWorld World;
        private const short ItemVNum = 1272;
        private ClientSession _session;
        private StorageUpgradeHandler _handler;
        private InventoryItemInstance _item;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _handler = World.Create<StorageUpgradeHandler>();
        }

        [TestMethod]
        public async Task WrongEffectIsIgnored()
        {
            await new Spec("Item with an unrelated Effect is ignored (no StaticBonus grant, no item consumption)")
                .Given(ItemInInventoryWithEffect_, ItemEffectType.Teleport)
                .WhenAsync(UsingTheItem)
                .Then(StaticBonusCountShouldBe_, 0)
                .And(ItemStackCountShouldBe_, (short)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DuplicateBackPackGrantIsRejected()
        {
            await new Spec("Using a second BackPack item when one is already granted emits NotInPair and does not consume the item")
                .Given(ItemInInventoryWithEffect_, ItemEffectType.InventoryUpgrade)
                .And(CharacterAlreadyHasStaticBonus_, StaticBonusType.BackPack)
                .WhenAsync(UsingTheItem)
                .Then(NotInPairMessageShouldBeSent)
                .And(ItemStackCountShouldBe_, (short)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DuplicateInventoryTicketGrantIsRejected()
        {
            await new Spec("Using a second InventoryTicketUpgrade item when one is already granted emits NotInPair")
                .Given(ItemInInventoryWithEffect_, ItemEffectType.InventoryTicketUpgrade)
                .And(CharacterAlreadyHasStaticBonus_, StaticBonusType.InventoryTicketUpgrade)
                .WhenAsync(UsingTheItem)
                .Then(NotInPairMessageShouldBeSent)
                .And(ItemStackCountShouldBe_, (short)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FirstBackPackGrantConsumesItemAndAddsBonus()
        {
            await new Spec("First BackPack grant adds the StaticBonus and consumes one item")
                .Given(ItemInInventoryWithEffect_, ItemEffectType.InventoryUpgrade)
                .WhenAsync(UsingTheItem)
                .Then(StaticBonusListShouldContain_, StaticBonusType.BackPack)
                .And(ItemStackCountShouldBe_, (short)0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PermanentBackPackStoresNullDateEnd()
        {
            await new Spec("A permanent knapsack grants a BackPack bonus that never ends")
                .Given(ItemInInventoryWithEffect_, ItemEffectType.PermanentInventoryUpgrade)
                .WhenAsync(UsingTheItem)
                .Then(StaticBonusListShouldContain_, StaticBonusType.BackPack)
                .And(StaticBonusDateEndShouldBeNull)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PermanentInventoryTicketGrantsTicketBonus()
        {
            await new Spec("A permanent inventory ticket grants the ticket bonus that never ends")
                .Given(ItemInInventoryWithEffect_, ItemEffectType.PermanentInventoryTicketUpgrade)
                .WhenAsync(UsingTheItem)
                .Then(StaticBonusListShouldContain_, StaticBonusType.InventoryTicketUpgrade)
                .And(StaticBonusDateEndShouldBeNull)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(30, false)]
        [DataRow(0, true)]
        public async Task ARaidInventoryTicketOpensTheLastRaidSlotsForItsDays(int days, bool permanent)
        {
            await new Spec("A raid inventory ticket opens the raid inventory's last slots, for its days or for good")
                .Given(ItemInInventoryWithEffect_, ItemEffectType.RaidInventoryUpgrade)
                .And(ItemHasEffectValueDays_, days)
                .WhenAsync(UsingTheItem)
                .Then(StaticBonusListShouldContain_, StaticBonusType.RaidInventoryUpgrade)
                .And(TheBonusShouldBePermanent_, permanent)
                .And(ItemStackCountShouldBe_, (short)0)
                .And(TheClientShouldOpen_ExtraRaidSlots, 14)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DuplicatePermanentBackPackGrantIsRejected()
        {
            await new Spec("A permanent knapsack is refused while a BackPack bonus is active")
                .Given(ItemInInventoryWithEffect_, ItemEffectType.PermanentInventoryUpgrade)
                .And(CharacterAlreadyHasStaticBonus_, StaticBonusType.BackPack)
                .WhenAsync(UsingTheItem)
                .Then(NotInPairMessageShouldBeSent)
                .And(ItemStackCountShouldBe_, (short)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TimedBackPackStoresDateEnd()
        {
            await new Spec("EffectValue>0 days stamps DateEnd = now + that many days")
                .Given(ItemInInventoryWithEffect_, ItemEffectType.InventoryUpgrade)
                .And(ItemHasEffectValueDays_, 30)
                .WhenAsync(UsingTheItem)
                .Then(StaticBonusDateEndShouldNotBeNull)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PetBasketUpgradeGrantsPetBasketAndConsumesItem()
        {
            await new Spec("PetBasketUpgrade grants PetBasket and consumes one item")
                .Given(ItemInInventoryWithEffect_, ItemEffectType.PetBasketUpgrade)
                .WhenAsync(UsingTheItem)
                .Then(StaticBonusListShouldContain_, StaticBonusType.PetBasket)
                .And(ItemStackCountShouldBe_, (short)0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PetBackpackUpgradeGrantsPetBackPackBonus()
        {
            await new Spec("PetBackpackUpgrade maps to the separate PetBackPack bonus slot")
                .Given(ItemInInventoryWithEffect_, ItemEffectType.PetBackpackUpgrade)
                .WhenAsync(UsingTheItem)
                .Then(StaticBonusListShouldContain_, StaticBonusType.PetBackPack)
                .And(ItemStackCountShouldBe_, (short)0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PermanentPetBasketGrantsPetBasketWithNoEndDate()
        {
            await new Spec("The permanent Pet Basket grants PetBasket for good and consumes the item")
                .Given(ItemInInventoryWithEffect_, ItemEffectType.PermanentPetBasket)
                .WhenAsync(UsingTheItem)
                .Then(StaticBonusListShouldContain_, StaticBonusType.PetBasket)
                .And(StaticBonusDateEndShouldBeNull)
                .And(ItemStackCountShouldBe_, (short)0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PermanentPartnerBackpackGrantsPetBackPackWithNoEndDate()
        {
            await new Spec("The permanent Partner's Backpack grants PetBackPack for good and consumes the item")
                .Given(ItemInInventoryWithEffect_, ItemEffectType.PermanentPartnerBackpack)
                .WhenAsync(UsingTheItem)
                .Then(StaticBonusListShouldContain_, StaticBonusType.PetBackPack)
                .And(StaticBonusDateEndShouldBeNull)
                .And(ItemStackCountShouldBe_, (short)0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DuplicatePetBasketIsRejectedWithNotInPair()
        {
            await new Spec("Second PetBasket grant emits NotInPair and does not consume the item")
                .Given(ItemInInventoryWithEffect_, ItemEffectType.PetBasketUpgrade)
                .And(CharacterAlreadyHasStaticBonus_, StaticBonusType.PetBasket)
                .WhenAsync(UsingTheItem)
                .Then(NotInPairMessageShouldBeSent)
                .And(ItemStackCountShouldBe_, (short)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DuplicatePetBackPackIsRejectedWithNotInPair()
        {
            await new Spec("Second PetBackPack grant emits NotInPair and does not consume the item")
                .Given(ItemInInventoryWithEffect_, ItemEffectType.PetBackpackUpgrade)
                .And(CharacterAlreadyHasStaticBonus_, StaticBonusType.PetBackPack)
                .WhenAsync(UsingTheItem)
                .Then(NotInPairMessageShouldBeSent)
                .And(ItemStackCountShouldBe_, (short)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUpgradeWithoutDaysNeverEnds()
        {
            await new Spec("EffectValue=0 means permanent: StaticBonus.DateEnd is null")
                .Given(ItemInInventoryWithEffect_, ItemEffectType.PetBasketUpgrade)
                .WhenAsync(UsingTheItem)
                .Then(StaticBonusDateEndShouldBeNull)
                .ExecuteAsync();
        }

        private void ItemInInventoryWithEffect_(ItemEffectType effect)
        {
            var item = new Item
            {
                VNum = ItemVNum,
                Type = NoscorePocketType.Main,
                Effect = effect,
                EffectValue = 0,
            };
            var inst = new ItemInstance(item) { Amount = 1 };
            _item = _session.Character.Hold(inst, NoscorePocketType.Main, 0);
        }

        private void ItemHasEffectValueDays_(int days) =>
            _item.ItemInstance.Item.EffectValue = days;

        private void CharacterAlreadyHasStaticBonus_(StaticBonusType type) =>
            _session.Character.StaticBonusList.Add(new StaticBonusDto
            {
                CharacterId = _session.Character.CharacterId,
                StaticBonusType = type,
            });

        private async Task UsingTheItem()
        {
            await _handler.HandleRoutedAsync(ItemUse.By(_session, _item, mode: 1));
        }

        private void StaticBonusCountShouldBe_(int expected) =>
            Assert.AreEqual(expected, _session.Character.StaticBonusList.Count);

        private void StaticBonusListShouldContain_(StaticBonusType type) =>
            Assert.IsTrue(_session.Character.StaticBonusList.Any(b => b.StaticBonusType == type));

        private void TheBonusShouldBePermanent_(bool permanent) =>
            Assert.AreEqual(permanent, _session.Character.StaticBonusList.Last().DateEnd is null);

        private void TheClientShouldOpen_ExtraRaidSlots(int slots) =>
            Assert.AreEqual(slots, _session.LastPackets.OfType<ExtsPacket>().Single().RaidExtension);

        private void StaticBonusDateEndShouldBeNull() =>
            Assert.IsNull(_session.Character.StaticBonusList.Last().DateEnd);

        private void StaticBonusDateEndShouldNotBeNull() =>
            Assert.IsNotNull(_session.Character.StaticBonusList.Last().DateEnd);

        private void ItemStackCountShouldBe_(short expected) =>
            Assert.AreEqual(expected, _session.Character.Inventory.CountItem(ItemVNum));

        private void NotInPairMessageShouldBeSent()
        {
            var say = _session.LastPackets.OfType<SayiPacket>()
                .FirstOrDefault(p => p.Message == Game18NConstString.NotInPair);
            Assert.IsNotNull(say);
        }
    }
}
