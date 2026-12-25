//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.SpUpgradeService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD;
using SpecLight;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Tests.Services.UpgradeService
{
    [TestClass]
    public class EventSpUpgradeOperationTests : SpecBase
    {
        private const short ScrollSlot = 0;
        private const short ChickenScroll = 5107;
        private const short ChickenCard = 907;
        private const short PyjamaScroll = 5207;
        private const short PyjamaCard = 900;
        private const short PirateScroll = 5519;
        private const short PirateCard = 4099;
        private const short EventPirateCard = 4100;

        private const short JajamaruScroll = 13871;
        private const short JajamaruCard = 908;

        private static readonly Dictionary<short, UpgradePacketType> Windows = new()
        {
            [ChickenScroll] = UpgradePacketType.UpgradeSpChiken,
            [ChickenCard] = UpgradePacketType.UpgradeSpChiken,
            [PyjamaScroll] = UpgradePacketType.UpgradeSpPyjama,
            [PyjamaCard] = UpgradePacketType.UpgradeSpPyjama,
            [PirateScroll] = UpgradePacketType.UpgradeSpPirate,
            [PirateCard] = UpgradePacketType.UpgradeSpPirate,
            [EventPirateCard] = UpgradePacketType.UpgradeSpPirate,
            [JajamaruScroll] = UpgradePacketType.UpgradeSpJajamaru,
            [JajamaruCard] = UpgradePacketType.UpgradeSpJajamaru,
        };

        private Mock<IRandomProvider> _random;
        private EventSpUpgradeOperationBase[] _operations;
        private SpecialistInstance _card;
        private IReadOnlyList<IPacket> _result = Array.Empty<IPacket>();

        [TestInitialize]
        public override async Task SetupAsync()
        {
            await base.SetupAsync();
            _random = new Mock<IRandomProvider>();
            var catalog = new ItemCatalog(new[] { ChickenScroll, PyjamaScroll, PirateScroll, JajamaruScroll }
                .Select(vnum => (ItemDto)ScrollItem(vnum)).ToList());
            _operations = new EventSpUpgradeOperationBase[]
            {
                new ChickenSpUpgradeOperation(World.InventoryService, _random.Object, World.ActionLog.Object, new SpUpgradeService(), catalog, Mock.Of<IUpgradeAnnouncementService>(), Mock.Of<IFamilyLogService>()),
                new PyjamaSpUpgradeOperation(World.InventoryService, _random.Object, World.ActionLog.Object, new SpUpgradeService(), catalog, Mock.Of<IUpgradeAnnouncementService>(), Mock.Of<IFamilyLogService>()),
                new PirateSpUpgradeOperation(World.InventoryService, _random.Object, World.ActionLog.Object, new SpUpgradeService(), catalog, Mock.Of<IUpgradeAnnouncementService>(), Mock.Of<IFamilyLogService>()),
                new JajamaruSpUpgradeOperation(World.InventoryService, _random.Object, World.ActionLog.Object, new SpUpgradeService(), catalog, Mock.Of<IUpgradeAnnouncementService>(), Mock.Of<IFamilyLogService>()),
            };
            CharacterHasGold(1_000);
        }

        [TestMethod]
        public async Task ASuccessRaisesThePyjamaCardForOneScroll()
        {
            await new Spec("A successful roll raises the Pyjama card by one and spends one scroll and nothing else")
                .Given(ACard_At_, PyjamaCard, (byte)0)
                .And(Scrolls_, PyjamaScroll, (short)2)
                .And(TheRollIs_, 0.99)
                .WhenAsync(UpgradingIn_, UpgradePacketType.UpgradeSpPyjama)
                .Then(TheCardShouldBeAt_, (byte)1)
                .And(ScrollsLeftShouldBe_, PyjamaScroll, 1)
                .And(GoldShouldBe, 1_000L)
                .And(TheMessageShouldBe_, Game18NConstString.UpgradeSuccessful)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedRollKeepsTheChickenCardAndSpendsTheScroll()
        {
            await new Spec("A failed roll leaves the Chicken card as it was but still spends the scroll")
                .Given(ACard_At_, ChickenCard, (byte)0)
                .And(Scrolls_, ChickenScroll, (short)1)
                .And(TheRollIs_, 0.10)
                .WhenAsync(UpgradingIn_, UpgradePacketType.UpgradeSpChiken)
                .Then(TheCardShouldBeAt_, (byte)0)
                .And(TheCardShouldNotBeDestroyed)
                .And(ScrollsLeftShouldBe_, ChickenScroll, 0)
                .And(TheMessageShouldBe_, Game18NConstString.SpecialistUpgradeFailed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEventCardUsesItsOwnSuccessTable()
        {
            // From +3 an event card succeeds 65% of the time against 60% for a regular card.
            await new Spec("A roll that would fail a regular card from +3 raises the Chicken card")
                .Given(ACard_At_, ChickenCard, (byte)3)
                .And(Scrolls_, ChickenScroll, (short)1)
                .And(TheRollIs_, 0.37)
                .WhenAsync(UpgradingIn_, UpgradePacketType.UpgradeSpChiken)
                .Then(TheCardShouldBeAt_, (byte)4)
                .And(ScrollsLeftShouldBe_, ChickenScroll, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheEventPirateCardIsUpgradedToo()
        {
            await new Spec("The event copy of the Pirate card is upgraded with the Pirate scroll")
                .Given(ACard_At_, EventPirateCard, (byte)3)
                .And(Scrolls_, PirateScroll, (short)1)
                .And(TheRollIs_, 0.99)
                .WhenAsync(UpgradingIn_, UpgradePacketType.UpgradeSpPirate)
                .Then(TheCardShouldBeAt_, (byte)4)
                .And(ScrollsLeftShouldBe_, PirateScroll, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheJajamaruCardHasItsOwnScroll()
        {
            await new Spec("A successful roll raises the Jajamaru card by one for one of its scrolls")
                .Given(ACard_At_, JajamaruCard, (byte)3)
                .And(Scrolls_, JajamaruScroll, (short)1)
                .And(TheRollIs_, 0.99)
                .WhenAsync(UpgradingIn_, UpgradePacketType.UpgradeSpJajamaru)
                .Then(TheCardShouldBeAt_, (byte)4)
                .And(ScrollsLeftShouldBe_, JajamaruScroll, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheWorstRollDoesNotDestroyAnEventCard()
        {
            await new Spec("The worst roll at a high level is a plain failure, as the window names no other risk")
                .Given(ACard_At_, JajamaruCard, (byte)14)
                .And(Scrolls_, JajamaruScroll, (short)1)
                .And(TheRollIs_, 0.0)
                .WhenAsync(UpgradingIn_, UpgradePacketType.UpgradeSpJajamaru)
                .Then(TheCardShouldBeAt_, (byte)14)
                .And(TheCardShouldNotBeDestroyed)
                .And(ScrollsLeftShouldBe_, JajamaruScroll, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WithoutTheScrollNothingHappens()
        {
            await new Spec("Without the card's own scroll the upgrade is refused and the card is left alone")
                .Given(ACard_At_, PyjamaCard, (byte)0)
                .And(Scrolls_, ChickenScroll, (short)1)
                .And(TheRollIs_, 0.99)
                .WhenAsync(UpgradingIn_, UpgradePacketType.UpgradeSpPyjama)
                .Then(TheRefusalShouldBe_, Game18NConstString.NotEnoughIngredients)
                .And(TheCardShouldBeAt_, (byte)0)
                .And(ScrollsLeftShouldBe_, ChickenScroll, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherCardCannotBeUpgradedInTheWindow()
        {
            await new Spec("A card that is not the window's own is refused and the scroll is kept")
                .Given(ACard_At_, ChickenCard, (byte)0)
                .And(Scrolls_, PyjamaScroll, (short)1)
                .And(TheRollIs_, 0.99)
                .WhenAsync(UpgradingIn_, UpgradePacketType.UpgradeSpPyjama)
                .Then(TheRefusalShouldBe_, Game18NConstString.CardCannotBeUpgraded)
                .And(TheCardShouldBeAt_, (byte)0)
                .And(ScrollsLeftShouldBe_, PyjamaScroll, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UsingTheScrollOpensItsWindow()
        {
            await new Spec("Using the Pirate scroll opens the Pirate upgrade window and keeps the scroll")
                .Given(Scrolls_, PirateScroll, (short)1)
                .WhenAsync(UsingTheScrollIn_, ScrollSlot)
                .Then(TheWindowShouldBe_, WindowType.UpgradeSpPirate)
                .And(TheScrollWindowShouldBeOpen)
                .And(ScrollsLeftShouldBe_, PirateScroll, 1)
                .ExecuteAsync();
        }

        private void ACard_At_(short vnum, byte upgrade)
        {
            _card = new SpecialistInstance(new Item
            {
                VNum = vnum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist,
                EquipmentSlot = EquipmentType.Sp, Morph = 12,
                Effect = ItemEffectType.EventSpecialist, EffectValue = (int)Windows[vnum],
            })
            {
                Amount = 1,
                Upgrade = upgrade,
                SpLevel = 99,
            };
            Session.Character.Hold(_card, NoscorePocketType.Equipment, 0);
        }

        private void Scrolls_(short vnum, short amount)
        {
            Session.Character.Hold(new ItemInstance(ScrollItem(vnum)) { Amount = amount },
                NoscorePocketType.Main, ScrollSlot);
        }

        private static Item ScrollItem(short vnum) => new()
        {
            VNum = vnum, Type = NoscorePocketType.Main,
            Effect = ItemEffectType.EventSpUpgradeScroll, EffectValue = (int)Windows[vnum],
        };

        private void TheRollIs_(double value) => _random.Setup(r => r.NextDouble()).Returns(value);

        private async Task UpgradingIn_(UpgradePacketType kind)
        {
            var operation = _operations.Single(o => o.Kind == kind);
            _result = await operation.ExecuteAsync(Session, new UpgradePacket
            {
                UpgradeType = kind,
                InventoryType = PocketType.Equipment,
                Slot = 0,
            });
        }

        private Task UsingTheScrollIn_(short slot)
        {
            var scroll = Session.Character.Inventory.LoadBySlotAndType(slot, NoscorePocketType.Main).NotNull();
            return new UpgradeWindowItemHandler(_operations, World.NpcDialogService)
                .HandleRoutedAsync(ItemUse.By(Session, scroll, slot: slot));
        }

        private void TheCardShouldBeAt_(byte upgrade) => Assert.AreEqual(upgrade, _card.Upgrade);

        private void TheCardShouldNotBeDestroyed() =>
            Assert.AreNotEqual(SpUpgradeOperationBase.DestroyedSoulRare, _card.Rare);

        private void ScrollsLeftShouldBe_(short vnum, int amount) =>
            Assert.AreEqual(amount, Session.Character.Inventory.CountItem(vnum));

        private void TheMessageShouldBe_(Game18NConstString message) =>
            Assert.AreEqual(message, _result.OfType<MsgiPacket>().Single().Message);

        private void TheRefusalShouldBe_(Game18NConstString message) =>
            Assert.AreEqual(message, _result.OfType<SayiPacket>().Single().Message);

        private void TheWindowShouldBe_(WindowType window) =>
            Assert.AreEqual(window, GetLastPacket<WopenPacket>().NotNull().Type);

        private void TheScrollWindowShouldBeOpen() =>
            Assert.IsTrue(World.NpcDialogService.IsOpen(Session.Character, NpcDialogWindow.UpgradeScroll));
    }
}
