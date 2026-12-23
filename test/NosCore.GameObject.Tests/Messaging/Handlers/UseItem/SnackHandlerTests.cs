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
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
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
            World.UseReal<IBuffService, BuffService>();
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
        [DataRow(960, 960, true)]
        [DataRow(1600, 800, true)]
        [DataRow(1000, 1000, false)]
        public async Task AThousandMpStillOwedMakesYouSick(int hpLeft, int mpLeft, bool accepted)
        {
            await new Spec("Another snack is refused and kept while 1 000 MP or more is still being digested")
                .Given(A_Restoring_Hp_Mp, ItemType.Snack, 250, 250)
                .And(_Hp_MpAreStillDigesting, hpLeft, mpLeft)
                .WhenAsync(EatingIt)
                .Then(ItemCountShouldBe_, accepted ? 0 : 1)
                .And(TheSickMessageShouldBeSaid_, !accepted)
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
        public async Task ASnackThatAlsoRestoresAtOnceDoesBoth()
        {
            await new Spec("5% of the maximum, 1 000 at least, comes at once; the rest is digested")
                .Given(A_Restoring_Hp_Mp, ItemType.Snack, 2000, 2000)
                .And(TheItemRestores_PercentAtOnceButAtLeast_, 5, 1000)
                .WhenAsync(EatingIt)
                .Then(ItemCountShouldBe_, 0)
                .And(TheBarsShouldHoldHp_Mp_, 1000 + 1040, 1000 + 1000)
                .And(TheRestoreEffectShouldBeShownOncePerBar)
                .And(TheSnackScheduleShouldNextHeal_, 400)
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
            var instance = new ItemInstance(item) { Amount = 1 };
            _snack = _session.Character.Hold(instance, NoscorePocketType.Main, 0);
        }

        private void _Hp_MpAreStillDigesting(int hp, int mp) => _session.Character.Digestion.Snack.Add(hp, mp);

        private void TheItemRestores_PercentAtOnceButAtLeast_(int percent, int atLeast)
        {
            _session.Character.MaxHp = 20854;
            _cards.Setup(c => c.GetItemBCards(SnackVNum)).Returns(new List<BCardDto>
            {
                RestoreLine(41, percent, atLeast), RestoreLine(42, percent, atLeast),
            });
        }

        private static BCardDto RestoreLine(byte subType, int percent, int atLeast) => new()
        {
            ItemVNum = SnackVNum, Type = BCardType.CardType.TeamArenaBuff, SubType = subType, FirstData = percent, SecondData = atLeast,
        };

        private void TheBarsShouldHoldHp_Mp_(int hp, int mp) =>
            Assert.AreEqual((hp, mp), (_session.Character.Hp, _session.Character.Mp));

        private void TheRestoreEffectShouldBeShownOncePerBar() =>
            Assert.AreEqual(2, _session.Character.MapInstance.LastPackets.OfType<EffectPacket>().Count(e => e.Id == 203));

        private void TheCharacterIsAtFullHealth()
        {
            _session.Character.Hp = _session.Character.MaxHp;
            _session.Character.Mp = _session.Character.MaxMp;
        }

        private async Task EatingIt()
        {
            _session.LastPackets.Clear();
            _session.Character.MapInstance.LastPackets.Clear();
            await _handler.HandleRoutedAsync(ItemUse.By(_session, _snack, mode: 1));
        }

        private void ItemCountShouldBe_(int expected) =>
            Assert.AreEqual(expected, _session.Character.Inventory.CountItem(SnackVNum));

        private void TheEatEffectShouldBeShown() =>
            Assert.IsTrue(_session.Character.MapInstance.LastPackets.OfType<EffectPacket>().Any(e => e.Id == 6000));

        private void TheSnackScheduleShouldNextHeal_(int perTick) =>
            Assert.AreEqual((perTick, perTick), _session.Character.Digestion.Snack.Tick());

        private void TheSickMessageShouldBeSaid_(bool said)
        {
            var say = _session.LastPackets.OfType<SayiPacket>().SingleOrDefault();
            if (!said)
            {
                Assert.IsNull(say);
                return;
            }

            Assert.IsNotNull(say);
            Assert.AreEqual(Game18NConstString.FeelingSick, say.Message);
            Assert.AreEqual(SayColorType.BubbleOnly, say.Type);
            Assert.AreEqual(_session.Character.CharacterId, say.VisualId);
        }
    }
}
