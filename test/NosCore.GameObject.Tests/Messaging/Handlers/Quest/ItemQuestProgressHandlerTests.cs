//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.GameObject.Ecs;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Quest;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.QuestService.Handlers;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Quest;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Quest
{
    [TestClass]
    public class ItemQuestProgressHandlerTests
    {
        private TestWorld World;
        private const short QuestItem = 1012;
        private const short OtherItem = 1013;
        private const short Npc = 300;
        private const short OtherNpc = 301;
        private const short Monster = 333;

        private ClientSession _session;
        private IItemGenerationService _itemProvider;
        private Mock<IQuestService> _questService;
        private ItemQuestProgressHandler _handler;
        private CharacterQuest _quest;
        private QuestObjectiveDto _objective;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.Quests = new ConcurrentDictionary<Guid, CharacterQuest>();
            _itemProvider = World.GenerateItemProvider();
            _questService = new Mock<IQuestService>();
            _handler = new ItemQuestProgressHandler(_questService.Object,
                new IQuestTypeHandler[]
                {
                    World.Create<GoToQuestHandler>(),
                    World.Create<CollectQuestHandler>(),
                    World.Create<SpecialCollectQuestHandler>(),
                    World.Create<CollectInRaidQuestHandler>(),
                    World.Create<CollectInTsQuestHandler>(),
                    World.Create<NeededQuestHandler>(),
                    World.Create<BringsQuestHandler>(),
                    World.Create<RequiredQuestHandler>(),
                    World.Create<ProductQuestHandler>(),
                    World.Create<UseQuestHandler>(),
                    World.Create<WearQuestHandler>()
                },
                NullLogger<ItemQuestProgressHandler>.Instance, TestLocalizers.Log);
        }

        [TestMethod]
        public async Task CollectingCountsTheCarriedItems()
        {
            await new Spec("Picking up part of a collect quest's items moves its counter without completing it")
                .Given(TheCharacterHasA_QuestFor_Of_, QuestType.Collect, 5, QuestItem)
                .And(TheCharacterCarries_Of_, 2, QuestItem)
                .WhenAsync(TheCharacterReceives_, QuestItem)
                .Then(TheObjectiveShouldRead_, 2)
                .And(TheProgressShouldBeSentToTheClient)
                .And(TheQuestShouldNotBeCompleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheQuestWindowCountsTowardsTheAmountColumn()
        {
            await new Spec("A collect quest's counter is out of the amount in its third column, not the item in its second")
                .Given(TheCharacterHasA_QuestFor_Of_, QuestType.Collect, 5, QuestItem)
                .And(TheCharacterCarries_Of_, 2, QuestItem)
                .WhenAsync(TheCharacterReceives_, QuestItem)
                .Then(TheQuestWindowShouldRead_Of_, 2, 5)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLastTimeSpaceItemCompletesATimeSpaceCollectQuest()
        {
            await new Spec("Carrying every item of a time-space collect quest completes it")
                .Given(TheCharacterHasA_QuestFor_Of_, QuestType.CollectInTs, 5, QuestItem)
                .And(TheCharacterCarries_Of_, 5, QuestItem)
                .WhenAsync(TheCharacterReceives_, QuestItem)
                .Then(TheObjectiveShouldRead_, 5)
                .And(TheQuestShouldBeCompleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARaidCollectQuestCountsEachItemPickedUp()
        {
            await new Spec("A raid collect quest counts each item as it is picked up, out of the amount in its third column")
                .Given(TheCharacterHasA_QuestFor_Of_, QuestType.CollectInRaid, 5, QuestItem)
                .WhenAsync(TheCharacterReceives_, QuestItem)
                .Then(TheQuestWindowShouldRead_Of_, 1, 5)
                .And(TheQuestShouldNotBeCompleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARaidItemPickedUpCallsOutTheCount()
        {
            await new Spec("Each raid collect item picked up is called out with the count it brings the objective to")
                .Given(TheCharacterHasA_QuestFor_Of_, QuestType.CollectInRaid, 5, QuestItem)
                .WhenAsync(TheCharacterReceives_, QuestItem)
                .Then(TheChatShouldSay_Collected_, QuestItem, "1/5")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARaidItemAPartyMemberPicksUpCounts()
        {
            await new Spec("A raid collect item a party member picks up counts towards the character's objective")
                .Given(TheCharacterHasA_QuestFor_Of_, QuestType.CollectInRaid, 50, QuestItem)
                .And(TheObjectiveAlreadyReads_, 28)
                .WhenAsync(APartyMemberPicksUp_, QuestItem)
                .Then(TheObjectiveShouldRead_, 29)
                .And(TheQuestWindowShouldRead_Of_, 29, 50)
                .And(TheChatShouldSay_Collected_, QuestItem, "29/50")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARaidItemAPartyMemberPicksUpLeavesAFullObjectiveAlone()
        {
            await new Spec("A party member's pickup does not push a full raid collect objective past its amount")
                .Given(TheCharacterHasA_QuestFor_Of_, QuestType.CollectInRaid, 5, QuestItem)
                .And(TheObjectiveAlreadyReads_, 5)
                .WhenAsync(APartyMemberPicksUp_, QuestItem)
                .Then(TheObjectiveShouldRead_, 5)
                .And(TheQuestShouldNotBeCompleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemAPartyMemberPicksUpDoesNotFillTheCharactersBag()
        {
            await new Spec("A collect quest counted from the bag ignores what a party member picks up")
                .Given(TheCharacterHasA_QuestFor_Of_, QuestType.Collect, 5, QuestItem)
                .WhenAsync(APartyMemberPicksUp_, QuestItem)
                .Then(TheObjectiveShouldRead_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLastRaidItemCompletesTheQuest()
        {
            await new Spec("Picking up the last item a raid collect quest asks for completes it")
                .Given(TheCharacterHasA_QuestFor_Of_, QuestType.CollectInRaid, 5, QuestItem)
                .And(TheObjectiveAlreadyReads_, 4)
                .WhenAsync(TheCharacterReceives_, QuestItem)
                .Then(TheObjectiveShouldRead_, 5)
                .And(TheQuestShouldBeCompleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMonsterColumnIsNotTheCollectedItem()
        {
            await new Spec("Receiving an item whose vnum matches a collect quest's monster column changes nothing")
                .Given(TheCharacterHasA_QuestFor_Of_, QuestType.Collect, 5, QuestItem)
                .WhenAsync(TheCharacterReceives_, Monster)
                .Then(TheObjectiveShouldRead_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CollectingTheLastItemCompletesTheQuestAndKeepsTheItems()
        {
            await new Spec("Carrying every item of a collect quest completes it and the items stay in the bag")
                .Given(TheCharacterHasA_QuestFor_Of_, QuestType.Collect, 5, QuestItem)
                .And(TheCharacterCarries_Of_, 5, QuestItem)
                .WhenAsync(TheCharacterReceives_, QuestItem)
                .Then(TheObjectiveShouldRead_, 5)
                .And(TheQuestShouldBeCompleted)
                .And(TheCharacterShouldStillCarry_Of_, 5, QuestItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AQuestThatFailsToCompleteIsCounted()
        {
            using var failures = new FailureCounter("game_event");
            _failures = failures;
            await new Spec("A quest whose completion throws is counted, and the item still arrives")
                .Given(TheCharacterHasA_QuestFor_Of_, QuestType.Collect, 5, QuestItem)
                .And(TheCharacterCarries_Of_, 5, QuestItem)
                .And(CompletingTheQuestFails)
                .WhenAsync(TheCharacterReceives_, QuestItem)
                .Then(TheFailureShouldBeCounted)
                .And(TheCharacterShouldStillCarry_Of_, 5, QuestItem)
                .ExecuteAsync();
        }

        private FailureCounter _failures;

        private void CompletingTheQuestFails() =>
            _questService.Setup(s => s.CompleteQuestAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<CharacterQuest>()))
                .ThrowsAsync(new InvalidOperationException());

        private void TheFailureShouldBeCounted() => Assert.IsTrue(_failures.Count >= 1);

        [TestMethod]
        public async Task CollectingAnotherItemIsIgnored()
        {
            await new Spec("Picking up an item a collect quest does not ask for changes nothing")
                .Given(TheCharacterHasA_QuestFor_Of_, QuestType.Collect, 5, QuestItem)
                .And(TheCharacterCarries_Of_, 5, OtherItem)
                .WhenAsync(TheCharacterReceives_, OtherItem)
                .Then(TheObjectiveShouldRead_, 0)
                .And(TheQuestShouldNotBeCompleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASpecialCollectQuestCountsTheCarriedItems()
        {
            await new Spec("A special collect quest names the item first and counts how many the bag holds")
                .Given(TheCharacterHasA_QuestFor_Of_, QuestType.SpecialCollect, 3, QuestItem)
                .And(TheCharacterCarries_Of_, 1, QuestItem)
                .WhenAsync(TheCharacterReceives_, QuestItem)
                .Then(TheQuestWindowShouldRead_Of_, 1, 3)
                .And(TheChatShouldSay_Collected_, QuestItem, "1/3")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLastSpecialCollectItemCompletesTheQuest()
        {
            await new Spec("Picking up the last item a special collect quest asks for completes it")
                .Given(TheCharacterHasA_QuestFor_Of_, QuestType.SpecialCollect, 1, QuestItem)
                .And(TheCharacterCarries_Of_, 1, QuestItem)
                .WhenAsync(TheCharacterReceives_, QuestItem)
                .Then(TheQuestShouldBeCompleted)
                .And(TheCharacterShouldStillCarry_Of_, 1, QuestItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ShowingTheNeededItemsToTheNpcCompletesTheQuest()
        {
            await new Spec("Talking to a needed quest's NPC while carrying its items completes it and takes nothing")
                .Given(TheCharacterHasA_QuestToBring_Of_To_, QuestType.Needed, 3, QuestItem, Npc)
                .And(TheCharacterCarries_Of_, 3, QuestItem)
                .WhenAsync(TheCharacterTalksTo_, Npc)
                .Then(TheQuestShouldBeCompleted)
                .And(TheCharacterShouldStillCarry_Of_, 3, QuestItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ShowingTooFewNeededItemsDoesNotComplete()
        {
            await new Spec("A needed quest stays open while fewer items than asked are carried")
                .Given(TheCharacterHasA_QuestToBring_Of_To_, QuestType.Needed, 3, QuestItem, Npc)
                .And(TheCharacterCarries_Of_, 2, QuestItem)
                .WhenAsync(TheCharacterTalksTo_, Npc)
                .Then(TheQuestShouldNotBeCompleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CarryingTheNeededItemsWithoutShowingThemDoesNotComplete()
        {
            await new Spec("Receiving a needed quest's items does not complete it before they are shown to the NPC")
                .Given(TheCharacterHasA_QuestToBring_Of_To_, QuestType.Needed, 3, QuestItem, Npc)
                .And(TheCharacterCarries_Of_, 3, QuestItem)
                .WhenAsync(TheCharacterReceives_, QuestItem)
                .Then(TheQuestShouldNotBeCompleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ShowingTheNeededItemsToAnotherNpcDoesNotComplete()
        {
            await new Spec("Talking to an NPC a needed quest does not name changes nothing")
                .Given(TheCharacterHasA_QuestToBring_Of_To_, QuestType.Needed, 3, QuestItem, Npc)
                .And(TheCharacterCarries_Of_, 3, QuestItem)
                .WhenAsync(TheCharacterTalksTo_, OtherNpc)
                .Then(TheQuestShouldNotBeCompleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BringingTheItemsToTheNpcHandsThemIn()
        {
            await new Spec("Talking to the NPC of a brings quest with the items takes them and completes it")
                .Given(TheCharacterHasA_QuestToBring_Of_To_, QuestType.Brings, 3, QuestItem, Npc)
                .And(TheCharacterCarries_Of_, 4, QuestItem)
                .WhenAsync(TheCharacterTalksTo_, Npc)
                .Then(TheObjectiveShouldRead_, 3)
                .And(TheQuestShouldBeCompleted)
                .And(TheCharacterShouldStillCarry_Of_, 1, QuestItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TalkingWithoutTheRequiredItemSaysNothingAboutTheNpc()
        {
            await new Spec("Talking to the NPC without the required item does not say it was talked to")
                .Given(TheCharacterHasA_QuestToBring_Of_To_, QuestType.Required, 1, QuestItem, Npc)
                .WhenAsync(TheCharacterTalksTo_, Npc)
                .Then(NothingShouldBeSaidAboutTheNpc)
                .And(TheQuestShouldNotBeCompleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CarryingTheItemsWithoutTalkingToTheNpcDoesNotCount()
        {
            await new Spec("Picking up a brings quest's items does not complete it before the hand-in")
                .Given(TheCharacterHasA_QuestToBring_Of_To_, QuestType.Brings, 3, QuestItem, Npc)
                .And(TheCharacterCarries_Of_, 3, QuestItem)
                .WhenAsync(TheCharacterReceives_, QuestItem)
                .Then(TheObjectiveShouldRead_, 0)
                .And(TheQuestShouldNotBeCompleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BringingTooFewItemsHandsInWhatIsCarried()
        {
            await new Spec("Talking to the NPC with fewer items than asked hands those in and keeps the quest open")
                .Given(TheCharacterHasA_QuestToBring_Of_To_, QuestType.Brings, 3, QuestItem, Npc)
                .And(TheCharacterCarries_Of_, 2, QuestItem)
                .WhenAsync(TheCharacterTalksTo_, Npc)
                .Then(TheObjectiveShouldRead_, 2)
                .And(TheProgressShouldBeSentToTheClient)
                .And(TheQuestShouldNotBeCompleted)
                .And(TheCharacterShouldStillCarry_Of_, 0, QuestItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASecondDeliveryCompletesTheQuest()
        {
            await new Spec("Bringing the rest of the items on a later talk completes the quest and takes only what was missing")
                .Given(TheCharacterHasA_QuestToBring_Of_To_, QuestType.Brings, 3, QuestItem, Npc)
                .And(TheObjectiveAlreadyReads_, 2)
                .And(TheCharacterCarries_Of_, 4, QuestItem)
                .WhenAsync(TheCharacterTalksTo_, Npc)
                .Then(TheObjectiveShouldRead_, 3)
                .And(TheQuestShouldBeCompleted)
                .And(TheCharacterShouldStillCarry_Of_, 3, QuestItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADeliveryCallsOutTheCount()
        {
            await new Spec("Each item handed in is called out with the count it brings the objective to")
                .Given(TheCharacterHasA_QuestToBring_Of_To_, QuestType.Brings, 4, QuestItem, Npc)
                .And(TheCharacterCarries_Of_, 1, QuestItem)
                .WhenAsync(TheCharacterTalksTo_, Npc)
                .Then(TheChatShouldSay_, Game18NConstString.Delivered, QuestItem, "1/4")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACollectItemCallsOutTheCount()
        {
            await new Spec("Each collect quest item received is called out with the count it brings the objective to")
                .Given(TheCharacterHasA_QuestFor_Of_, QuestType.Collect, 3, QuestItem)
                .And(TheCharacterCarries_Of_, 2, QuestItem)
                .WhenAsync(TheCharacterReceives_, QuestItem)
                .Then(TheChatShouldSay_, Game18NConstString.Collected, QuestItem, "2/3")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BringingTheItemsToAnotherNpcTakesNothing()
        {
            await new Spec("Talking to an NPC the quest does not name keeps the items and the quest open")
                .Given(TheCharacterHasA_QuestToBring_Of_To_, QuestType.Brings, 3, QuestItem, Npc)
                .And(TheCharacterCarries_Of_, 3, QuestItem)
                .WhenAsync(TheCharacterTalksTo_, OtherNpc)
                .Then(TheQuestShouldNotBeCompleted)
                .And(TheCharacterShouldStillCarry_Of_, 3, QuestItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BringingAnotherItemTakesNothing()
        {
            await new Spec("Talking to the NPC with only other items keeps them and the quest open")
                .Given(TheCharacterHasA_QuestToBring_Of_To_, QuestType.Brings, 3, QuestItem, Npc)
                .And(TheCharacterCarries_Of_, 3, OtherItem)
                .WhenAsync(TheCharacterTalksTo_, Npc)
                .Then(TheQuestShouldNotBeCompleted)
                .And(TheCharacterShouldStillCarry_Of_, 3, OtherItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task HandingInRequiredItemsCompletesTheQuest()
        {
            await new Spec("Talking to the NPC of a required quest with the items takes them and completes it")
                .Given(TheCharacterHasA_QuestToBring_Of_To_, QuestType.Required, 2, QuestItem, Npc)
                .And(TheCharacterCarries_Of_, 2, QuestItem)
                .WhenAsync(TheCharacterTalksTo_, Npc)
                .Then(TheQuestShouldBeCompleted)
                .And(TheCharacterShouldStillCarry_Of_, 0, QuestItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task HandingInARequiredItemSaysTheNpcWasTalkedTo()
        {
            await new Spec("Handing a required quest's item to its NPC says the NPC was talked to")
                .Given(TheCharacterHasA_QuestToBring_Of_To_, QuestType.Required, 1, QuestItem, Npc)
                .And(TheCharacterCarries_Of_, 1, QuestItem)
                .WhenAsync(TheCharacterTalksTo_, Npc)
                .Then(TheChatShouldSayNpc_WasTalkedTo, Npc)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TalkingToARequiredQuestsNpcWithoutTheItemSaysItIsShort()
        {
            await new Spec("Talking to a required quest's NPC without the item says the delivery is short")
                .Given(TheCharacterHasA_QuestToBring_Of_To_, QuestType.Required, 1, QuestItem, Npc)
                .WhenAsync(TheCharacterTalksTo_, Npc)
                .Then(TheQuestShouldNotBeCompleted)
                .And(TheChatShouldSayTheItemsAreShort)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TalkingToAnotherNpcDuringARequiredQuestSaysNothing()
        {
            await new Spec("Talking to an NPC a required quest does not name adds no chat line")
                .Given(TheCharacterHasA_QuestToBring_Of_To_, QuestType.Required, 1, QuestItem, Npc)
                .WhenAsync(TheCharacterTalksTo_, OtherNpc)
                .Then(NoChatLineShouldBeSent)
                .ExecuteAsync();
        }

        private void TheChatShouldSayNpc_WasTalkedTo(short npc) =>
            PacketAssert.AreEqual(_session.Character.GenerateSayi2(SayColorType.Red, Game18NConstString.TalkedTo, 6, npc),
                _session.LastPackets.OfType<Sayi2Packet>().Single());

        private void TheChatShouldSayTheItemsAreShort() =>
            PacketAssert.AreEqual(_session.Character.GenerateSayi(SayColorType.Red, Game18NConstString.InsufficientItemsToDelivery),
                _session.LastPackets.OfType<SayiPacket>().Single());

        private void NoChatLineShouldBeSent() =>
            Assert.IsFalse(_session.LastPackets.Any(p => p is SayiPacket or Sayi2Packet));

        [TestMethod]
        public async Task RequiredQuestIgnoresOtherItems()
        {
            await new Spec("Talking to the NPC of a required quest with other items takes nothing")
                .Given(TheCharacterHasA_QuestToBring_Of_To_, QuestType.Required, 2, QuestItem, Npc)
                .And(TheCharacterCarries_Of_, 2, OtherItem)
                .WhenAsync(TheCharacterTalksTo_, Npc)
                .Then(TheQuestShouldNotBeCompleted)
                .And(TheCharacterShouldStillCarry_Of_, 2, OtherItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ProducingAdvancesTheQuestByTheRecipeAmount()
        {
            await new Spec("Producing the item of a product quest adds the produced amount to its counter")
                .Given(TheCharacterHasA_QuestFor_Of_, QuestType.Product, 5, QuestItem)
                .WhenAsync(TheCharacterProduces_Of_, 2, QuestItem)
                .Then(TheObjectiveShouldRead_, 2)
                .And(TheProgressShouldBeSentToTheClient)
                .And(TheQuestShouldNotBeCompleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ProducingTheLastItemsCompletesTheQuest()
        {
            await new Spec("Producing enough of the item caps the counter and completes the product quest")
                .Given(TheCharacterHasA_QuestFor_Of_, QuestType.Product, 3, QuestItem)
                .AndAsync(TheCharacterProduces_Of_, 2, QuestItem)
                .WhenAsync(TheCharacterProduces_Of_, 2, QuestItem)
                .Then(TheObjectiveShouldRead_, 3)
                .And(TheQuestShouldBeCompleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PickingUpTheProductDoesNotCount()
        {
            await new Spec("Receiving the item of a product quest any other way leaves its counter alone")
                .Given(TheCharacterHasA_QuestFor_Of_, QuestType.Product, 3, QuestItem)
                .And(TheCharacterCarries_Of_, 3, QuestItem)
                .WhenAsync(TheCharacterReceives_, QuestItem)
                .Then(TheObjectiveShouldRead_, 0)
                .And(TheQuestShouldNotBeCompleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ProducingAnotherItemIsIgnored()
        {
            await new Spec("Producing an item a product quest does not ask for changes nothing")
                .Given(TheCharacterHasA_QuestFor_Of_, QuestType.Product, 3, QuestItem)
                .WhenAsync(TheCharacterProduces_Of_, 3, OtherItem)
                .Then(TheObjectiveShouldRead_, 0)
                .And(TheQuestShouldNotBeCompleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UsingTheItemOnTheNamedNpcCompletesTheQuest()
        {
            await new Spec("Using the item of a use quest on the NPC it names completes it")
                .Given(TheCharacterHasA_QuestToUse_On_, QuestItem, Npc)
                .And(TheCharacterCarries_Of_, 1, QuestItem)
                .WhenAsync(TheCharacterUses_On_, QuestItem, Npc)
                .Then(TheQuestShouldBeCompleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UsingTheItemWithNothingSelectedDoesNotComplete()
        {
            await new Spec("Using the item of a use quest on oneself leaves it open")
                .Given(TheCharacterHasA_QuestToUse_On_, QuestItem, Npc)
                .And(TheCharacterCarries_Of_, 1, QuestItem)
                .WhenAsync(TheCharacterUses_, QuestItem)
                .Then(TheQuestShouldNotBeCompleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UsingTheItemOnAnotherNpcDoesNotComplete()
        {
            await new Spec("Using the item of a use quest on an NPC it does not name leaves it open")
                .Given(TheCharacterHasA_QuestToUse_On_, QuestItem, Npc)
                .And(TheCharacterCarries_Of_, 1, QuestItem)
                .WhenAsync(TheCharacterUses_On_, QuestItem, OtherNpc)
                .Then(TheQuestShouldNotBeCompleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UsingAnotherItemIsIgnored()
        {
            await new Spec("Using an item a use quest does not name leaves it open")
                .Given(TheCharacterHasA_QuestToUse_On_, QuestItem, Npc)
                .And(TheCharacterCarries_Of_, 1, OtherItem)
                .WhenAsync(TheCharacterUses_On_, OtherItem, Npc)
                .Then(TheQuestShouldNotBeCompleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ShowingTheWornItemToTheNpcCompletesTheQuest()
        {
            await new Spec("Clicking a wear quest's NPC with the item on completes the quest, also when it was on before the quest came")
                .Given(TheCharacterWears_, QuestItem)
                .And(TheCharacterHasA_QuestToWear_For_, QuestItem, Npc)
                .WhenAsync(TheCharacterTalksTo_, Npc)
                .Then(TheQuestShouldBeCompleted)
                .And(TheChatShouldSayNpc_WasTalkedTo, Npc)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CarryingTheItemOfAWearQuestIsNotEnough()
        {
            await new Spec("Clicking a wear quest's NPC with the item in the bag leaves the quest open")
                .Given(TheCharacterCarries_Of_, 1, QuestItem)
                .And(TheCharacterHasA_QuestToWear_For_, QuestItem, Npc)
                .WhenAsync(TheCharacterTalksTo_, Npc)
                .Then(TheQuestShouldNotBeCompleted)
                .And(NothingShouldBeSaidAboutTheNpc)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ShowingTheWornItemToAnotherNpcIsIgnored()
        {
            await new Spec("Another NPC does not complete a wear quest")
                .Given(TheCharacterWears_, QuestItem)
                .And(TheCharacterHasA_QuestToWear_For_, QuestItem, Npc)
                .WhenAsync(TheCharacterTalksTo_, OtherNpc)
                .Then(TheQuestShouldNotBeCompleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OtherQuestTypesAreLeftAlone()
        {
            await new Spec("Item events do not touch quests of other types")
                .Given(TheCharacterHasA_QuestFor_Of_, QuestType.GoTo, 0, QuestItem)
                .And(TheCharacterCarries_Of_, 1, QuestItem)
                .WhenAsync(TheCharacterUses_, QuestItem)
                .Then(TheQuestShouldNotBeCompleted)
                .ExecuteAsync();
        }

        private void TheCharacterHasA_QuestFor_Of_(QuestType type, int amount, short vNum) =>
            GiveQuest(type, type switch
            {
                QuestType.Collect or QuestType.CollectInRaid => Objective(Monster, vNum, amount),
                QuestType.CollectInTs => Objective(3, vNum, amount),
                _ => Objective(vNum, amount == 0 ? null : amount, null)
            });

        private void TheCharacterHasA_QuestToWear_For_(short vNum, short npc) =>
            GiveQuest(QuestType.Wear, Objective(npc, vNum, null));

        private void TheCharacterHasA_QuestToUse_On_(short vNum, short npc) =>
            GiveQuest(QuestType.Use, Objective(vNum, npc, null));

        private void TheCharacterHasA_QuestToBring_Of_To_(QuestType type, int amount, short vNum, short npc) =>
            GiveQuest(type, type == QuestType.Brings ? Objective(vNum, npc, amount) : Objective(npc, vNum, amount));

        private static QuestObjectiveDto Objective(int first, int? second, int? third) => new()
        {
            QuestObjectiveId = Guid.NewGuid(), QuestId = 1, FirstData = first, SecondData = second, ThirdData = third
        };

        private void GiveQuest(QuestType type, QuestObjectiveDto objective)
        {
            _objective = objective;
            _quest = new CharacterQuest
            {
                Id = Guid.NewGuid(),
                CharacterId = _session.Character.CharacterId,
                QuestId = 1,
                Quest = new GameObject.Services.QuestService.Quest
                {
                    QuestId = 1,
                    QuestType = type,
                    QuestObjectives = new List<QuestObjectiveDto> { objective }
                }
            };
            _session.Character.Quests.TryAdd(_quest.Id, _quest);
        }

        private void TheObjectiveAlreadyReads_(int value) =>
            _quest.ObjectiveProgress[_objective.QuestObjectiveId] = value;

        private void TheCharacterCarries_Of_(int amount, short vNum) =>
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_itemProvider.Create(vNum, (short)amount), _session.Character.CharacterId));

        private Task TheCharacterReceives_(short vNum) =>
            _handler.Handle(new ItemsReceivedEvent(_session.Character, vNum, 1));

        private Task APartyMemberPicksUp_(short vNum) =>
            _handler.Handle(new PartyItemPickedUpEvent(_session.Character, vNum));

        private void TheChatShouldSay_Collected_(short vNum, string count) =>
            TheChatShouldSay_(Game18NConstString.Collected, vNum, count);

        private void TheChatShouldSay_(Game18NConstString message, short vNum, string count)
        {
            var said = _session.LastPackets.OfType<Sayi2Packet>().Last(p => p.Message == message);
            Assert.AreEqual(vNum.ToString(), said.Game18NArguments[0]?.ToString());
            Assert.AreEqual(count, said.Game18NArguments[1]?.ToString());
        }

        private void NothingShouldBeSaidAboutTheNpc() =>
            Assert.IsFalse(_session.LastPackets.OfType<Sayi2Packet>().Any(p => p.Message == Game18NConstString.TalkedTo));

        private Task TheCharacterProduces_Of_(int amount, short vNum) =>
            _handler.Handle(new ItemProducedEvent(_session.Character, vNum, (short)amount));

        private Task TheCharacterTalksTo_(short npcVNum)
        {
            var npc = new Mock<INonPlayableEntity>();
            npc.SetupGet(n => n.NpcMonster).Returns(new NpcMonsterDto { NpcMonsterVNum = npcVNum });
            return _handler.Handle(new NpcTalkedEvent(_session.Character, npc.Object));
        }

        private void TheCharacterWears_(short vNum) =>
            _session.Character.Hold(_itemProvider.Create(vNum, 1), NoscorePocketType.Wear, 0);

        private Task TheCharacterUses_(short vNum)
        {
            var item = _session.Character.Inventory.Values.First(s => s.ItemInstance.ItemVNum == vNum);
            return _handler.HandleRoutedAsync(ItemUse.By(_session, item, type: item.Type.ToPocketType(), slot: item.Slot));
        }

        private Task TheCharacterUses_On_(short vNum, short npcVNum)
        {
            var item = _session.Character.Inventory.Values.First(s => s.ItemInstance.ItemVNum == vNum);
            var npc = _session.Character.MapInstance.PlaceNpc(new NpcMonsterDto { NpcMonsterVNum = npcVNum }, 1, 1);
            return _handler.HandleRoutedAsync(new ItemUsedEvent(_session, item, new UseItemPacket
            {
                VisualType = VisualType.Npc,
                VisualId = npc.VisualId,
                Type = item.Type.ToPocketType(),
                Slot = item.Slot,
            }));
        }

        private void TheObjectiveShouldRead_(int expected) =>
            Assert.AreEqual(expected, _quest.ObjectiveProgress.TryGetValue(_objective.QuestObjectiveId, out var c) ? c : 0);

        private void TheProgressShouldBeSentToTheClient() =>
            Assert.AreEqual(_quest.QuestId, _session.LastPackets.OfType<QstiPacket>().Last().QuestSubPacket.QuestId);

        private void TheQuestWindowShouldRead_Of_(int current, int required)
        {
            var sub = _session.LastPackets.OfType<QstiPacket>().Last().QuestSubPacket;
            Assert.AreEqual(current, sub.Objective1Current);
            Assert.AreEqual(required, sub.Objective1Required);
        }

        private void TheQuestShouldBeCompleted() =>
            _questService.Verify(s => s.CompleteQuestAsync(It.IsAny<PlayerComponentBundle>(), _quest), Times.Once);

        private void TheQuestShouldNotBeCompleted() =>
            _questService.Verify(s => s.CompleteQuestAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<CharacterQuest>()), Times.Never);

        private void TheCharacterShouldStillCarry_Of_(int expected, short vNum) =>
            Assert.AreEqual(expected, _session.Character.Inventory.CountItem(vNum));
    }
}
