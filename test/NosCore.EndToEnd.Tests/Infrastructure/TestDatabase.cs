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
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NosCore.Database;
using Npgsql;

namespace NosCore.EndToEnd.Tests.Infrastructure
{
    // A database that exists for one test run: copied from a migrated template, seeded, dropped.
    public sealed class TestDatabase : IAsyncDisposable
    {
        private TestDatabase(string name)
        {
            Name = name;
        }

        public string Name { get; }

        // The same defaults and environment variables the servers' own configuration reads.
        private static string ConnectionString(string database) => new NpgsqlConnectionStringBuilder
        {
            Host = Environment.GetEnvironmentVariable("DB_HOST") is { Length: > 0 } host ? host : "localhost",
            Port = 5432,
            Username = Environment.GetEnvironmentVariable("DB_USER") is { Length: > 0 } user ? user : "postgres",
            Password = Environment.GetEnvironmentVariable("DB_PASSWORD") is { Length: > 0 } password ? password : "password",
            Database = database,
            Timeout = 3
        }.ConnectionString;

        // Null when no PostgreSQL answers: the tests then report themselves as not run. A server
        // that answers and then refuses is a failure, not an absence.
        public static Task<TestDatabase?> TryCreateAsync() => TryCreateAsync(0);

        // With a number, the database stops that many migrations short of the build's own.
        public static async Task<TestDatabase?> TryCreateAsync(int migrationsBehind)
        {
            var database = new TestDatabase("noscore_e2e_" + Guid.NewGuid().ToString("N")[..8]);
            await using var connection = new NpgsqlConnection(ConnectionString("postgres"));
            try
            {
                await connection.OpenAsync();
            }
            catch (Exception ex) when (ex is System.Net.Sockets.SocketException or TimeoutException
                || (ex is NpgsqlException && ex is not PostgresException))
            {
                return null;
            }

            var template = await TemplateAsync(connection, migrationsBehind);
            await using var create = new NpgsqlCommand($"CREATE DATABASE \"{database.Name}\" TEMPLATE \"{template}\"", connection);
            await create.ExecuteNonQueryAsync();
            return database;
        }

        // Migrating builds the model of every migration on the way, which takes longer than the
        // servers take to start; so each schema is migrated once, and kept, and copied from then on.
        private static async Task<string> TemplateAsync(NpgsqlConnection connection, int migrationsBehind)
        {
            List<string> migrations;
            await using (var context = new TestDatabase("postgres").CreateContext())
            {
                migrations = context.Database.GetMigrations().ToList();
            }

            var target = migrationsBehind == migrations.Count ? Migration.InitialDatabase : migrations[^(1 + migrationsBehind)];
            var template = new TestDatabase("noscore_e2e_template_" + (target == Migration.InitialDatabase ? "empty" : target[..14]));
            var building = new TestDatabase(template.Name + "_building");

            // Test runs side by side wait for the one that is migrating the template.
            await using (var lockTemplates = new NpgsqlCommand("SELECT pg_advisory_lock(5332)", connection))
            {
                await lockTemplates.ExecuteNonQueryAsync();
            }

            try
            {
                await using var exists = new NpgsqlCommand("SELECT 1 FROM pg_database WHERE datname = @name", connection);
                exists.Parameters.AddWithValue("name", template.Name);
                if (await exists.ExecuteScalarAsync() != null)
                {
                    return template.Name;
                }

                await building.DisposeAsync();
                await using (var create = new NpgsqlCommand($"CREATE DATABASE \"{building.Name}\"", connection))
                {
                    await create.ExecuteNonQueryAsync();
                }

                // Unpooled, so that nothing stays connected to it: a database is copied or renamed only
                // once nothing is, and a closed connection's server process takes a moment to end.
                var unpooled = new NpgsqlConnectionStringBuilder(ConnectionString(building.Name)) { Pooling = false };
                await using (var context = new NosCoreContext(new DbContextOptionsBuilder<NosCoreContext>()
                                 .UseNosCoreDatabase(unpooled.ConnectionString).Options))
                {
                    await context.GetService<IMigrator>().MigrateAsync(target);
                }

                await using (var connected = new NpgsqlCommand("SELECT count(*) FROM pg_stat_activity WHERE datname = @name", connection))
                {
                    connected.Parameters.AddWithValue("name", building.Name);
                    while (await connected.ExecuteScalarAsync() is long and > 0)
                    {
                        await Task.Delay(50);
                    }
                }

                await using (var rename = new NpgsqlCommand($"ALTER DATABASE \"{building.Name}\" RENAME TO \"{template.Name}\"", connection))
                {
                    await rename.ExecuteNonQueryAsync();
                }

                return template.Name;
            }
            finally
            {
                await using var unlockTemplates = new NpgsqlCommand("SELECT pg_advisory_unlock(5332)", connection);
                await unlockTemplates.ExecuteNonQueryAsync();
            }
        }

        public NosCoreContext CreateContext() =>
            new(new DbContextOptionsBuilder<NosCoreContext>().UseNosCoreDatabase(ConnectionString(Name)).Options);

        public async ValueTask DisposeAsync()
        {
            NpgsqlConnection.ClearAllPools();
            await using var connection = new NpgsqlConnection(ConnectionString("postgres"));
            await connection.OpenAsync();
            await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{Name}\" WITH (FORCE)", connection);
            await drop.ExecuteNonQueryAsync();
        }
    }
}
