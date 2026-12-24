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

namespace NosCore.Tests.Shared
{
    public static class PostgresServer
    {
        // The same defaults and environment variables the servers' own configuration reads.
        public static string ConnectionString(string database) => new NpgsqlConnectionStringBuilder
        {
            Host = Environment.GetEnvironmentVariable("DB_HOST") is { Length: > 0 } host ? host : "localhost",
            Port = 5432,
            Username = Environment.GetEnvironmentVariable("DB_USER") is { Length: > 0 } user ? user : "postgres",
            Password = Environment.GetEnvironmentVariable("DB_PASSWORD") is { Length: > 0 } password ? password : "password",
            Database = database,
            Timeout = 3
        }.ConnectionString;

        public static IReadOnlyList<string> Migrations { get; } = ListMigrations();

        // Migrating builds the model of every migration on the way, which takes longer than most tests;
        // so each schema is migrated once, and kept, and copied from then on.
        public static async Task CreateDatabaseAtAsync(NpgsqlConnection connection, string name, string migration)
        {
            var template = await TemplateAsync(connection, migration);
            await ExecuteAsync(connection, $"CREATE DATABASE \"{name}\" TEMPLATE \"{template}\"");
        }

        private static async Task<string> TemplateAsync(NpgsqlConnection connection, string migration)
        {
            var template = "noscore_test_template_" + (migration == Migration.InitialDatabase ? "empty" : migration[..14]);
            var building = template + "_building";

            // Tests side by side wait for the one that is migrating the template.
            await using (var lockTemplates = new NpgsqlCommand("SELECT pg_advisory_lock(5332)", connection) { CommandTimeout = 0 })
            {
                await lockTemplates.ExecuteNonQueryAsync();
            }

            try
            {
                await using var exists = new NpgsqlCommand("SELECT 1 FROM pg_database WHERE datname = @name", connection);
                exists.Parameters.AddWithValue("name", template);
                if (await exists.ExecuteScalarAsync() != null)
                {
                    return template;
                }

                await ExecuteAsync(connection, $"DROP DATABASE IF EXISTS \"{building}\" WITH (FORCE)");
                await ExecuteAsync(connection, $"CREATE DATABASE \"{building}\"");

                // Unpooled, so that nothing stays connected to it: a database is copied or renamed only
                // once nothing is, and a closed connection's server process takes a moment to end.
                var unpooled = new NpgsqlConnectionStringBuilder(ConnectionString(building)) { Pooling = false };
                await using (var context = CreateContext(unpooled.ConnectionString))
                {
                    await context.GetService<IMigrator>().MigrateAsync(migration);
                }

                await using (var connected = new NpgsqlCommand("SELECT count(*) FROM pg_stat_activity WHERE datname = @name", connection))
                {
                    connected.Parameters.AddWithValue("name", building);
                    while (await connected.ExecuteScalarAsync() is long and > 0)
                    {
                        await Task.Delay(50);
                    }
                }

                await ExecuteAsync(connection, $"ALTER DATABASE \"{building}\" RENAME TO \"{template}\"");
                return template;
            }
            finally
            {
                await ExecuteAsync(connection, "SELECT pg_advisory_unlock(5332)");
            }
        }

        private static List<string> ListMigrations()
        {
            using var context = CreateContext(ConnectionString("postgres"));
            return context.Database.GetMigrations().ToList();
        }

        private static NosCoreContext CreateContext(string connectionString) =>
            new(new DbContextOptionsBuilder<NosCoreContext>().UseNosCoreDatabase(connectionString).Options);

        private static async Task ExecuteAsync(NpgsqlConnection connection, string statement)
        {
            await using var command = new NpgsqlCommand(statement, connection);
            await command.ExecuteNonQueryAsync();
        }
    }
}
