//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using NosCore.Database;
using NosCore.Tests.Shared;

namespace NosCore.Persistence.Tests
{
    // Puts a database back to an earlier migration and fills it there, where the model has columns the tables lack.
    internal static class OldSchema
    {
        public static Task MigrateToBeforeAsync(this NosCoreContext context, string migration)
        {
            var migrations = context.Database.GetMigrations().ToList();
            return context.GetService<IMigrator>().MigrateAsync(migrations[migrations.IndexOf(migration) - 1]);
        }

        public static async Task InsertExistingColumnsAsync<T>(this NosCoreContext context, T row) where T : class
        {
            var entity = context.Model.FindEntityType(typeof(T)).NotNull();
            var table = entity.GetTableName().NotNull();
            var existing = await context.Database
                .SqlQuery<string>($"SELECT column_name AS \"Value\" FROM information_schema.columns WHERE table_name = {table}")
                .ToListAsync();
            var columns = entity.GetProperties()
                .Where(p => existing.Contains(p.GetColumnName()))
                .Select(p => (Name: p.GetColumnName(), Value: p == entity.FindDiscriminatorProperty() ? entity.GetDiscriminatorValue() : ToProvider(p, p.PropertyInfo?.GetValue(row))))
                .Where(c => c.Value != null)
                .ToList();
            var names = string.Join(", ", columns.Select(c => $"\"{c.Name}\""));
            var values = string.Join(", ", columns.Select((_, i) => $"{{{i}}}"));
            var insert = "INSERT INTO \"" + table + "\" (" + names + ") VALUES (" + values + ")";
            await context.Database.ExecuteSqlRawAsync(insert, columns.Select(c => c.Value).OfType<object>());
        }

        private static object? ToProvider(IProperty property, object? value) =>
            property.GetTypeMapping().Converter is { } converter ? converter.ConvertToProvider(value) : value;
    }
}
