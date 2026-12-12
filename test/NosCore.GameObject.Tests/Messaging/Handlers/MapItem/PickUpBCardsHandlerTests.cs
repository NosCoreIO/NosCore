//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.MapItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.ClientPackets.Drops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.MapItem
{
    [TestClass]
    public class PickUpBCardsHandlerTests
    {
        private const short FakePotionVNum = 1076;
        private const short CapsuleVNum = 1074;

        private TestWorld World;
        private ClientSession _session;
        private PickUpBCardsHandler _handler;
        private readonly Item _fakePotion = MapItem(FakePotionVNum);
        private readonly Item _capsule = MapItem(CapsuleVNum);

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            World.Inject<IItemCatalog>(new ItemCatalog(new List<ItemDto> { _fakePotion, _capsule }));
            var cards = World.Freeze<Mock<ICardCatalog>>();
            cards.Setup(c => c.GetItemBCards(FakePotionVNum)).Returns(new[]
            {
                Card(FakePotionVNum, BCardEffect.HealingBurningAndCastingDecreaseHp, 400),
                Card(FakePotionVNum, BCardEffect.HealingBurningAndCastingDecreaseMp, 400)
            });
            cards.Setup(c => c.GetItemBCards(CapsuleVNum)).Returns(new[]
            {
                Card(CapsuleVNum, BCardEffect.RecoveryAndDamagePercentHpRecovered, 20),
                Card(CapsuleVNum, BCardEffect.RecoveryAndDamagePercentMpRecovered, 20)
            });
            World.Inject<IBuffService>(World.Create<BuffService>());
            _handler = World.Create<PickUpBCardsHandler>();
        }

        [TestMethod]
        public async Task AFakePotionHurtsThePlayerWhoPicksItUp()
        {
            var character = _session.Character;
            character.Hp = 500;
            character.Mp = 219;

            var evt = Drop(FakePotionVNum, VisualType.Player);
            await _handler.Handle(evt);

            Assert.AreEqual(100, character.Hp);
            Assert.AreEqual(0, character.Mp);
            Assert.IsNull(character.MapInstance.TryGetMapItem(evt.VisualId));
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.FakePotionUsed },
                _session.LastPackets.OfType<MsgiPacket>().Single());
            PacketAssert.AreEqual(new DmPacket
            {
                VisualType = VisualType.Player,
                VisualId = character.VisualId,
                Damages = 400,
                DamageType = DamagePacketType.Damage
            }, character.MapInstance.LastPackets.OfType<DmPacket>().Single());
        }

        [TestMethod]
        public async Task AFakePotionNeverKills()
        {
            _session.Character.Hp = 100;

            await _handler.Handle(Drop(FakePotionVNum, VisualType.Player));

            Assert.AreEqual(1, _session.Character.Hp);
        }

        [TestMethod]
        public async Task AHealingCapsuleGivesBackAShareOfHpAndMpWithoutTheFakePotionLine()
        {
            var character = _session.Character;
            character.Hp = 1;
            character.Mp = 0;

            await _handler.Handle(Drop(CapsuleVNum, VisualType.Player));

            Assert.AreEqual(1 + character.MaxHp * 20 / 100, character.Hp);
            Assert.AreEqual(character.MaxMp * 20 / 100, character.Mp);
            Assert.IsFalse(_session.LastPackets.OfType<MsgiPacket>().Any());
        }

        [TestMethod]
        public async Task APetLeavesItOnTheGround()
        {
            var hp = _session.Character.Hp;
            var evt = Drop(FakePotionVNum, VisualType.Npc);

            await _handler.Handle(evt);

            Assert.AreEqual(hp, _session.Character.Hp);
            Assert.IsNotNull(_session.Character.MapInstance.TryGetMapItem(evt.VisualId));
        }

        private MapItemPickedUpEvent Drop(short vnum, VisualType picker)
        {
            var item = vnum == FakePotionVNum ? _fakePotion : _capsule;
            var mapItem = World.MapItemProvider.NotNull().Create(_session.Character.MapInstance,
                new ItemInstance(item) { Amount = 1 }, _session.Character.PositionX, _session.Character.PositionY);
            return new MapItemPickedUpEvent(_session, mapItem.VisualId, vnum, 1, mapItem.ItemInstance,
                new GetPacket { PickerType = picker, PickerId = _session.Character.VisualId, VisualId = mapItem.VisualId });
        }

        private static Item MapItem(short vnum) => new()
        {
            VNum = vnum,
            Type = NoscorePocketType.Main,
            ItemType = ItemType.Map,
            Effect = ItemEffectType.PickUpBCards,
            Name = new I18NString { [RegionType.EN] = "Potion" }
        };

        private static BCardDto Card(short vnum, BCardEffect effect, short value) => new()
        {
            ItemVNum = vnum,
            Type = effect.Type(),
            SubType = effect.SubType(),
            FirstData = value
        };
    }
}
