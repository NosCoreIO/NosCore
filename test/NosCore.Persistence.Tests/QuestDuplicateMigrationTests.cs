//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Database;
using NosCore.Database.Entities;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.Persistence.Tests
{
    [TestClass]
    public class QuestDuplicateMigrationTests
    {
        private const string Migration = "UniqueQuestObjectivesAndPrizes";
        private const short QuestId = 1510;

        private static readonly Guid Kept = Guid.Parse("00000000-0000-0000-0000-000000000001");
        private static readonly Guid FirstCopy = Guid.Parse("00000000-0000-0000-0000-000000000002");
        private static readonly Guid SecondCopy = Guid.Parse("00000000-0000-0000-0000-000000000003");
        private static readonly Guid CharacterQuestId = Guid.NewGuid();

        private PostgresDatabase _database;
        private NosCoreContext _context;
        private IMigrator _migrator;

        [TestInitialize]
        public async Task SetupAsync()
        {
            _database = await PostgresDatabase.CreateEmptyAsync();
            _context = _database.CreateContext();
            _migrator = _context.GetService<IMigrator>();
        }

        [TestCleanup]
        public async Task CleanupAsync()
        {
            if (_database is { } database)
            {
                await _context.DisposeAsync();
                await database.DisposeAsync();
            }
        }

        [TestMethod]
        public async Task ObjectivesAndPrizesImportedMoreThanOnceAreMergedIntoOne()
        {
            await new Spec("A quest whose objective and prize were imported three times keeps one of each, with the progress on them")
                .GivenAsync(ADatabaseBeforeTheMigration)
                .AndAsync(AQuestImportedThreeTimesWithProgressOnTwoCopies)
                .WhenAsync(Migrating)
                .ThenAsync(OneObjectiveAndOnePrizeRemain)
                .AndAsync(TheHighestProgressPointsAtTheRemainingObjective)
                .ExecuteAsync();
        }

        private Task ADatabaseBeforeTheMigration()
        {
            var migrations = _context.Database.GetMigrations().ToList();
            return _migrator.MigrateAsync(migrations[migrations.FindIndex(m => m.EndsWith("_" + Migration)) - 1]);
        }

        private async Task AQuestImportedThreeTimesWithProgressOnTwoCopies()
        {
            await using var context = _database.CreateContext();
            // Quests, maps, characters, character quests and their progress are written by hand: the model has columns that later migrations add.
            await context.Database.ExecuteSqlAsync($"""
                INSERT INTO "Quest" ("QuestId", "Title", "Desc", "AutoFinish", "IsDaily", "IsSecondary", "LevelMin", "LevelMax", "QuestLineId", "QuestType")
                VALUES ({QuestId}, 'title', 'desc', false, false, false, 0, 0, 0, 0)
                """);
            await context.Database.ExecuteSqlAsync($"""
                INSERT INTO "Map" ("MapId", "Arena", "Data", "Music", "Name", "ShopAllowed", "MapType")
                VALUES (1, 0, '', 0, 'map', false, 1)
                """);
            context.Add(new Account { AccountId = 1, Name = "account", Password = "password" });
            await context.SaveChangesAsync();
            await InsertExistingColumnsAsync(context, new Character { CharacterId = 1, AccountId = 1, MapId = 1, Name = "character" });
            context.Add(new QuestReward { QuestRewardId = 4 });
            foreach (var id in new[] { SecondCopy, Kept, FirstCopy })
            {
                await InsertExistingColumnsAsync(context, new QuestObjective { QuestObjectiveId = id, QuestId = QuestId, FirstData = 350 });
                context.Add(new QuestQuestReward { Id = Guid.NewGuid(), QuestId = QuestId, QuestRewardId = 4 });
            }

            await context.SaveChangesAsync();
            await context.Database.ExecuteSqlAsync($"""
                INSERT INTO "CharacterQuest" ("Id", "CharacterId", "QuestId")
                VALUES ({CharacterQuestId}, 1, {QuestId})
                """);
            await InsertExistingColumnsAsync(context, new CharacterQuestObjective { Id = Guid.NewGuid(), CharacterQuestId = CharacterQuestId, QuestObjectiveId = FirstCopy, Count = 1 });
            await InsertExistingColumnsAsync(context, new CharacterQuestObjective { Id = Guid.NewGuid(), CharacterQuestId = CharacterQuestId, QuestObjectiveId = SecondCopy, Count = 3 });
        }

        private Task Migrating() => _migrator.MigrateAsync();

        private static async Task InsertExistingColumnsAsync<T>(NosCoreContext context, T row) where T : class
        {
            var entity = context.Model.FindEntityType(typeof(T)).NotNull();
            var table = entity.GetTableName().NotNull();
            var existing = await context.Database
                .SqlQuery<string>($"SELECT column_name AS \"Value\" FROM information_schema.columns WHERE table_name = {table}")
                .ToListAsync();
            var columns = entity.GetProperties()
                .Where(p => existing.Contains(p.GetColumnName()))
                .Select(p => (Name: p.GetColumnName(), Value: ToProvider(p, p.PropertyInfo?.GetValue(row))))
                .Where(c => c.Value != null)
                .ToList();
            var names = string.Join(", ", columns.Select(c => $"\"{c.Name}\""));
            var values = string.Join(", ", columns.Select((_, i) => $"{{{i}}}"));
            var insert = "INSERT INTO \"" + table + "\" (" + names + ") VALUES (" + values + ")";
            await context.Database.ExecuteSqlRawAsync(insert, columns.Select(c => c.Value).OfType<object>());
        }

        private static object? ToProvider(IProperty property, object? value) =>
            property.GetTypeMapping().Converter is { } converter ? converter.ConvertToProvider(value) : value;

        private async Task OneObjectiveAndOnePrizeRemain()
        {
            await using var context = _database.CreateContext();
            CollectionAssert.AreEqual(new[] { Kept }, await context.Set<QuestObjective>().Select(o => o.QuestObjectiveId).ToArrayAsync());
            Assert.AreEqual(1, await context.Set<QuestQuestReward>().CountAsync());
        }

        private async Task TheHighestProgressPointsAtTheRemainingObjective()
        {
            await using var context = _database.CreateContext();
            var progress = await context.Set<CharacterQuestObjective>().SingleAsync();
            Assert.AreEqual(Kept, progress.QuestObjectiveId);
            Assert.AreEqual(3, progress.Count);
        }
    }
}
