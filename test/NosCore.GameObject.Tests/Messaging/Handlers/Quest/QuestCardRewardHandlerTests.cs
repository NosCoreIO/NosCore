//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Quest;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Quest
{
    [TestClass]
    public class QuestCardRewardHandlerTests
    {
        private const short FlowerQuestId = 5981;
        private const short Blessing = 378;
        private const short Fever = 379;

        private TestWorld World;
        private ClientSession _session;
        private Mock<IBuffService> _buffs;
        private Mock<IRandomProvider> _random;
        private readonly List<QuestCardRewardDto> _cardRewards = [];

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _buffs = World.Freeze<Mock<IBuffService>>();
            _random = World.Freeze<Mock<IRandomProvider>>();
            var cards = World.Freeze<Mock<ICardCatalog>>();
            cards.Setup(c => c.GetCard(It.IsAny<short>())).Returns<short>(id => new CardDto { CardId = id });
            cards.Setup(c => c.GetCardBCards(It.IsAny<short>())).Returns([]);
            World.Inject(_cardRewards);
        }

        [TestMethod]
        public async Task TheRolledCardIsApplied()
        {
            await new Spec("Finishing a quest that ends with cards applies the one rolled")
                .Given(TheFlowerQuestEndsWithTwoCards)
                .And(TheRollPicks_, 1)
                .WhenAsync(Quest_IsCompleted, FlowerQuestId)
                .Then(Card_IsApplied, Fever)
                .And(Card_IsNotApplied, Blessing)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AQuestWithoutCardsAppliesNothing()
        {
            await new Spec("Finishing a quest that ends with no card applies none")
                .Given(TheFlowerQuestEndsWithTwoCards)
                .WhenAsync(Quest_IsCompleted, (short)1527)
                .Then(NoCardIsApplied)
                .ExecuteAsync();
        }

        private void TheFlowerQuestEndsWithTwoCards()
        {
            _cardRewards.Add(new QuestCardRewardDto { Id = Guid.NewGuid(), QuestId = FlowerQuestId, CardId = Blessing });
            _cardRewards.Add(new QuestCardRewardDto { Id = Guid.NewGuid(), QuestId = FlowerQuestId, CardId = Fever });
        }

        private void TheRollPicks_(int index) => _random.Setup(r => r.Next(0, 2)).Returns(index);

        private Task Quest_IsCompleted(short questId) => World.Create<QuestCardRewardHandler>().Handle(new QuestCompletedEvent(_session.Character,
            new CharacterQuest { QuestId = questId, Quest = new GameObject.Services.QuestService.Quest { QuestId = questId, QuestObjectives = [] } }));

        private void Card_IsApplied(short cardId) => _buffs.Verify(b => b.ApplyAsync(It.IsAny<IAliveEntity>(),
            It.Is<CardDto>(c => c.CardId == cardId), It.IsAny<IReadOnlyList<BCardDto>>(), It.IsAny<IAliveEntity?>(), It.IsAny<int>()), Times.Once);

        private void Card_IsNotApplied(short cardId) => _buffs.Verify(b => b.ApplyAsync(It.IsAny<IAliveEntity>(),
            It.Is<CardDto>(c => c.CardId == cardId), It.IsAny<IReadOnlyList<BCardDto>>(), It.IsAny<IAliveEntity?>(), It.IsAny<int>()), Times.Never);

        private void NoCardIsApplied() => _buffs.Verify(b => b.ApplyAsync(It.IsAny<IAliveEntity>(),
            It.IsAny<CardDto>(), It.IsAny<IReadOnlyList<BCardDto>>(), It.IsAny<IAliveEntity?>(), It.IsAny<int>()), Times.Never);
    }
}
