//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using NosCore.Core.Hosting;

namespace NosCore.Database
{
    // The servers do not migrate: the parser does. A server started on a database the parser
    // has not brought up to date stops here, with the reason, instead of failing on the first
    // query that meets a missing column.
    public static class DatabaseReadiness
    {
        // Returns the model it had to build, so the server's own contexts do not build it again.
        public static IModel EnsureUpToDate(string connectionString)
        {
            var options = new DbContextOptionsBuilder<NosCoreContext>().UseNosCoreDatabase(connectionString).Options;
            using var context = new NosCoreContext(options);
            EnsureReachable(context.Database);
            if (Describe(context.Database.GetAppliedMigrations().Count(), context.Database.GetPendingMigrations().ToList()) is { } behind)
            {
                throw new DatabaseNotReadyException(behind);
            }

            return context.Model;
        }

        // A server that answers is enough: the parser creates a database that does not exist yet.
        public static void EnsureReachable(DatabaseFacade database)
        {
            try
            {
                database.GetService<IRelationalDatabaseCreator>().Exists();
            }
            catch (DbException e)
            {
                throw new DatabaseNotReadyException(
                    $"PostgreSQL cannot be used ({e.Message}). Check that it is running and that DB_HOST, DB_USER and DB_PASSWORD " +
                    "are right for it, then start this again.", e);
            }
        }

        public static string? Describe(int appliedMigrations, IReadOnlyList<string> pendingMigrations) => (appliedMigrations, pendingMigrations.Count) switch
        {
            (_, 0) => null,
            (0, _) => "The database has not been filled yet. Run the parser to create it, then start the server again.",
            (_, var behind) => $"The database is {behind} migration{(behind == 1 ? "" : "s")} behind this build " +
                $"(next: {pendingMigrations[0]}). Run the parser to update it, then start the server again.",
        };
    }

    public sealed class DatabaseNotReadyException(string message, Exception? innerException = null)
        : StartupRefusedException(message, innerException);
}
