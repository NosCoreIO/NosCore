//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Buff;
using NosCore.Database;
using NosCore.Database.Entities;
using Npgsql;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.Persistence.Tests
{
    [TestClass]
    public class MigrationTests
    {
        private static readonly MethodInfo ReadOneMethod = typeof(MigrationTests)
            .GetMethod(nameof(ReadOneAsync), BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new InvalidOperationException("ReadOneAsync is missing.");

        private PostgresDatabase _database;
        private NosCoreContext _context;

        [TestInitialize]
        public async Task SetupAsync()
        {
            _database = await PostgresDatabase.CreateEmptyAsync();
            _context = _database.CreateContext();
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
        public async Task EveryMigrationAppliesToAnEmptyDatabase()
        {
            await new Spec("Every migration applies to an empty database and leaves nothing pending")
                .WhenAsync(Migrating)
                .ThenAsync(EveryMigrationIsApplied)
                .AndAsync(NothingIsPending)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EveryEntityCanBeReadFromTheMigratedSchema()
        {
            await new Spec("Every table and column the model maps exists in the migrated database")
                .GivenAsync(Migrating)
                .ThenAsync(EveryEntityIsReadable)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RollingBackStationRecipesKeepsTheScrollThatMakesTheSameItem()
        {
            await Migrating();
            _context.Add(new Item { VNum = 1, Name = "scroll" });
            _context.Add(new Item { VNum = 2, Name = "food" });
            _context.Add(new Item { VNum = 3, Name = "ingredient" });
            var scroll = new Recipe { ScrollVNum = 1, ItemVNum = 2, Amount = 1 };
            var dish = new Recipe { StationVNum = 956, StationSlot = 0, ItemVNum = 2, Amount = 50 };
            _context.Add(new RecipeItem { Recipe = scroll, ItemVNum = 3, Amount = 1 });
            _context.Add(new RecipeItem { Recipe = dish, ItemVNum = 3, Amount = 5 });
            await _context.SaveChangesAsync();

            var previous = _context.Database.GetMigrations().TakeWhile(m => m != "20261230054426_CookingStationRecipes").Last();
            await _context.GetService<IMigrator>().MigrateAsync(previous);
            await Migrating();

            Assert.AreEqual(scroll.RecipeId, await _context.Set<Recipe>().Select(r => r.RecipeId).SingleAsync());
            Assert.AreEqual(scroll.RecipeId, await _context.Set<RecipeItem>().Select(m => m.RecipeId).SingleAsync());
        }

        [TestMethod]
        public async Task RollingBackCannotDiscardACharactersFullness()
        {
            await Migrating();
            await _context.InsertExistingColumnsAsync(new Map { MapId = 1, Data = [], Name = "map" });
            await _context.InsertExistingColumnsAsync(new Account { AccountId = 1, Name = "account", Password = "password" });
            await _context.InsertExistingColumnsAsync(new Character
            {
                CharacterId = 1, AccountId = 1, MapId = 1, Name = "character", Fullness = 16000
            });

            await _context.InsertExistingColumnsAsync(new Card { CardId = 61, Name = "mission", Trigger = CardTrigger.MissionEnded });
            await _context.InsertExistingColumnsAsync(new Card { CardId = 861, Name = "first", Trigger = CardTrigger.FullBellyI });
            await _context.InsertExistingColumnsAsync(new Card { CardId = 862, Name = "second", Trigger = CardTrigger.FullBellyII });
            await _context.InsertExistingColumnsAsync(new Card { CardId = 863, Name = "third", Trigger = CardTrigger.FullBellyIII });

            var migrator = _context.GetService<IMigrator>();
            var previous = _context.Database.GetMigrations().TakeWhile(m => m != "20261227174138_CharacterFullness").Last();
            var error = await Assert.ThrowsExactlyAsync<PostgresException>(() => migrator.MigrateAsync(previous));

            Assert.AreEqual("BackUpAndClearFullnessBeforeDowngrade", error.ConstraintName);
            Assert.AreEqual(16000, await _context.Set<Character>().Select(c => c.Fullness).SingleAsync());
            var triggers = _context.Set<Card>().OrderBy(c => c.CardId).Select(c => c.Trigger);
            CollectionAssert.AreEqual(new[] { CardTrigger.MissionEnded, CardTrigger.FullBellyI, CardTrigger.FullBellyII, CardTrigger.FullBellyIII },
                await triggers.ToArrayAsync());

            await _context.Set<Character>().ExecuteUpdateAsync(c => c.SetProperty(row => row.Fullness, 0));
            await migrator.MigrateAsync(previous);
            CollectionAssert.AreEqual(new[] { CardTrigger.MissionEnded, CardTrigger.None, CardTrigger.None, CardTrigger.None },
                await triggers.ToArrayAsync());

            await Migrating();
            Assert.AreEqual(0, await _context.Set<Character>().Select(c => c.Fullness).SingleAsync());
        }

        private Task Migrating() => _context.GetService<IMigrator>().MigrateAsync();

        private async Task EveryMigrationIsApplied() =>
            CollectionAssert.AreEqual(_context.Database.GetMigrations().ToArray(),
                (await _context.Database.GetAppliedMigrationsAsync()).ToArray());

        private async Task NothingIsPending() =>
            Assert.IsFalse((await _context.Database.GetPendingMigrationsAsync()).Any());

        private async Task EveryEntityIsReadable()
        {
            var unreadable = new List<string>();
            foreach (var entityType in _context.Model.GetEntityTypes().Where(e => !e.IsOwned() && !e.HasSharedClrType))
            {
                try
                {
                    if (ReadOneMethod.MakeGenericMethod(entityType.ClrType).Invoke(null, [_context]) is Task read)
                    {
                        await read;
                    }
                }
                catch (Exception ex)
                {
                    unreadable.Add($"{entityType.DisplayName()}: {ex.Message}");
                }
            }

            Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, unreadable));
        }

        private static Task<List<T>> ReadOneAsync<T>(NosCoreContext context) where T : class =>
            context.Set<T>().AsNoTracking().Take(1).ToListAsync();
    }
}
