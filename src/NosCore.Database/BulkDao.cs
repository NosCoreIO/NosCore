//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Logging;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using Npgsql;

namespace NosCore.Database
{
    // The parser writes whole tables at once: a batch upsert goes through COPY and one INSERT ... ON CONFLICT
    // instead of one tracked entity per row, with the same result. Tables COPY cannot fill as EF would
    // (shadow or store-computed columns, hierarchies, owned types) keep the tracked path.
    public sealed class BulkDao<TEntity, TDto, TPk>(
        Dao<TEntity, TDto, TPk> tracked,
        Func<DbContext> contextFactory,
        IDaoMapper<TEntity, TDto> mapper,
        ILogger<BulkDao<TEntity, TDto, TPk>> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IDao<TDto, TPk>
        where TEntity : class
        where TPk : struct
    {
        private readonly Lazy<Table?> _table = new(() => Table.For(contextFactory, typeof(TEntity), typeof(TDto)), LazyThreadSafetyMode.PublicationOnly);

        public IEnumerable<TDto> LoadAll() => tracked.LoadAll();

        public IEnumerable<TDto>? Where(Expression<Func<TDto, bool>> predicate) => tracked.Where(predicate);

        public Task<TDto?> FirstOrDefaultAsync(Expression<Func<TDto, bool>> predicate) => tracked.FirstOrDefaultAsync(predicate);

        public Task<TDto?> TryDeleteAsync(TPk dtokey) => tracked.TryDeleteAsync(dtokey);

        public Task<IEnumerable<TDto>?> TryDeleteAsync(IEnumerable<TPk> dtokeys) => tracked.TryDeleteAsync(dtokeys);

        public Task<TDto> TryInsertOrUpdateAsync(TDto dto) => tracked.TryInsertOrUpdateAsync(dto);

        public async Task<bool> TryInsertOrUpdateAsync(IEnumerable<TDto> dtos)
        {
            try
            {
                var list = dtos.ToList();
                if (list.Count == 0)
                {
                    return true;
                }

                var table = _table.Value;
                if (table == null || (!table.KeyIsGenerated && list.Any(table.HasDefaultKey)))
                {
                    return await tracked.TryInsertOrUpdateAsync(list);
                }

                await table.UpsertAsync(contextFactory, list, mapper.ToEntity);
                return true;
            }
            catch (Exception e)
            {
                logger.LogError(e, logLanguage[LogLanguageKey.BULK_WRITE_FAILED], typeof(TEntity).Name);
                return false;
            }
        }

        private sealed class Table(
            string name,
            IReadOnlyList<Column> columns,
            IReadOnlyList<Column> keys,
            PropertyInfo[] dtoKeys,
            string? keySequence)
        {
            public bool KeyIsGenerated => keySequence != null;

            public static Table? For(Func<DbContext> contextFactory, Type entity, Type dto)
            {
                using var context = contextFactory();
                var entityType = context.Model.FindEntityType(entity);
                if (entityType == null || entityType.BaseType != null || entityType.GetDerivedTypes().Any()
                    || entityType.GetNavigations().Any(n => n.TargetEntityType.IsOwned())
                    || entityType.GetComplexProperties().Any()
                    || StoreObjectIdentifier.Create(entityType, StoreObjectType.Table) is not { } table)
                {
                    return null;
                }

                var properties = entityType.GetProperties().ToList();
                var primaryKey = entityType.FindPrimaryKey();
                if (primaryKey == null || properties.Any(p => p.IsShadowProperty() || p.PropertyInfo == null
                        || (!p.IsPrimaryKey() && p.ValueGenerated != ValueGenerated.Never)))
                {
                    return null;
                }

                var dtoKeys = primaryKey.Properties.Select(p => dto.GetProperty(p.Name)).ToArray();
                if (dtoKeys.Any(p => p == null))
                {
                    return null;
                }

                string? keySequence = null;
                if (primaryKey.Properties is [{ ValueGenerated: not ValueGenerated.Never } generated])
                {
                    if (generated.ClrType != typeof(int) && generated.ClrType != typeof(short) && generated.ClrType != typeof(long))
                    {
                        return null;
                    }

                    var qualified = table.Schema == null ? $"\"{table.Name}\"" : $"\"{table.Schema}\".\"{table.Name}\"";
                    keySequence = context.Database
                        .SqlQueryRaw<string>("SELECT pg_get_serial_sequence({0}, {1}) AS \"Value\"", qualified, generated.GetColumnName(table) ?? generated.GetColumnName())
                        .AsEnumerable().FirstOrDefault();
                    if (keySequence == null)
                    {
                        return null;
                    }
                }

                var columns = properties.Select(p => new Column(p, p.GetColumnName(table) ?? p.GetColumnName())).ToList();
                return new Table(
                    table.Schema == null ? $"\"{table.Name}\"" : $"\"{table.Schema}\".\"{table.Name}\"",
                    columns,
                    columns.Where(c => c.Property.IsPrimaryKey()).ToList(),
                    dtoKeys.OfType<PropertyInfo>().ToArray(),
                    keySequence);
            }

            public bool HasDefaultKey(TDto dto) => dtoKeys.All(k => k.GetValue(dto) is not { } value
                || (value.GetType().IsValueType && value.Equals(Activator.CreateInstance(value.GetType()))));

            public async Task UpsertAsync(Func<DbContext> contextFactory, List<TDto> dtos, Func<TDto, TEntity> toEntity)
            {
                await using var context = contextFactory();
                var connection = (NpgsqlConnection)context.Database.GetDbConnection();
                await connection.OpenAsync();
                await using var transaction = await connection.BeginTransactionAsync();

                var fresh = dtos.Where(HasDefaultKey).ToList();
                if (fresh.Count > 0)
                {
                    var ids = new List<long>(fresh.Count);
                    await using (var allocate = new NpgsqlCommand("SELECT nextval(@sequence) FROM generate_series(1, @count)", connection, transaction))
                    {
                        allocate.Parameters.AddWithValue("sequence", keySequence ?? throw new InvalidOperationException());
                        allocate.Parameters.AddWithValue("count", fresh.Count);
                        await using var reader = await allocate.ExecuteReaderAsync();
                        while (await reader.ReadAsync())
                        {
                            ids.Add(reader.GetInt64(0));
                        }
                    }

                    var key = dtoKeys[0];
                    for (var i = 0; i < fresh.Count; i++)
                    {
                        key.SetValue(fresh[i], Convert.ChangeType(ids[i], key.PropertyType));
                    }
                }

                // A key given twice keeps its last row, as successive upserts would.
                var rows = dtos
                    .Select((dto, index) => (Key: string.Join("\u0001", dtoKeys.Select(k => k.GetValue(dto))), Index: index, Entity: toEntity(dto)))
                    .GroupBy(r => r.Key)
                    .Select(g => g.Last())
                    .OrderBy(r => r.Index)
                    .Select(r => r.Entity)
                    .ToList();

                var staging = $"bulk_{Guid.NewGuid():N}";
                var columnList = string.Join(", ", columns.Select(c => c.Quoted));
                await using (var create = new NpgsqlCommand($"CREATE TEMP TABLE \"{staging}\" ON COMMIT DROP AS SELECT {columnList} FROM {name} WITH NO DATA", connection, transaction))
                {
                    await create.ExecuteNonQueryAsync();
                }

                await using (var importer = await connection.BeginBinaryImportAsync($"COPY \"{staging}\" ({columnList}) FROM STDIN (FORMAT BINARY)"))
                {
                    foreach (var row in rows)
                    {
                        await importer.StartRowAsync();
                        foreach (var column in columns)
                        {
                            await column.WriteAsync(importer, row);
                        }
                    }

                    await importer.CompleteAsync();
                }

                var updates = columns.Except(keys).Select(c => $"{c.Quoted} = EXCLUDED.{c.Quoted}").ToList();
                var conflict = updates.Count == 0 ? "DO NOTHING" : $"DO UPDATE SET {string.Join(", ", updates)}";
                await using (var merge = new NpgsqlCommand(
                    $"INSERT INTO {name} ({columnList}) SELECT {columnList} FROM \"{staging}\" ON CONFLICT ({string.Join(", ", keys.Select(k => k.Quoted))}) {conflict}",
                    connection, transaction))
                {
                    merge.CommandTimeout = 0;
                    await merge.ExecuteNonQueryAsync();
                }

                await transaction.CommitAsync();
            }
        }

        private sealed class Column(IProperty property, string name)
        {
            private readonly IClrPropertyGetter _getter = property.GetGetter();
            private readonly Microsoft.EntityFrameworkCore.Storage.RelationalTypeMapping _mapping = property.GetRelationalTypeMapping();

            public IProperty Property => property;

            public string Quoted { get; } = $"\"{name}\"";

            public Task WriteAsync(NpgsqlBinaryImporter importer, object entity)
            {
                var value = _getter.GetClrValueUsingContainingEntity(entity);
                if (value != null && _mapping.Converter != null)
                {
                    value = _mapping.Converter.ConvertToProvider(value);
                }

                return value == null ? importer.WriteNullAsync() : importer.WriteAsync(value, _mapping.StoreType);
            }
        }
    }
}
