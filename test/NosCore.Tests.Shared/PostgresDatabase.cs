//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Database;
using Npgsql;

namespace NosCore.Tests.Shared
{
    // A database that exists for one test: created empty or migrated, dropped on dispose.
    // Without a PostgreSQL the test is reported as not run, unless NOSCORE_E2E_REQUIRED asks for one.
    public sealed class PostgresDatabase : IAsyncDisposable
    {
        private const string RequiredVariable = "NOSCORE_E2E_REQUIRED";

        private PostgresDatabase(string name)
        {
            Name = name;
            var options = new DbContextOptionsBuilder<NosCoreContext>();
            options.UseNosCoreDatabase(PostgresServer.ConnectionString(name));
            Options = options.Options;
        }

        public string Name { get; }

        public DbContextOptions<NosCoreContext> Options { get; }

        public static Task<PostgresDatabase> CreateAsync() => CreateAtAsync(PostgresServer.Migrations[^1]);

        public static Task<PostgresDatabase> CreateBeforeAsync(string migration) =>
            CreateAtAsync(PostgresServer.Migrations.TakeWhile(m => m != migration).Last());

        public static Task<PostgresDatabase> CreateEmptyAsync() => CreateAsync(async (connection, name) =>
        {
            await using var create = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", connection);
            await create.ExecuteNonQueryAsync();
        });

        private static Task<PostgresDatabase> CreateAtAsync(string migration) =>
            CreateAsync((connection, name) => PostgresServer.CreateDatabaseAtAsync(connection, name, migration));

        private static async Task<PostgresDatabase> CreateAsync(Func<NpgsqlConnection, string, Task> create)
        {
            var database = new PostgresDatabase("noscore_test_" + Guid.NewGuid().ToString("N")[..12]);
            await using var connection = new NpgsqlConnection(PostgresServer.ConnectionString("postgres"));
            try
            {
                await connection.OpenAsync();
            }
            // A server that answers and then refuses is a failure, not an absence.
            catch (Exception ex) when (ex is System.Net.Sockets.SocketException or TimeoutException
                || (ex is NpgsqlException && ex is not PostgresException))
            {
                if (string.Equals(Environment.GetEnvironmentVariable(RequiredVariable), "true", StringComparison.OrdinalIgnoreCase))
                {
                    throw;
                }

                Assert.Inconclusive("No PostgreSQL answered on DB_HOST (default localhost) with DB_USER and DB_PASSWORD. " +
                    $"Set {RequiredVariable}=true to fail instead.");
            }

            await create(connection, database.Name);
            return database;
        }

        public NosCoreContext CreateContext() => new(Options);

        public async ValueTask DisposeAsync()
        {
            await using (var pooled = new NpgsqlConnection(PostgresServer.ConnectionString(Name)))
            {
                NpgsqlConnection.ClearPool(pooled);
            }

            await using var connection = new NpgsqlConnection(PostgresServer.ConnectionString("postgres"));
            await connection.OpenAsync();
            await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{Name}\" WITH (FORCE)", connection);
            await drop.ExecuteNonQueryAsync();
        }
    }
}
