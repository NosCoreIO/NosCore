//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Specialists;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class WearHandlerSlotTests
    {
        private const short BagVNum = 100;
        private const short WornSpVNum = 101;

        private TestWorld World;
        private ClientSession _session;
        private WearHandler _handler;
        private Mock<IGameEventDispatcher> _gameEvents;
        private InventoryItemInstance _item;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(1);
            _session.Character.Level = 50;
            _session.Character.JobLevel = 50;
            _handler = new WearHandler(World.InventoryService, 
                World.Clock,
                World.WorldConfiguration,
                new Mock<NosCore.GameObject.Services.BattleService.IVitalityService>().Object,
                new Mock<NosCore.GameObject.Services.BattleService.IBattleStatsProvider>().Object,
                (_gameEvents = new Mock<IGameEventDispatcher>()).Object);
        }

        private WearableInstance NewWearable(short vnum, ItemType type, EquipmentType slot, ElementType element = ElementType.Neutral) =>
            new(new Item
            {
                VNum = vnum,
                Type = NoscorePocketType.Equipment,
                ItemType = type,
                EquipmentSlot = slot,
                Element = element,
            }, new Mock<ILogger<WearableInstance>>().Object, World.LogLanguageLocalizer) { ItemVNum = vnum };

        private WearableInstance InTheBag(ItemType type, EquipmentType slot, ElementType element = ElementType.Neutral)
        {
            var wearable = NewWearable(BagVNum, type, slot, element);
            _item = InventoryItemInstance.Create(wearable, _session.Character.CharacterId);
            _item.Slot = 0;
            _item.Type = NoscorePocketType.Equipment;
            _session.Character.Inventory[_item.ItemInstanceId] = _item;
            return wearable;
        }

        private void AWornSpecialist(ElementType element, ElementType secondary = ElementType.Neutral)
        {
            var sp = NewWearable(WornSpVNum, ItemType.Specialist, EquipmentType.Sp, element);
            sp.Item.SecondaryElement = secondary;
            var worn = InventoryItemInstance.Create(sp, _session.Character.CharacterId);
            worn.Slot = (short)EquipmentType.Sp;
            worn.Type = NoscorePocketType.Wear;
            _session.Character.Inventory[worn.ItemInstanceId] = worn;
        }

        private Task WearingAsync() => _handler.HandleRoutedAsync(new ItemUsedEvent(_session, _item, new UseItemPacket
        {
            VisualType = VisualType.Player,
            VisualId = _session.Character.CharacterId,
            Type = PocketType.Equipment,
            Slot = 0,
            Mode = 1,
            Parameter = 0,
        }));

        private bool WasWorn => _session.Character.Inventory.LoadBySlotAndType((short)_item.ItemInstance.Item.EquipmentSlot,
            NoscorePocketType.Wear)?.ItemInstanceId == _item.ItemInstanceId;

        private void TheWearerShouldBeTold(Game18NConstString message)
        {
            Assert.IsTrue(_session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == message)
                || _session.LastPackets.OfType<SayiPacket>().Any(p => p.Message == message), $"{message} was not sent");
            Assert.IsFalse(WasWorn);
        }

        [TestMethod]
        public async Task AHeroicItemIsCheckedAgainstTheHeroLevel()
        {
            var item = InTheBag(ItemType.Armor, EquipmentType.Armor);
            item.Item.IsHeroic = true;
            item.Item.LevelMinimum = 10;
            _session.Character.HeroLevel = 5;

            await WearingAsync();

            TheWearerShouldBeTold(Game18NConstString.CanNotWearThat);
        }

        [TestMethod]
        public async Task AnItemAboveTheWearersReputationIsRefused()
        {
            var item = InTheBag(ItemType.Armor, EquipmentType.Armor);
            item.Item.ReputationMinimum = 20;

            await WearingAsync();

            TheWearerShouldBeTold(Game18NConstString.CanNotWearThat);
        }

        [TestMethod]
        public async Task ATransformedPlayerCannotWearAFairyOfAnotherElement()
        {
            InTheBag(ItemType.Jewelery, EquipmentType.Fairy, ElementType.Water);
            AWornSpecialist(ElementType.Fire);
            _session.Character.UseSp = true;

            await WearingAsync();

            TheWearerShouldBeTold(Game18NConstString.SpecialistAndFairyDifferentElement);
        }

        [TestMethod]
        public async Task AFairyOfTheSpecialistsSecondElementFits()
        {
            InTheBag(ItemType.Jewelery, EquipmentType.Fairy, ElementType.Water);
            AWornSpecialist(ElementType.Fire, ElementType.Water);
            _session.Character.UseSp = true;

            await WearingAsync();

            Assert.IsTrue(WasWorn);
        }

        [TestMethod]
        public async Task AFairyIsShownToTheWholeMap()
        {
            InTheBag(ItemType.Jewelery, EquipmentType.Fairy, ElementType.Water);

            await WearingAsync();

            Assert.IsTrue(WasWorn);
            Assert.IsTrue(_session.Character.MapInstance.LastPackets.OfType<PairyPacket>().Any());
        }

        [TestMethod]
        public async Task ASpecialistCannotBeSwappedDuringItsCooldown()
        {
            InTheBag(ItemType.Specialist, EquipmentType.Sp);
            AWornSpecialist(ElementType.Fire);
            _session.Character.SpCooldown = 30;
            _session.Character.LastSp = World.Clock.GetCurrentInstant() - Duration.FromSeconds(10);

            await WearingAsync();

            var refusal = _session.LastPackets.OfType<MsgiPacket>().Single();
            Assert.AreEqual(Game18NConstString.CantTrasformWithSideEffect, refusal.Message);
            Assert.AreEqual(20, refusal.Game18NArguments.First());
            Assert.IsFalse(WasWorn);
        }

        [TestMethod]
        public async Task ASpecialistCannotBeSwappedWhileTransformed()
        {
            InTheBag(ItemType.Specialist, EquipmentType.Sp);
            _session.Character.UseSp = true;

            await WearingAsync();

            TheWearerShouldBeTold(Game18NConstString.SpecialistCardsCannotBeTradedWhileTransformed);
        }

        [TestMethod]
        public async Task ADestroyedSpecialistCannotBeWorn()
        {
            var sp = InTheBag(ItemType.Specialist, EquipmentType.Sp);
            sp.Rare = -2;

            await WearingAsync();

            TheWearerShouldBeTold(Game18NConstString.CantUseBecauseSoulDestroyed);
        }

        [TestMethod]
        public async Task WearingASpecialistShowsItsPoints()
        {
            InTheBag(ItemType.Specialist, EquipmentType.Sp);

            await WearingAsync();

            Assert.IsTrue(WasWorn);
            Assert.IsTrue(_session.LastPackets.OfType<SpPacket>().Any());
        }

        [TestMethod]
        public async Task WearingAnAmuletPlaysItsEffect()
        {
            InTheBag(ItemType.Jewelery, EquipmentType.Amulet);

            await WearingAsync();

            Assert.IsTrue(WasWorn);
            Assert.AreEqual(39, _session.LastPackets.OfType<EffectPacket>().Single().Id);
        }
    }
}
