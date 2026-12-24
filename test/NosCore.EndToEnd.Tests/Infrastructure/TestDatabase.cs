//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using NosCore.Database;
using NosCore.Tests.Shared;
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

        // Null when no PostgreSQL answers: the tests then report themselves as not run. A server
        // that answers and then refuses is a failure, not an absence.
        public static Task<TestDatabase?> TryCreateAsync() => TryCreateAsync(0);

        // With a number, the database stops that many migrations short of the build's own.
        public static async Task<TestDatabase?> TryCreateAsync(int migrationsBehind)
        {
            var database = new TestDatabase("noscore_e2e_" + Guid.NewGuid().ToString("N")[..8]);
            await using var connection = new NpgsqlConnection(PostgresServer.ConnectionString("postgres"));
            try
            {
                await connection.OpenAsync();
            }
            catch (Exception ex) when (ex is System.Net.Sockets.SocketException or TimeoutException
                || (ex is NpgsqlException && ex is not PostgresException))
            {
                return null;
            }

            var migrations = PostgresServer.Migrations;
            var last = migrationsBehind == migrations.Count ? Migration.InitialDatabase : migrations[^(1 + migrationsBehind)];
            await PostgresServer.CreateDatabaseAtAsync(connection, database.Name, last);
            return database;
        }

        public NosCoreContext CreateContext() =>
            new(new DbContextOptionsBuilder<NosCoreContext>().UseNosCoreDatabase(PostgresServer.ConnectionString(Name)).Options);

        public async ValueTask DisposeAsync()
        {
            NpgsqlConnection.ClearAllPools();
            await using var connection = new NpgsqlConnection(PostgresServer.ConnectionString("postgres"));
            await connection.OpenAsync();
            await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{Name}\" WITH (FORCE)", connection);
            await drop.ExecuteNonQueryAsync();
        }
    }
}
