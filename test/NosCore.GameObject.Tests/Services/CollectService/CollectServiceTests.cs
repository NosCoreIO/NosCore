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
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Guri;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.CollectService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using ClientGuriPacket = NosCore.Packets.ClientPackets.UI.GuriPacket;

namespace NosCore.GameObject.Tests.Services.CollectService
{
    [TestClass]
    public class CollectServiceTests
    {
        private TestWorld World;
        private const int MapNpcId = 100;
        private const short ObjectVNum = 2004;
        private const short ItemVNum = 1012;
        private ClientSession _session;
        private Mock<IQuestService> _quests;
        private Mock<IRandomProvider> _random;
        private Mock<IGameEventDispatcher> _gameEvents;
        private GameObject.Services.CollectService.CollectService _service;
        private bool _started;
        private readonly DropDto _drop = new() { VNum = ItemVNum, Amount = 1, MonsterVNum = ObjectVNum, DropChance = 100000 };
        private readonly List<DropDto> _drops = [];

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _drops.Add(_drop);
            var catalog = new Mock<INpcCombatCatalog>();
            catalog.Setup(c => c.GetDrops(ObjectVNum)).Returns(_drops);
            catalog.Setup(c => c.GetDrops(It.Is<short>(v => v != ObjectVNum))).Returns(new List<DropDto>());
            _service = new GameObject.Services.CollectService.CollectService(World.InventoryService, catalog.Object,
                World.GenerateItemProvider(), World.Clock, (_quests = new Mock<IQuestService>()).Object,
                (_random = new Mock<IRandomProvider>()).Object, World.Create<ItemDeliveryService>(),
                (_gameEvents = new Mock<IGameEventDispatcher>()).Object);
        }

