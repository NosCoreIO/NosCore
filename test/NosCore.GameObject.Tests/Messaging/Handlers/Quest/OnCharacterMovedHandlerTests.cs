//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Quest;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.QuestService.Handlers;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Quest
{
    [TestClass]
    public class OnCharacterMovedHandlerTests
    {
        private const short TargetMap = 1;
        private TestWorld World;
        private ClientSession _session;
        private Mock<IQuestService> _questService;
        private CharacterQuest _quest;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.Quests = new ConcurrentDictionary<Guid, CharacterQuest>();
            _questService = World.Freeze<Mock<IQuestService>>();
        }

        [TestMethod]
        public async Task ReachingTheTargetCompletesAGoToQuest()
        {
            await new Spec("Stepping within five cells of a go-to quest's target completes it")
                .Given(TheCharacterHasA_QuestTo_, QuestType.GoTo, (short)20)
                .And(TheCharacterStandsAt_On_, (short)24, TargetMap)
                .WhenAsync(TheCharacterMoves)
                .Then(TheQuestIsCompleted_Times, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task StoppingShortOfTheTargetCompletesNothing()
        {
            await new Spec("Stepping more than five cells from the target does not complete the quest")
                .Given(TheCharacterHasA_QuestTo_, QuestType.GoTo, (short)20)
                .And(TheCharacterStandsAt_On_, (short)26, TargetMap)
                .WhenAsync(TheCharacterMoves)
                .Then(TheQuestIsCompleted_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheRightSpotOnAnotherMapCompletesNothing()
        {
            await new Spec("Standing on the target's cell of another map does not complete the quest")
                .Given(TheCharacterHasA_QuestTo_, QuestType.GoTo, (short)20)
                .And(TheCharacterStandsAt_On_, (short)20, TestWorld.TestMapId)
                .WhenAsync(TheCharacterMoves)
                .Then(TheQuestIsCompleted_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AQuestOfAnotherTypeIsNotCompletedByWalking()
        {
            await new Spec("Walking onto a target never completes a quest that is not a go-to quest")
                .Given(TheCharacterHasA_QuestTo_, QuestType.Hunt, (short)20)
                .And(TheCharacterStandsAt_On_, (short)20, TargetMap)
                .WhenAsync(TheCharacterMoves)
                .Then(TheQuestIsCompleted_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AQuestWhoseObjectivesAreDoneIsNotCompletedAgain()
        {
            await new Spec("A go-to quest whose objectives are already done is not completed again")
                .Given(TheCharacterHasA_QuestTo_, QuestType.GoTo, (short)20)
                .And(TheQuestObjectivesAreDone)
                .And(TheCharacterStandsAt_On_, (short)20, TargetMap)
                .WhenAsync(TheCharacterMoves)
                .Then(TheQuestIsCompleted_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAlreadyCompletedQuestIsNotCompletedAgain()
        {
            await new Spec("A completed go-to quest is not completed again")
                .Given(TheCharacterHasA_QuestTo_, QuestType.GoTo, (short)20)
                .And(TheQuestIsAlreadyCompleted)
                .And(TheCharacterStandsAt_On_, (short)20, TargetMap)
                .WhenAsync(TheCharacterMoves)
                .Then(TheQuestIsCompleted_Times, 0)
                .ExecuteAsync();
        }

        private void TheCharacterHasA_QuestTo_(QuestType type, short x)
        {
            _quest = new CharacterQuest
            {
                Id = Guid.NewGuid(),
                CharacterId = _session.Character.CharacterId,
                QuestId = 1,
                Quest = new GameObject.Services.QuestService.Quest
                {
                    QuestId = 1,
                    QuestType = type,
                    TargetMap = TargetMap,
                    TargetX = x,
                    TargetY = x,
                    QuestObjectives = new List<QuestObjectiveDto>(),
                },
            };
            _session.Character.Quests.TryAdd(_quest.Id, _quest);
        }

        private void TheQuestObjectivesAreDone() => _quest.ObjectivesCompletedOn = World.Clock.GetCurrentInstant();

        private void TheQuestIsAlreadyCompleted() => _quest.CompletedOn = World.Clock.GetCurrentInstant();

        private void TheCharacterStandsAt_On_(short xy, short mapId)
        {
            _session.Character.MapInstance = World.GetBaseMap(mapId);
            _session.Character.PositionX = xy;
            _session.Character.PositionY = xy;
        }

        private Task TheCharacterMoves()
        {
            World.Inject<IEnumerable<IQuestTypeHandler>>(new IQuestTypeHandler[]
            {
                World.Create<GoToQuestHandler>(),
                World.Create<HuntQuestHandler>(),
            });
            return World.Create<OnCharacterMovedHandler>()
                .Handle(new CharacterMovedEvent(_session.Character, _session.Character.MapX, _session.Character.MapY,
                    _session.Character.MapId));
        }

        private void TheQuestIsCompleted_Times(int times) =>
            _questService.Verify(s => s.CompleteQuestAsync(It.IsAny<PlayerComponentBundle>(), _quest), Times.Exactly(times));
    }
}
