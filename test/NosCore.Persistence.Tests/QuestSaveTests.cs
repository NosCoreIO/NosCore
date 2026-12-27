//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.Database.Mapping;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService.Parts;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Tests.Shared;
using SpecLight;
using Entities = NosCore.Database.Entities;

namespace NosCore.Persistence.Tests
{
    [TestClass]
    public class QuestSaveTests
    {
        private const short QuestId = 1;
        private static readonly Guid ObjectiveId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        private static readonly Guid OtherObjectiveId = Guid.Parse("00000000-0000-0000-0000-000000000002");
        private static readonly Instant Finished = Instant.FromUtc(2026, 1, 2, 3, 4);

        private PostgresDatabase _database;
        private TestWorld World;
        private ClientSession Session;
        private Guid _questId;

        [TestInitialize]
        public async Task SetupAsync()
        {
            _database = await PostgresDatabase.CreateAsync();
            World = await TestWorld.CreateAsync(_database);
            Session = await World.CreateSessionAsync();
            World.Inject(Dao<Entities.CharacterQuest, CharacterQuestDto, Guid>());
            World.Inject(Dao<Entities.CharacterQuestObjective, CharacterQuestObjectiveDto, Guid>());
            World.Inject<IQuestCatalog>(new QuestCatalog([new QuestDto { QuestId = QuestId }],
            [
                new QuestObjectiveDto { QuestObjectiveId = ObjectiveId, QuestId = QuestId },
                new QuestObjectiveDto { QuestObjectiveId = OtherObjectiveId, QuestId = QuestId }
            ], new NpcTalkButtonCatalog([])));
            await using var context = _database.CreateContext();
            context.Add(new Entities.Quest { QuestId = QuestId, Title = "title", Desc = "desc" });
            context.Add(new Entities.QuestObjective { QuestObjectiveId = ObjectiveId, QuestId = QuestId, FirstData = 1 });
            context.Add(new Entities.QuestObjective { QuestObjectiveId = OtherObjectiveId, QuestId = QuestId, FirstData = 2 });
            await context.SaveChangesAsync();
        }

        [TestCleanup]
        public async Task CleanupAsync()
        {
            if (_database is { } database)
            {
                await database.DisposeAsync();
            }
        }

        [TestMethod]
        public async Task AFinishedQuestIsNeitherReadInFullNorWrittenAgain()
        {
            await new Spec("A quest finished long ago loads without its counts, and a save leaves what is stored of it alone")
                .GivenAsync(AStoredQuestFinished_WithACountOf_, (Instant?)Finished, 7)
                .WhenAsync(LoadingTheQuests)
                .Then(TheLoadedCountIs_, 0)
                .WhenAsync(SavingTheQuests)
                .ThenAsync(TheStoredCountIs_, 7)
                .AndAsync(TheQuestIsStoredAsFinished_, (Instant?)Finished)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOpenQuestKeepsItsProgress()
        {
            await new Spec("The counts of an open quest are loaded and saved, and one no longer kept is deleted")
                .GivenAsync(AStoredQuestFinished_WithACountOf_, (Instant?)null, 3)
                .WhenAsync(LoadingTheQuests)
                .Then(TheLoadedCountIs_, 3)
                .When(TheQuestReaches_OnTheOtherObjectiveOnly, 5)
                .AndAsync(SavingTheQuests)
                .ThenAsync(TheOnlyStoredCountIs_ForTheOtherObjective, 5)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AQuestFinishedSinceTheLastSaveIsStoredWithItsLastCount()
        {
            await new Spec("A quest finished since the last save is stored as finished with its last count")
                .GivenAsync(AStoredQuestFinished_WithACountOf_, (Instant?)null, 3)
                .AndAsync(LoadingTheQuests)
                .When(TheQuestIsFinishedWithACountOf_, 4)
                .AndAsync(SavingTheQuests)
                .ThenAsync(TheStoredCountIs_, 4)
                .AndAsync(TheQuestIsStoredAsFinished_, (Instant?)Finished)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AQuestWhoseRewardFailedIsStoredAsOpenAgain()
        {
            await new Spec("A quest stored as finished while its reward was being given is stored as open again when the reward fails")
                .GivenAsync(AStoredQuestFinished_WithACountOf_, (Instant?)null, 3)
                .AndAsync(LoadingTheQuests)
                .And(TheQuestIsFinishedWithACountOf_, 4)
                .AndAsync(SavingTheQuests)
                .When(TheQuestIsOpenAgain)
                .AndAsync(SavingTheQuests)
                .ThenAsync(TheStoredCountIs_, 4)
                .AndAsync(TheQuestIsStoredAsFinished_, (Instant?)null)
                .ExecuteAsync();
        }

        private CharacterQuest Quest => Session.Character.Quests[_questId];

        private async Task AStoredQuestFinished_WithACountOf_(Instant? completedOn, int count)
        {
            await using var context = _database.CreateContext();
            _questId = Guid.NewGuid();
            context.Add(new Entities.CharacterQuest
            {
                Id = _questId, CharacterId = Session.Character.CharacterId, QuestId = QuestId, CompletedOn = completedOn
            });
            context.Add(new Entities.CharacterQuestObjective
            {
                Id = Guid.NewGuid(), CharacterQuestId = _questId, QuestObjectiveId = ObjectiveId, Count = count
            });
            await context.SaveChangesAsync();
        }

        private Task LoadingTheQuests() => World.Create<QuestPart>().LoadAsync(Session.Character);

        private Task SavingTheQuests() => World.Create<QuestPart>().SaveAsync(Session.Character);

        private void TheLoadedCountIs_(int count) => Assert.AreEqual(count, Quest.ObjectiveProgress.GetValueOrDefault(ObjectiveId));

        private void TheQuestReaches_OnTheOtherObjectiveOnly(int count)
        {
            Quest.ObjectiveProgress.Clear();
            Quest.ObjectiveProgress[OtherObjectiveId] = count;
        }

        private void TheQuestIsFinishedWithACountOf_(int count)
        {
            Quest.ObjectiveProgress[ObjectiveId] = count;
            Quest.CompletedOn = Finished;
        }

        private void TheQuestIsOpenAgain() => Quest.CompletedOn = null;

        private async Task TheStoredCountIs_(int count)
        {
            await using var context = _database.CreateContext();
            Assert.AreEqual(count, (await context.Set<Entities.CharacterQuestObjective>().SingleAsync()).Count);
        }

        private async Task TheOnlyStoredCountIs_ForTheOtherObjective(int count)
        {
            await using var context = _database.CreateContext();
            var stored = await context.Set<Entities.CharacterQuestObjective>().SingleAsync();
            Assert.AreEqual((OtherObjectiveId, count), (stored.QuestObjectiveId, stored.Count));
        }

        private async Task TheQuestIsStoredAsFinished_(Instant? completedOn)
        {
            await using var context = _database.CreateContext();
            Assert.AreEqual(completedOn, (await context.Set<Entities.CharacterQuest>().SingleAsync()).CompletedOn);
        }

        private IDao<TDto, TPk> Dao<TEntity, TDto, TPk>() where TEntity : class where TPk : struct =>
            new Dao<TEntity, TDto, TPk>(NullLogger<Dao<TEntity, TDto, TPk>>.Instance, TestLocalizers.DaoLog, World.DbContextBuilder,
                (IDaoMapper<TEntity, TDto>)(object)EntityMapper.Instance);
    }
}