        [TestMethod]
        public async Task OpeningACollectableObjectStartsTheBar()
        {
            await new Spec("Opening a collectable map object that takes four seconds to harvest starts a four second bar that sends guri 400 back")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .WhenAsync(OpeningTheObject)
                .Then(TheCollectBarShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheBarLastsTheObjectsHarvestTime()
        {
            await new Spec("A well that takes twelve seconds to draw from shows a twelve second bar")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .And(TheObjectTakes_SecondsToHarvest, 12)
                .WhenAsync(OpeningTheObject)
                .Then(TheCollectBarShouldLast_Milliseconds, 12000)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CollectingBeforeALongerHarvestTimeEndsGivesNothing()
        {
            await new Spec("Five seconds into a twelve second harvest the object gives nothing yet")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .And(TheObjectTakes_SecondsToHarvest, 12)
                .AndAsync(OpeningTheObject)
                .And(SecondsPass_, 5)
                .WhenAsync(SendingTheCollectGuri)
                .Then(ThePlayerShouldHave_OfTheItem, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnObjectThatNeedsAnItemRefusesWithoutIt()
        {
            await new Spec("A well that needs an empty bottle names the bottle and starts no bar when the player has none")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .And(TheObjectNeeds_, BottleVNum)
                .WhenAsync(OpeningTheObject)
                .Then(NoBarShouldBeSent)
                .And(TheMissingItemShouldBeNamed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHarvestThatComesByPostUsesUpTheNeededItemToo()
        {
            await new Spec("The harvest of a player who is just leaving comes by post, and costs its bottle")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .And(TheObjectNeeds_, BottleVNum)
                .And(ThePlayerHas_Bottles, 2)
                .AndAsync(OpeningTheObject)
                .And(SecondsPass_, 5)
                .And(ThePlayerIsLeaving)
                .WhenAsync(SendingTheCollectGuri)
                .Then(ThePlayerShouldHave_Bottles, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHarvestUsesUpOneOfTheNeededItem()
        {
            await new Spec("Drawing water with two empty bottles gives the water and leaves one bottle")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .And(TheObjectNeeds_, BottleVNum)
                .And(ThePlayerHas_Bottles, 2)
                .AndAsync(OpeningTheObject)
                .And(SecondsPass_, 5)
                .WhenAsync(SendingTheCollectGuri)
                .Then(ThePlayerShouldHave_OfTheItem, 1)
                .And(ThePlayerShouldHave_Bottles, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedHarvestKeepsTheNeededItem()
        {
            await new Spec("A failed attempt at a well keeps the bottle")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .And(TheObjectNeeds_, BottleVNum)
                .And(ThePlayerHas_Bottles, 1)
                .And(TheHarvestFails)
                .AndAsync(OpeningTheObject)
                .And(SecondsPass_, 5)
                .WhenAsync(SendingTheCollectGuri)
                .Then(ThePlayerShouldHave_OfTheItem, 0)
                .And(ThePlayerShouldHave_Bottles, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnObjectHarvestedToItsLimitSaysWhenToTryAgain()
        {
            await new Spec("An object that gives two harvests in thirty seconds refuses a third and names the seconds left since the first")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .And(TheObjectGives_HarvestsIn_Seconds, 2, 30)
                .AndAsync(HarvestingTheObject)
                .AndAsync(HarvestingTheObject)
                .WhenAsync(HarvestingTheObject)
                .Then(ThePlayerShouldHave_OfTheItem, 2)
                .And(ThePlayerShouldBeToldToRetryIn_Seconds, 20)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnObjectGivesAgainOnceItsPeriodIsOver()
        {
            await new Spec("Thirty seconds after its first harvest, an object that was harvested to its limit gives again")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .And(TheObjectGives_HarvestsIn_Seconds, 2, 30)
                .AndAsync(HarvestingTheObject)
                .AndAsync(HarvestingTheObject)
                .And(SecondsPass_, 20)
                .WhenAsync(HarvestingTheObject)
                .Then(ThePlayerShouldHave_OfTheItem, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedHarvestDoesNotCountTowardsTheLimit()
        {
            await new Spec("A failed attempt leaves an object that gives one harvest in thirty seconds free to give it")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .And(TheObjectGives_HarvestsIn_Seconds, 1, 30)
                .And(TheHarvestFails)
                .AndAsync(HarvestingTheObject)
                .And(TheRollIs_, 0)
                .WhenAsync(HarvestingTheObject)
                .Then(ThePlayerShouldHave_OfTheItem, 1)
                .ExecuteAsync();
        }

        private void TheObjectGives_HarvestsIn_Seconds(int harvests, int seconds)
        {
            _object.PetInfoVal1 = harvests;
            _object.PetInfoVal2 = seconds;
        }

        private async Task HarvestingTheObject()
        {
            await OpeningTheObject();
            SecondsPass_(5);
            await SendingTheCollectGuri();
        }

        private void ThePlayerShouldBeToldToRetryIn_Seconds(int seconds) =>
            PacketAssert.AreEqual(I18NPackets.Msgi(MessageType.Default, Game18NConstString.DoesNotWorkRetryInSeconds, 4, seconds),
                _session.LastPackets.OfType<MsgiPacket>().Single());

        private const short BottleVNum = 1013;

        private void TheObjectNeeds_(short vnum)
        {
            _object.VNumRequired = vnum;
            _object.AmountRequired = 1;
        }

        private void ThePlayerHas_Bottles(int amount) =>
            World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(
                World.GenerateItemProvider().Create(BottleVNum, (short)amount), _session.Character.CharacterId));

        private void ThePlayerIsLeaving() => _session.Character.IsDisconnecting = true;

        private void ThePlayerShouldHave_Bottles(int amount) =>
            Assert.AreEqual(amount, _session.Character.Inventory.CountItem(BottleVNum));

        private void TheHarvestFails()
        {
            _drop.DropChance = 1;
            _random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns(50);
        }

        private void TheMissingItemShouldBeNamed()
        {
            var message = _session.LastPackets.OfType<MsgiPacket>().Single(p => p.Message == Game18NConstString.FollowingItemRequired);
            Assert.AreEqual(BottleVNum, Convert.ToInt32(message.Game18NArguments[0]));
        }

        [TestMethod]
        public async Task OpeningAnOrdinaryNpcStartsNoBar()
        {
            await new Spec("Opening an NPC that is not collectable starts no bar")
                .Given(AMapObjectWhoseCollectFlagIs_, false)
                .WhenAsync(OpeningTheObject)
                .Then(NoBarShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FinishingTheBarGivesTheItemAndLeavesTheObject()
        {
            await new Spec("Once the bar has run the object's item is given and the object stays on the map")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .AndAsync(OpeningTheObject)
                .And(SecondsPass_, 5)
                .WhenAsync(SendingTheCollectGuri)
                .Then(ThePlayerShouldHave_OfTheItem, 1)
                .And(TheObjectShouldStillStand)
                .And(TheReceivedItemShouldBeAnnouncedInTheMiddleOfTheScreen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CollectingOntoAStackReportsTheAmountReceived()
        {
            await new Spec("Collecting an item the player already holds reports the one received, not what is left after stacking")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .And(ThePlayerAlreadyHasOneOfTheItem)
                .AndAsync(OpeningTheObject)
                .And(SecondsPass_, 5)
                .WhenAsync(SendingTheCollectGuri)
                .Then(ThePlayerShouldHave_OfTheItem, 2)
                .And(TheReceivedMessageShouldSay_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACollectThatOverflowsAStackShowsEverySlotItTouched()
        {
            await new Spec("What a collect adds beyond a full stack is shown in the slot it starts")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .And(TheObjectGives_OfTheItem, 5)
                .And(ThePlayerAlreadyHas_OfTheItem, 997)
                .AndAsync(OpeningTheObject)
                .And(SecondsPass_, 5)
                .WhenAsync(SendingTheCollectGuri)
                .Then(ThePlayerShouldHave_OfTheItem, 1002)
                .And(TheBagShouldBeShownWithStacksOf_, new[] { 999, 3 })
                .ExecuteAsync();
        }

        private void TheObjectGives_OfTheItem(int amount) => _drop.Amount = amount;

        private void ThePlayerAlreadyHas_OfTheItem(int amount) =>
            World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(
                World.GenerateItemProvider().Create(ItemVNum, (short)amount), _session.Character.CharacterId));

        private void TheBagShouldBeShownWithStacksOf_(int[] amounts) =>
            CollectionAssert.AreEqual(amounts, _session.LastPackets.OfType<IvnPacket>()
                .SelectMany(p => p.IvnSubPackets.NotNull()).Select(slot => (int)slot.RareAmount).OrderByDescending(a => a).ToArray());

        [TestMethod]
        public async Task ACollectBeforeTheBarEndsIsIgnored()
        {
            await new Spec("A guri 400 sent two seconds into the bar gives nothing")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .AndAsync(OpeningTheObject)
                .And(SecondsPass_, 2)
                .WhenAsync(SendingTheCollectGuri)
                .Then(ThePlayerShouldHave_OfTheItem, 0)
                .And(TheObjectShouldStillStand)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACollectWithoutABarIsIgnored()
        {
            await new Spec("A guri 400 the server never started a bar for gives nothing")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .WhenAsync(SendingTheCollectGuri)
                .Then(ThePlayerShouldHave_OfTheItem, 0)
                .And(TheObjectShouldStillStand)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACollectedObjectCanBeCollectedAgain()
        {
            await new Spec("Opening an object that was just collected starts a new bar")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .AndAsync(OpeningTheObject)
                .And(SecondsPass_, 5)
                .AndAsync(SendingTheCollectGuri)
                .WhenAsync(OpeningTheObject)
                .Then(TheCollectBarShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHarvestCanFail()
        {
            await new Spec("A harvest of map object 941 (80 000 chance) that misses its drop chance "
                    + "says the attempt failed, gives nothing and leaves the object standing")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .And(TheObjectGivesItsItemAtAChanceOf_, 80000)
                .And(TheRollIs_, 80000)
                .AndAsync(OpeningTheObject)
                .And(SecondsPass_, 5)
                .WhenAsync(SendingTheCollectGuri)
                .Then(TheAttemptShouldBeSaidToHaveFailed)
                .And(ThePlayerShouldHave_OfTheItem, 0)
                .And(TheObjectShouldStillStand)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHarvestWithinItsChanceSucceeds()
        {
            await new Spec("A roll under the drop chance harvests the item")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .And(TheObjectGivesItsItemAtAChanceOf_, 80000)
                .And(TheRollIs_, 79999)
                .AndAsync(OpeningTheObject)
                .And(SecondsPass_, 5)
                .WhenAsync(SendingTheCollectGuri)
                .Then(ThePlayerShouldHave_OfTheItem, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemAQuestHarvestsStaysOutOfTheBag()
        {
            await new Spec("What a quest is harvesting (quest 3315, item 1265) goes to the quest's "
                    + "count and not the bag")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .And(AQuestHarvestsTheItem)
                .AndAsync(OpeningTheObject)
                .And(SecondsPass_, 5)
                .WhenAsync(SendingTheCollectGuri)
                .Then(ThePlayerShouldHave_OfTheItem, 0)
                .And(TheQuestShouldCountTheItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHarvestThatReachesTheBagIsReportedAsReceived()
        {
            await new Spec("A harvested item that goes into the bag is reported as received, so a quest that only names the item counts it")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .WhenAsync(HarvestingTheObject)
                .Then(ThePlayerShouldHave_OfTheItem, 1)
                .And(TheItemShouldBeReportedAsReceived_Times, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHarvestThatComesByPostIsNotReportedAsReceived()
        {
            await new Spec("The harvest of a player who is just leaving comes by post and is not reported as received")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .AndAsync(OpeningTheObject)
                .And(SecondsPass_, 5)
                .And(ThePlayerIsLeaving)
                .WhenAsync(SendingTheCollectGuri)
                .Then(TheItemShouldBeReportedAsReceived_Times, 0)
                .ExecuteAsync();
        }

        private void TheItemShouldBeReportedAsReceived_Times(int times) =>
            _gameEvents.Verify(e => e.RaiseAsync(It.Is<ItemsReceivedEvent>(r => r.VNum == ItemVNum && r.Amount == 1)), Times.Exactly(times));

        [TestMethod]
        public async Task EachItemOfAnObjectIsRolledOnItsOwn()
        {
            await new Spec("When only the second of two listed items comes out, the player gets that one and a quest for the first counts nothing")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .And(TheObjectGivesItsItemAtAChanceOf_, 30000)
                .And(TheObjectAlsoGives_, OtherItemVNum)
                .And(TheRollsAre_And_, 30000, 29999)
                .And(AQuestHarvestsTheItem)
                .AndAsync(OpeningTheObject)
                .And(SecondsPass_, 5)
                .WhenAsync(SendingTheCollectGuri)
                .Then(ThePlayerShouldHave_OfTheOtherItem, 1)
                .And(TheQuestShouldCountNothing)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OneHarvestCanGiveBothItems()
        {
            await new Spec("When both listed items come out, one counts for its quest and the other goes to the bag")
                .Given(AMapObjectWhoseCollectFlagIs_, true)
                .And(TheObjectAlsoGives_, OtherItemVNum)
                .And(AQuestHarvestsTheItem)
                .AndAsync(OpeningTheObject)
                .And(SecondsPass_, 5)
                .WhenAsync(SendingTheCollectGuri)
                .Then(ThePlayerShouldHave_OfTheOtherItem, 1)
                .And(TheQuestShouldCountTheItem)
                .ExecuteAsync();
        }

        private const short OtherItemVNum = 1013;

        private void TheObjectAlsoGives_(short vnum) =>
            _drops.Add(new DropDto { VNum = vnum, Amount = 1, MonsterVNum = ObjectVNum, DropChance = 30000 });

        private void TheRollsAre_And_(int first, int second) =>
            _random.SetupSequence(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns(first).Returns(second);

        private void ThePlayerShouldHave_OfTheOtherItem(int amount) =>
            Assert.AreEqual(amount, _session.Character.Inventory.CountItem(OtherItemVNum));

        private void TheQuestShouldCountTheItem() => CountsShouldBe(Times.Once());

        private void TheQuestShouldCountNothing() => CountsShouldBe(Times.Never());

        private void CountsShouldBe(Times times) =>
            _quests.Verify(q => q.CountQuestItemAsync(It.IsAny<GameObject.Ecs.PlayerComponentBundle>(), ItemVNum, 1,
                QuestItemSource.Harvest, ObjectVNum), times);

        private void TheObjectGivesItsItemAtAChanceOf_(int chance) => _drop.DropChance = chance;

        private void TheRollIs_(int roll) => _random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns(roll);

        private void AQuestHarvestsTheItem() =>
            _quests.Setup(q => q.CountQuestItemAsync(It.IsAny<GameObject.Ecs.PlayerComponentBundle>(), ItemVNum, 1,
                QuestItemSource.Harvest, ObjectVNum)).ReturnsAsync(true);

        private void TheAttemptShouldBeSaidToHaveFailed() =>
            Assert.AreEqual(Game18NConstString.AttemptFailed, _session.LastPackets.OfType<MsgiPacket>().Single().Message);

        private void AMapObjectWhoseCollectFlagIs_(bool canCollect)
        {
            _object = new NpcMonsterDto { NpcMonsterVNum = ObjectVNum, CanCollect = canCollect, RespawnTime = 300, PetInfoVal4 = 4 };
            _session.Character.MapInstance.LoadNpcs(
                new List<MapNpcDto>
                {
                    new() { MapNpcId = MapNpcId, MapId = _session.Character.MapInstance.Map.MapId, MapX = 1, MapY = 1, VNum = ObjectVNum }
                },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { _object }));
        }

        private NpcMonsterDto _object = new();

        private void TheObjectTakes_SecondsToHarvest(int seconds) => _object.PetInfoVal4 = seconds;

        private async Task OpeningTheObject()
        {
            _session.LastPackets.Clear();
            _started = await _service.StartAsync(_session.Character, _session.Character.MapInstance.GetNpcById(MapNpcId).NotNull());
        }

        private Task SendingTheCollectGuri() =>
            new CollectItemHandler(_service).HandleRoutedAsync(new GuriPacketReceivedEvent(_session,
                new ClientGuriPacket { Type = GuriPacketType.CollectItem, Argument = MapNpcId }));

        private void SecondsPass_(int seconds) => World.Clock.AdvanceSeconds(seconds);

        private void TheCollectBarShouldLast_Milliseconds(int milliseconds) =>
            Assert.AreEqual(milliseconds, _session.LastPackets.OfType<DelayPacket>().Single().Delay);

        private void TheCollectBarShouldBeSent()
        {
            var delay = _session.LastPackets.OfType<DelayPacket>().Single();
            Assert.AreEqual(4000, delay.Delay);
            Assert.AreEqual(DelayPacketType.InUse, delay.Type);
            var guri = ((ClientGuriPacket)delay.Packet.NotNull()).NotNull();
            Assert.AreEqual(GuriPacketType.CollectItem, guri.Type);
            Assert.AreEqual(MapNpcId, guri.Argument);
        }

        private void NoBarShouldBeSent()
        {
            Assert.IsFalse(_session.LastPackets.OfType<DelayPacket>().Any());
        }

        private void ThePlayerAlreadyHasOneOfTheItem() =>
            World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(
                World.GenerateItemProvider().Create(ItemVNum, 1), _session.Character.CharacterId));

        private void TheReceivedMessageShouldSay_(int amount)
        {
            var message = _session.LastPackets.OfType<SayiPacket>().Single(p => p.Message == Game18NConstString.ReceivedThisItem);
            Assert.AreEqual(amount, Convert.ToInt32(message.Game18NArguments[1]));
        }

        private void ThePlayerShouldHave_OfTheItem(int amount)
        {
            Assert.AreEqual(amount, _session.Character.Inventory.CountItem(ItemVNum));
        }

        private void TheReceivedItemShouldBeAnnouncedInTheMiddleOfTheScreen()
        {
            var message = _session.LastPackets.OfType<MsgiPacket>().Single(p => p.Message == Game18NConstString.ReceivedThisItem);
            Assert.AreEqual(ItemVNum, Convert.ToInt32(message.Game18NArguments[0]));
        }

        private void TheObjectShouldStillStand()
        {
            Assert.IsTrue(_session.Character.MapInstance.GetNpcById(MapNpcId).NotNull().IsAlive);
        }

    }
}
