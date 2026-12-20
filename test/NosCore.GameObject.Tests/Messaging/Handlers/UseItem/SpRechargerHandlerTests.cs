//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core.Configuration;
using System.Collections.Generic;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class SpRechargerHandlerTests
    {
        private TestWorld World;
        private const short RechargerVNum = 5500;
        private const int MaxAdditionalSp = 100_000;
        private ClientSession _session;
        private SpRechargerHandler _handler;
        private InventoryItemInstance _recharger;
        private BuffService _buffs;
        private const short LowDebuff = 900;
        private const short HighDebuff = 901;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            World.WorldConfiguration.Value.MaxAdditionalSpPoints = MaxAdditionalSp;
            var cards = World.Freeze<Mock<ICardCatalog>>();
            cards.Setup(c => c.GetCard(LowDebuff)).Returns(new CardDto { CardId = LowDebuff, Level = 3, BuffType = BuffType.Bad, Duration = 600 });
            cards.Setup(c => c.GetCard(HighDebuff)).Returns(new CardDto { CardId = HighDebuff, Level = 4, BuffType = BuffType.Bad, Duration = 600 });
            _buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(_buffs);
            _handler = World.Create<SpRechargerHandler>();
        }

        [TestMethod]
        public async Task RechargerBelowCapIsConsumedAndAddsSpPoints()
        {
            await new Spec("A recharger consumed below the SP-addition cap debits one item and increases SpAdditionPoint by EffectValue")
                .Given(RechargerInInventoryWith_EffectAndValue_, ItemEffectType.DroppedSpRecharger, 30_000)
                .And(CharacterHasSpAdditionPoint_, 10_000)
                .WhenAsync(UsingTheRecharger)
                .Then(RechargerStackCountShouldBe_, (short)0)
                .And(SpAdditionPointShouldBe_, 40_000)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RechargerAtCapIsRejectedWithMessageAndNotConsumed()
        {
            await new Spec("At SP-addition cap the recharger emits CannotBeUsedExceedsCapacity and is not consumed")
                .Given(RechargerInInventoryWith_EffectAndValue_, ItemEffectType.DroppedSpRecharger, 30_000)
                .And(CharacterHasSpAdditionPoint_, MaxAdditionalSp)
                .WhenAsync(UsingTheRecharger)
                .Then(RechargerStackCountShouldBe_, (short)1)
                .And(SpAdditionPointShouldBe_, MaxAdditionalSp)
                .And(CannotBeUsedExceedsCapacityMessageShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAdditionalPointsRechargerSaysHowManyPointsItGave()
        {
            RechargerInInventoryWith_EffectAndValue_(ItemEffectType.PremiumSpRecharger, 30_000);
            _session.Character.SpAdditionPoint = 0;

            await UsingTheRecharger();

            PacketAssert.AreEqual(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ReceiveSpecialistPoints, 4, 30_000),
                _session.LastPackets.OfType<MsgiPacket>().Single());
        }

        [TestMethod]
        public async Task ABasicRechargerFillsBasicPointsAndLeavesAdditionalOnes()
        {
            RechargerInInventoryWith_EffectAndValue_(ItemEffectType.CraftedSpRecharger, 10_000);
            var character = _session.Character;
            character.SpPoint = 2_500;
            character.SpAdditionPoint = 10_000;

            await UsingTheRecharger();

            character = _session.Character;
            Assert.AreEqual(World.WorldConfiguration.Value.MaxSpPoints, character.SpPoint);
            Assert.AreEqual(10_000, character.SpAdditionPoint);
            Assert.AreEqual(0, character.InventoryService.CountItem(RechargerVNum));
            PacketAssert.AreEqual(I18NPackets.Msgi(MessageType.Default, Game18NConstString.AddedTenThousandSpecialistPoint),
                _session.LastPackets.OfType<MsgiPacket>().Single());
        }

        [TestMethod]
        public async Task ABasicRechargerIsRefusedWhenBasicPointsAreFull()
        {
            RechargerInInventoryWith_EffectAndValue_(ItemEffectType.CraftedSpRecharger, 10_000);
            var character = _session.Character;
            character.SpPoint = World.WorldConfiguration.Value.MaxSpPoints;
            character.SpAdditionPoint = 0;

            await UsingTheRecharger();

            Assert.AreEqual(1, _session.Character.InventoryService.CountItem(RechargerVNum));
            Assert.AreEqual(0, _session.Character.SpAdditionPoint);
            CannotBeUsedExceedsCapacityMessageShouldBeSent();
        }

        [TestMethod]
        public async Task NonRechargerItemIsIgnored()
        {
            await new Spec("An item that is not a SpRecharger is ignored by the handler (no item consumption, no SP change)")
                .Given(RechargerInInventoryWith_EffectAndValue_, ItemEffectType.Teleport, 999)
                .And(CharacterHasSpAdditionPoint_, 10_000)
                .WhenAsync(UsingTheRecharger)
                .Then(RechargerStackCountShouldBe_, (short)1)
                .And(SpAdditionPointShouldBe_, 10_000)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RechargerAddsCappedAtMaxEvenIfEffectValueWouldOverflow()
        {
            await new Spec("AddAdditionalSpPoints clamps the result so the cap is never exceeded")
                .Given(RechargerInInventoryWith_EffectAndValue_, ItemEffectType.DroppedSpRecharger, 50_000)
                .And(CharacterHasSpAdditionPoint_, MaxAdditionalSp - 10)
                .WhenAsync(UsingTheRecharger)
                .Then(RechargerStackCountShouldBe_, (short)0)
                .And(SpAdditionPointShouldBe_, MaxAdditionalSp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FafnirsFriedDinnerRestoresAFifthAndRemovesLowDebuffs()
        {
            RechargerInInventoryWith_EffectAndValue_(ItemEffectType.PremiumSpRecharger, 100);
            _recharger.ItemInstance.Item.RestoresPercent = 20;
            _recharger.ItemInstance.Item.RemovesDebuffsUpToLevel = 3;
            var character = _session.Character;
            character.SpAdditionPoint = 0;
            character.Hp = 1;
            character.Mp = 1;
            await _buffs.ApplyAsync(character, new CardDto { CardId = LowDebuff, Level = 3, BuffType = BuffType.Bad, Duration = 600 }, new List<BCardDto>(), null);
            await _buffs.ApplyAsync(character, new CardDto { CardId = HighDebuff, Level = 4, BuffType = BuffType.Bad, Duration = 600 }, new List<BCardDto>(), null);

            await UsingTheRecharger();

            character = _session.Character;
            Assert.AreEqual(100, character.SpAdditionPoint);
            Assert.AreEqual(1 + character.MaxHp / 5, character.Hp);
            Assert.AreEqual(1 + character.MaxMp / 5, character.Mp);
            Assert.IsFalse(_buffs.HasBuff(character, LowDebuff));
            Assert.IsTrue(_buffs.HasBuff(character, HighDebuff));
        }

        [TestMethod]
        public async Task ASmallSpecialPotionFillsTheHpBarOnly()
        {
            RechargerInInventoryWith_EffectAndValue_(ItemEffectType.PremiumSpRecharger, 30_000);
            _recharger.ItemInstance.Item.RestoresAllHp = true;
            var character = _session.Character;
            character.SpAdditionPoint = 0;
            character.Hp = 1;
            character.Mp = 1;

            await UsingTheRecharger();

            character = _session.Character;
            Assert.AreEqual(30_000, character.SpAdditionPoint);
            Assert.AreEqual(character.MaxHp, character.Hp);
            Assert.AreEqual(1, character.Mp);
        }

        [TestMethod]
        public async Task ALargeSpecialPotionFillsBothBarsAndRemovesEveryDebuff()
        {
            RechargerInInventoryWith_EffectAndValue_(ItemEffectType.PremiumSpRecharger, 180_000);
            _recharger.ItemInstance.Item.RestoresAllHp = true;
            _recharger.ItemInstance.Item.RestoresAllMp = true;
            _recharger.ItemInstance.Item.RemovesDebuffsUpToLevel = byte.MaxValue;
            var character = _session.Character;
            character.SpAdditionPoint = 0;
            character.Hp = 1;
            character.Mp = 1;
            await _buffs.ApplyAsync(character, new CardDto { CardId = HighDebuff, Level = 4, BuffType = BuffType.Bad, Duration = 600 }, new List<BCardDto>(), null);

            await UsingTheRecharger();

            character = _session.Character;
            Assert.AreEqual(MaxAdditionalSp, character.SpAdditionPoint);
            Assert.AreEqual(character.MaxHp, character.Hp);
            Assert.AreEqual(character.MaxMp, character.Mp);
            Assert.IsFalse(_buffs.HasBuff(character, HighDebuff));
        }

        [TestMethod]
        public async Task APlainRechargerLeavesHpAndDebuffsAlone()
        {
            RechargerInInventoryWith_EffectAndValue_(ItemEffectType.PremiumSpRecharger, 30_000);
            var character = _session.Character;
            character.SpAdditionPoint = 0;
            character.Hp = 1;
            await _buffs.ApplyAsync(character, new CardDto { CardId = LowDebuff, Level = 3, BuffType = BuffType.Bad, Duration = 600 }, new List<BCardDto>(), null);

            await UsingTheRecharger();

            Assert.AreEqual(1, _session.Character.Hp);
            Assert.IsTrue(_buffs.HasBuff(_session.Character, LowDebuff));
        }

        private void RechargerInInventoryWith_EffectAndValue_(ItemEffectType effect, int effectValue)
        {
            var item = new Item
            {
                VNum = RechargerVNum,
                Type = NoscorePocketType.Main,
                ItemType = ItemType.Special,
                Effect = effect,
                EffectValue = effectValue,
            };
            var inst = new ItemInstanceForTest(RechargerVNum) { Amount = 1, Item = item };
            _recharger = InventoryItemInstance.Create(inst, _session.Character.CharacterId);
            _recharger.Slot = 0;
            _recharger.Type = NoscorePocketType.Main;
            _session.Character.InventoryService[_recharger.ItemInstanceId] = _recharger;
        }

        private void CharacterHasSpAdditionPoint_(int points)
        {
            _session.Character.SpAdditionPoint = points;
        }

        private async Task UsingTheRecharger()
        {
            var packet = new UseItemPacket
            {
                VisualType = VisualType.Player,
                VisualId = _session.Character.CharacterId,
                Type = PocketType.Main,
                Slot = 0,
                Mode = 1,
                Parameter = 0,
            };
            await _handler.HandleRoutedAsync(new ItemUsedEvent(_session, _recharger, packet));
        }

        private void RechargerStackCountShouldBe_(short expected) =>
            Assert.AreEqual(expected, _session.Character.InventoryService.CountItem(RechargerVNum));

        private void SpAdditionPointShouldBe_(int expected) =>
            Assert.AreEqual(expected, _session.Character.SpAdditionPoint);

        private void CannotBeUsedExceedsCapacityMessageShouldBeSent()
        {
            var msg = _session.LastPackets.OfType<MsgiPacket>()
                .FirstOrDefault(m => m.Message == Game18NConstString.CannotBeUsedExceedsCapacity);
            Assert.IsNotNull(msg);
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
