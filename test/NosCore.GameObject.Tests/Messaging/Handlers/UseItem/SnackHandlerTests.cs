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
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.EquipmentService;
using Moq;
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
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class SnackHandlerTests
    {
        private TestWorld World;
        private const short SnackVNum = 2027;
        private ClientSession _session;
        private Mock<ICardCatalog> _cards;
        private SnackHandler _handler;
        private InventoryItemInstance _snack;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.MaxHp = 5000;
            _session.Character.MaxMp = 5000;
            _session.Character.Hp = 1000;
            _session.Character.Mp = 1000;
            _cards = World.Freeze<Mock<ICardCatalog>>();
            _cards.Setup(c => c.GetItemBCards(It.IsAny<short>())).Returns(new List<BCardDto>());
            World.Freeze<Mock<IEquipmentStatsService>>()
                .Setup(g => g.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            World.UseReal<IRecoveryBonusService, RecoveryBonusService>();
            _handler = World.Create<SnackHandler>();
        }

        [TestMethod]
        public async Task ASnackIsEatenAndStartsDigesting()
        {
            await new Spec("A snack plays the eat effect, is used up and queues a fifth of its value per tick")
                .Given(A_Restoring_Hp_Mp, ItemType.Snack, 250, 250)
                .WhenAsync(EatingIt)
                .Then(ItemCountShouldBe_, 0)
                .And(TheEatEffectShouldBeShown)
                .And(TheSnackScheduleShouldNextHeal_, 50)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSixthChickenMakesYouSick()
        {
            await new Spec("With five 250-HP snacks digesting, a sixth is refused with the sick message and kept")
                .Given(A_Restoring_Hp_Mp, ItemType.Snack, 250, 250)
                .And(_SnacksOf_PerTickAreDigesting, 5, 50)
                .WhenAsync(EatingIt)
                .Then(ItemCountShouldBe_, 1)
                .And(TheSickMessageShouldBeSaid)
                .And(TheSnackScheduleShouldNextHeal_, 250)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALoneBigSnackIsAccepted()
        {
            await new Spec("Nothing digesting: even a 2000-HP snack is eaten")
                .Given(A_Restoring_Hp_Mp, ItemType.Snack, 2000, 2000)
                .WhenAsync(EatingIt)
                .Then(ItemCountShouldBe_, 0)
                .And(TheSnackScheduleShouldNextHeal_, 400)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASnackWithABuffIsLeftToItsOwnHandler()
        {
            await new Spec("Items declaring buff cards are not flat snacks")
                .Given(A_Restoring_Hp_Mp, ItemType.Snack, 250, 250)
                .And(TheItemDeclaresABuff)
                .WhenAsync(EatingIt)
                .Then(ItemCountShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASnackAtFullHealthIsStillEaten()
        {
            await new Spec("Snacks are used up even when nothing is missing")
                .Given(A_Restoring_Hp_Mp, ItemType.Snack, 250, 250)
                .And(TheCharacterIsAtFullHealth)
                .WhenAsync(EatingIt)
                .Then(ItemCountShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FoodIsNotASnack()
        {
            await new Spec("Food has its own handler")
                .Given(A_Restoring_Hp_Mp, ItemType.Food, 300, 300)
                .WhenAsync(EatingIt)
                .Then(ItemCountShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ImprovedFoodMakesASnackHealMore()
        {
            await new Spec("A family with Improved Food and Snacks at 15% makes a 1 000 Hp snack heal 230 a tick instead of 200")
                .Given(A_Restoring_Hp_Mp, ItemType.Snack, 1000, 1000)
                .And(TheCharactersFamilyRaisesFoodBy_Percent, (short)15)
                .WhenAsync(EatingIt)
                .Then(TheSnackScheduleShouldNextHeal_, 230)
                .ExecuteAsync();
        }

        private void TheCharactersFamilyRaisesFoodBy_Percent(short percent) =>
            _session.Character.Family = new NosCore.GameObject.Services.FamilyService.Family
            {
                FamilyId = 1, Name = "Testers", FoodRecoveryPercent = percent,
            };

        private void A_Restoring_Hp_Mp(ItemType itemType, int hp, int mp)
        {
            var item = new Item
            {
                VNum = SnackVNum,
                Type = NoscorePocketType.Main,
                ItemType = itemType,
                Hp = (short)hp,
                Mp = (short)mp,
            };
            var instance = new ItemInstanceForTest(SnackVNum) { Amount = 1, Item = item };
            _snack = InventoryItemInstance.Create(instance, _session.Character.CharacterId);
            _snack.Slot = 0;
            _snack.Type = NoscorePocketType.Main;
            _session.Character.InventoryService[_snack.ItemInstanceId] = _snack;
        }

        private void _SnacksOf_PerTickAreDigesting(int count, int perTick)
        {
            for (var i = 0; i < count; i++)
            {
                _session.Character.Digestion.Snack.Add(perTick, perTick);
            }
        }

        private void TheItemDeclaresABuff() =>
            _cards.Setup(c => c.GetItemBCards(SnackVNum)).Returns(new List<BCardDto> { new() { ItemVNum = SnackVNum } });

        private void TheCharacterIsAtFullHealth()
        {
            _session.Character.Hp = _session.Character.MaxHp;
            _session.Character.Mp = _session.Character.MaxMp;
        }

        private async Task EatingIt()
        {
            _session.LastPackets.Clear();
            _session.Character.MapInstance.LastPackets.Clear();
            var packet = new UseItemPacket
            {
                VisualType = VisualType.Player,
                VisualId = _session.Character.CharacterId,
                Type = PocketType.Main,
                Slot = 0,
                Mode = 1,
                Parameter = 0,
            };
            await _handler.HandleRoutedAsync(new ItemUsedEvent(_session, _snack, packet));
        }

        private void ItemCountShouldBe_(int expected) =>
            Assert.AreEqual(expected, _session.Character.InventoryService.CountItem(SnackVNum));

        private void TheEatEffectShouldBeShown() =>
            Assert.IsTrue(_session.Character.MapInstance.LastPackets.OfType<EffectPacket>().Any(e => e.Id == 6000));

        private void TheSnackScheduleShouldNextHeal_(int perTick) =>
            Assert.AreEqual((perTick, perTick), _session.Character.Digestion.Snack.Tick());

        private void TheSickMessageShouldBeSaid()
        {
            var say = _session.LastPackets.OfType<SayiPacket>().SingleOrDefault();
            Assert.IsNotNull(say);
            Assert.AreEqual(Game18NConstString.FeelingSick, say.Message);
            Assert.AreEqual(SayColorType.BubbleOnly, say.Type);
            Assert.AreEqual(_session.Character.CharacterId, say.VisualId);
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
