//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class FairyBoosterHandlerTests
    {
        private TestWorld World;
        private const short BoosterVNum = 1296;

        private ClientSession _session;
        private const short BoostCardId = 131;
        private BuffService _buffs;
        private FairyBoosterHandler _handler;
        private InventoryItemInstance _booster;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            var cards = World.Freeze<Mock<ICardCatalog>>();
            cards.Setup(c => c.GetItemCard(BoosterVNum)).Returns(new CardDto { CardId = BoostCardId, Duration = 6001 });
            cards.Setup(c => c.GetCardBCards(BoostCardId)).Returns(new List<BCardDto>());
            _buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(_buffs);
            _handler = World.Create<FairyBoosterHandler>();
        }

        [TestMethod]
        public async Task TheBoosterLastsAnHourAndUsesTheItemUp()
        {
            WearFairy();
            GiveBoosters(ItemEffectType.FairyBooster, 1);

            await UseAsync();

            var buff = _buffs.GetActiveBuffs(_session.Character).Single(b => b.CardId == BoostCardId);
            Assert.AreEqual(3600, (int)(buff.ExpiresAt - World.Clock.GetCurrentInstant()).TotalSeconds);
            Assert.IsTrue(buff.Static);
            Assert.AreEqual(0, _session.Character.Inventory.CountItem(BoosterVNum));
        }

        [TestMethod]
        public async Task ABoostedCharacterKeepsTheSecondBooster()
        {
            WearFairy();
            GiveBoosters(ItemEffectType.FairyBooster, 2);
            await UseAsync();
            World.Clock.Advance(Duration.FromMinutes(10));

            await UseAsync();

            Assert.AreEqual(1, _session.Character.Inventory.CountItem(BoosterVNum));
        }

        [TestMethod]
        public async Task AnotherEffectIsLeftToItsOwnHandler()
        {
            WearFairy();
            GiveBoosters(ItemEffectType.AncelloansBlessing, 1);

            await UseAsync();

            Assert.IsFalse(_buffs.HasBuff(_session.Character, BoostCardId));
            Assert.AreEqual(1, _session.Character.Inventory.CountItem(BoosterVNum));
        }

        [TestMethod]
        public async Task WithoutAFairyTheBoosterIsKeptAndTheClientIsTold()
        {
            GiveBoosters(ItemEffectType.FairyBooster, 1);

            await UseAsync();

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.NoFairyWithYou },
                _session.LastPackets.OfType<MsgiPacket>().Single());
            Assert.IsFalse(_buffs.HasBuff(_session.Character, BoostCardId));
            Assert.AreEqual(1, _session.Character.InventoryService.CountItem(BoosterVNum));
        }

        private void WearFairy()
        {
            var item = new Item
            {
                VNum = 254,
                Type = NoscorePocketType.Equipment,
                ItemType = ItemType.Jewelery,
                EquipmentSlot = EquipmentType.Fairy,
            };
            var worn = InventoryItemInstance.Create(
                new WearableInstance(item, new Mock<ILogger<WearableInstance>>().Object, World.LogLanguageLocalizer),
                _session.Character.CharacterId);
            worn.Slot = (short)EquipmentType.Fairy;
            worn.Type = NoscorePocketType.Wear;
            _session.Character.InventoryService[worn.ItemInstanceId] = worn;
        }

        private void GiveBoosters(ItemEffectType effect, short amount)
        {
            var item = new Item
            {
                VNum = BoosterVNum,
                Type = NoscorePocketType.Main,
                ItemType = ItemType.Special,
                Effect = effect,
            };
            var instance = new ItemInstanceForTest(BoosterVNum) { Amount = amount, Item = item };
            _booster = InventoryItemInstance.Create(instance, _session.Character.CharacterId);
            _booster.Slot = 5;
            _booster.Type = NoscorePocketType.Main;
            _session.Character.Inventory[_booster.ItemInstanceId] = _booster;
        }

        private Task UseAsync() => _handler.HandleRoutedAsync(new ItemUsedEvent(_session, _booster, new UseItemPacket
        {
            VisualType = NosCore.Shared.Enumerations.VisualType.Player,
            VisualId = _session.Character.CharacterId,
            Type = PocketType.Main,
            Slot = 5,
            Mode = 1,
            Parameter = 0,
        }));

        private sealed class ItemInstanceForTest(short vnum) : NosCore.Data.Dto.ItemInstanceDto, IItemInstance
        {
            public new Guid Id { get; set; } = Guid.NewGuid();
            public new short ItemVNum { get; set; } = vnum;
            public Item Item { get; set; } = new() { VNum = vnum, Type = NoscorePocketType.Main };
            public object Clone() => MemberwiseClone();
        }
    }
}
