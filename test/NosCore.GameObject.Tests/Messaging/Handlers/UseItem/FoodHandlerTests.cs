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
using NosCore.GameObject.Services.DigestionService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Specialists;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class FoodHandlerTests
    {
        private TestWorld World;
        private const short FoodVNum = 2017;
        private ClientSession _session;
        private Mock<ICardCatalog> _cards;
        private FoodHandler _handler;
        private InventoryItemInstance _food;
        private Mock<IEquipmentStatsService> _equipment;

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
            _equipment = World.Freeze<Mock<IEquipmentStatsService>>();
            _equipment.Setup(g => g.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            World.UseReal<IRecoveryBonusService, RecoveryBonusService>();
            _handler = World.Create<FoodHandler>();
        }

        [TestMethod]
        public async Task FoodWhileStandingSitsYouDown()
        {
            await new Spec("Food used while standing sits the character down, plays the eat effect and is used up")
                .Given(A_Restoring_Hp_Mp, ItemType.Food, 700, 700)
                .And(TheCharacterIsStanding)
                .WhenAsync(EatingIt)
                .Then(TheCharacterShouldBeSitting)
                .And(ItemCountShouldBe_, 0)
                .And(TheEatEffectShouldBeShown)
                .And(TheFoodScheduleShouldNextHeal_, 140)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FoodWhileSittingKeepsYouSitting()
        {
            await new Spec("Eating while already resting does not toggle the character back up")
                .Given(A_Restoring_Hp_Mp, ItemType.Food, 700, 700)
                .And(TheCharacterIsSitting)
                .WhenAsync(EatingIt)
                .Then(TheCharacterShouldBeSitting)
                .And(ItemCountShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FoodRightAfterAttackingIsRefused()
        {
            await new Spec("Just after an attack the character can't sit, so the meal stays in the bag")
                .Given(A_Restoring_Hp_Mp, ItemType.Food, 700, 700)
                .And(TheCharacterIsStanding)
                .And(TheCharacterAttacked_SecondAgo, 1)
                .WhenAsync(EatingIt)
                .Then(TheCharacterShouldBeStanding)
                .And(ItemCountShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FoodWhileSittingOnceTheAttackLockIsOver()
        {
            await new Spec("Once the sit lock after an attack is over, food sits the character down again")
                .Given(A_Restoring_Hp_Mp, ItemType.Food, 700, 700)
                .And(TheCharacterIsStanding)
                .And(TheCharacterAttacked_SecondAgo, 3)
                .WhenAsync(EatingIt)
                .Then(TheCharacterShouldBeSitting)
                .And(ItemCountShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow((short)2290, 400, 80)]
        [DataRow((short)2309, 1000, 200)]
        [DataRow((short)2291, 1500, 300)]
        public async Task FruitMealsRestoreBasicSpecialistPointsInFiveTicks(short vnum, int points, int perTick)
        {
            FruitMeals(vnum, points, 1);
            TheCharacterIsSitting();
            _session.Character.SpPoint = 1000;
            _session.Character.SpAdditionPoint = 5000;
            TheLastTickWas_SecondsAgo(0);
            var digestion = World.Create<DigestionService>();

            await EatingIt();

            Assert.AreEqual(0, _session.Character.Inventory.CountItem(vnum));
            TheEatEffectShouldBeShown();
            Assert.AreEqual(1000, _session.Character.SpPoint);
            Assert.IsFalse(_session.LastPackets.OfType<SpPacket>().Any());
            for (var tick = 1; tick <= 5; tick++)
            {
                World.Clock.AdvanceSeconds(2);
                await digestion.TickPlayerAsync(_session.Character);
                var packets = _session.LastPackets.OfType<SpPacket>().ToList();
                Assert.AreEqual(tick, packets.Count);
                PacketAssert.AreEqual(new SpPacket
                {
                    SpPoint = 1000 + tick * perTick, MaxSpPoint = 10_000,
                    AdditionalPoint = 5000, MaxAdditionalPoint = 1_000_000,
                }, packets[^1]);
            }

            Assert.IsTrue(_session.Character.Digestion.Food.IsEmpty);
            Assert.AreEqual((1000, 1000), (_session.Character.Hp, _session.Character.Mp));
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(400)]
        public async Task AMealAlreadyGoneFromTheBagGivesNothing(int points)
        {
            if (points > 0)
            {
                FruitMeals(2290, points, 1);
            }
            else
            {
                A_Restoring_Hp_Mp(ItemType.Food, 700, 700);
            }

            TheCharacterIsSitting();
            _session.Character.Inventory.DeleteById(_food.ItemInstanceId);

            await EatingIt();

            Assert.IsTrue(_session.Character.Digestion.Food.IsEmpty);
            Assert.IsFalse(_session.Character.MapInstance.LastPackets.OfType<EffectPacket>().Any(e => e.Id == 6000));
        }

        [TestMethod]
        public async Task FruitMealsShareSixThousandPointsAndLeaveTheNextMealInTheBag()
        {
            TheCharacterIsSitting();
            TheLastTickWas_SecondsAgo(0);
            _session.Character.SpPoint = 2900;
            var digestion = World.Create<DigestionService>();

            async Task Tick(int expected)
            {
                World.Clock.AdvanceSeconds(2);
                await digestion.TickPlayerAsync(_session.Character);
                Assert.AreEqual(expected, _session.Character.SpPoint);
            }

            FruitMeals(2291, 1500, 7);
            await EatMeals(2);
            await Tick(3500);
            await EatMeals(3);
            await Tick(4700);
            await EatMeals(1);
            await EatingIt();
            TheFullMessageShouldBeSaid();
            Assert.AreEqual(1, _session.Character.Inventory.CountItem(2291));
            Assert.IsFalse(_session.Character.MapInstance.LastPackets.OfType<EffectPacket>().Any(e => e.Id == 6000));
            await Tick(5900);
            await EatMeals(1);

            FruitMeals(2290, 400, 4);
            await EatingIt();
            TheFullMessageShouldBeSaid();
            Assert.AreEqual(4, _session.Character.Inventory.CountItem(2290));
            await Tick(7100);
            await EatMeals(3);
            await EatingIt();
            TheFullMessageShouldBeSaid();
            await Tick(8300);
            await EatMeals(1);
            await Tick(9340);
            await Tick(10_000);
        }

        private void FruitMeals(short vnum, int points, short amount)
        {
            var item = new Item { VNum = vnum, Type = NoscorePocketType.Etc, ItemType = ItemType.Food, EffectValue = points };
            _food = _session.Character.Hold(new ItemInstance(item) { Amount = amount }, NoscorePocketType.Etc, 0);
        }

        private async Task EatMeals(int count)
        {
            for (var i = 0; i < count; i++)
            {
                await EatingIt();
                NoFullMessageShouldBeSaid();
                TheEatEffectShouldBeShown();
            }
        }

        [TestMethod]
        public async Task TheFifthFoodSaysYouAreFullButIsStillEaten()
        {
            await new Spec("With four 700-HP foods digesting, a fifth goes past the cap: I'm full, but it is eaten")
                .Given(A_Restoring_Hp_Mp, ItemType.Food, 700, 700)
                .And(TheCharacterIsSitting)
                .And(_FoodsOf_PerTickAreDigesting, 4, 140)
                .WhenAsync(EatingIt)
                .Then(ItemCountShouldBe_, 0)
                .And(TheFullMessageShouldBeSaid)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALoneBigFoodIsNotFull()
        {
            await new Spec("With nothing digesting, a single 5000-HP food is eaten without the full message")
                .Given(A_Restoring_Hp_Mp, ItemType.Food, 5000, 2000)
                .And(TheCharacterIsSitting)
                .WhenAsync(EatingIt)
                .Then(ItemCountShouldBe_, 0)
                .And(NoFullMessageShouldBeSaid)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnArmourShellMakesFoodHealMore()
        {
            await new Spec("An armour shell that makes food heal 20% more raises each tick by 20%")
                .Given(A_Restoring_Hp_Mp, ItemType.Food, 700, 700)
                .And(TheWornArmourMakesFoodHeal_PercentMore, 20)
                .WhenAsync(EatingIt)
                .Then(TheFoodScheduleShouldNextHeal_, 168)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EatingWhileDigestingKeepsTheTickRhythm()
        {
            await new Spec("A second meal does not push back the next tick of the first")
                .Given(A_Restoring_Hp_Mp, ItemType.Food, 700, 700)
                .And(TheCharacterIsSitting)
                .And(_FoodsOf_PerTickAreDigesting, 1, 140)
                .And(TheLastTickWas_SecondsAgo, 1)
                .WhenAsync(EatingIt)
                .Then(TheLastTickShouldStillBe_SecondsAgo, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FoodWithABuffIsLeftToItsOwnHandler()
        {
            await new Spec("Items declaring buff cards are not flat food")
                .Given(A_Restoring_Hp_Mp, ItemType.Food, 700, 700)
                .And(TheItemDeclaresABuff)
                .WhenAsync(EatingIt)
                .Then(ItemCountShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FoodAtFullHealthIsStillEaten()
        {
            await new Spec("Food is used up even when nothing is missing")
                .Given(A_Restoring_Hp_Mp, ItemType.Food, 700, 700)
                .And(TheCharacterIsAtFullHealth)
                .WhenAsync(EatingIt)
                .Then(ItemCountShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASnackIsNotFood()
        {
            await new Spec("Snacks have their own handler")
                .Given(A_Restoring_Hp_Mp, ItemType.Snack, 250, 250)
                .WhenAsync(EatingIt)
                .Then(ItemCountShouldBe_, 1)
                .ExecuteAsync();
        }

        private void A_Restoring_Hp_Mp(ItemType itemType, int hp, int mp)
        {
            var item = new Item
            {
                VNum = FoodVNum,
                Type = NoscorePocketType.Main,
                ItemType = itemType,
                Hp = (short)hp,
                Mp = (short)mp,
            };
            var instance = new ItemInstance(item) { Amount = 1 };
            _food = _session.Character.Hold(instance, NoscorePocketType.Main, 0);
        }

        private void _FoodsOf_PerTickAreDigesting(int count, int perTick)
        {
            for (var i = 0; i < count; i++)
            {
                _session.Character.Digestion.Food.Add(perTick, perTick);
            }
        }

        private void TheWornArmourMakesFoodHeal_PercentMore(int percent) =>
            _equipment.Setup(g => g.Resolve(It.IsAny<IAliveEntity>()))
                .Returns(EquipmentStats.None with { FoodRecoveryPercent = percent });

        private void TheCharacterIsStanding() => _session.Character.IsSitting = false;

        private void TheCharacterIsSitting() => _session.Character.IsSitting = true;

        private void TheCharacterShouldBeSitting() => Assert.IsTrue(_session.Character.IsSitting);

        private void TheCharacterShouldBeStanding() => Assert.IsFalse(_session.Character.IsSitting);

        private void TheCharacterAttacked_SecondAgo(int seconds) =>
            _session.Character.LastAttack = World.Clock.GetCurrentInstant() - NodaTime.Duration.FromSeconds(seconds);

        private void TheVehicleRefusalShouldBeShown() =>
            Assert.IsTrue(_session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.CantUseInVehicle));

        private void TheItemDeclaresABuff() =>
            _cards.Setup(c => c.GetItemBCards(FoodVNum)).Returns(new List<BCardDto> { new() { ItemVNum = FoodVNum } });

        private void TheCharacterIsAtFullHealth()
        {
            _session.Character.Hp = _session.Character.MaxHp;
            _session.Character.Mp = _session.Character.MaxMp;
        }

        private async Task EatingIt()
        {
            _session.LastPackets.Clear();
            _session.Character.MapInstance.LastPackets.Clear();
            await _handler.HandleRoutedAsync(ItemUse.By(_session, _food, mode: 1));
        }

        private void ItemCountShouldBe_(int expected) =>
            Assert.AreEqual(expected, _session.Character.Inventory.CountItem(FoodVNum));

        private void TheEatEffectShouldBeShown() =>
            Assert.IsTrue(_session.Character.MapInstance.LastPackets.OfType<EffectPacket>().Any(e => e.Id == 6000));

        private void TheFoodScheduleShouldNextHeal_(int perTick) =>
            Assert.AreEqual((perTick, perTick, 0), _session.Character.Digestion.Food.Tick());

        private void NoFullMessageShouldBeSaid() =>
            Assert.IsFalse(_session.LastPackets.OfType<SayiPacket>().Any(p => p.Message == Game18NConstString.IAmFull));

        private void TheLastTickWas_SecondsAgo(int seconds) =>
            _session.Character.Digestion.LastTick =
                World.Clock.GetCurrentInstant() - NodaTime.Duration.FromSeconds(seconds);

        private void TheLastTickShouldStillBe_SecondsAgo(int seconds) =>
            Assert.AreEqual(World.Clock.GetCurrentInstant() - NodaTime.Duration.FromSeconds(seconds),
                _session.Character.Digestion.LastTick);

        private void TheFullMessageShouldBeSaid()
        {
            var say = _session.LastPackets.OfType<SayiPacket>().SingleOrDefault();
            Assert.IsNotNull(say);
            Assert.AreEqual(Game18NConstString.IAmFull, say.Message);
            Assert.AreEqual(SayColorType.BubbleOnly, say.Type);
            Assert.AreEqual(_session.Character.CharacterId, say.VisualId);
        }
    }
}
