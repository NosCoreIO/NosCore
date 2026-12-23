//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NosCore.Database.Entities;

namespace NosCore.Database
{
    // Runs before the migration that allows one warehouse of a type per owner and one item per slot, which
    // refuses a database that breaks either. Only the columns that migration already knows are touched.
    public static class WarehouseDuplicates
    {
        public const string UniqueSlotsMigration = "20261222233120_WarehouseWritesWithTheCharacter";

        public static async Task SeparateWarehouseDuplicatesAsync(this DbContext context, CancellationToken cancellationToken = default)
        {
            var history = context.GetService<IHistoryRepository>();
            if (!await history.ExistsAsync(cancellationToken))
            {
                return;
            }

            var applied = (await history.GetAppliedMigrationsAsync(cancellationToken)).Select(r => r.MigrationId).ToList();
            if (applied.Count == 0 || applied.Contains(UniqueSlotsMigration))
            {
                return;
            }

            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            await MergeWarehousesAsync(context, cancellationToken);
            await SpreadSharedSlotsAsync(context, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        private static async Task MergeWarehousesAsync(DbContext context, CancellationToken cancellationToken)
        {
            var warehouses = await context.Set<Warehouse>()
                .Where(w => w.CharacterId != null || w.FamilyId != null)
                .Select(w => new { w.Id, w.CharacterId, w.FamilyId, w.Type })
                .ToListAsync(cancellationToken);
            var sameOwner = warehouses.GroupBy(w => (w.CharacterId, w.FamilyId, w.Type)).Where(g => g.Count() > 1);
            foreach (var copies in sameOwner)
            {
                var ids = copies.Select(w => w.Id).Order().ToList();
                var kept = ids[0];
                var emptied = ids.Skip(1).ToList();
                await context.Set<WarehouseItem>().Where(i => emptied.Contains(i.WarehouseId))
                    .ExecuteUpdateAsync(s => s.SetProperty(i => i.WarehouseId, kept), cancellationToken);
                await context.Set<Warehouse>().Where(w => emptied.Contains(w.Id)).ExecuteDeleteAsync(cancellationToken);
            }
        }

        private static async Task SpreadSharedSlotsAsync(DbContext context, CancellationToken cancellationToken)
        {
            var items = await context.Set<WarehouseItem>()
                .Select(i => new { i.Id, i.WarehouseId, i.Slot })
                .ToListAsync(cancellationToken);
            foreach (var warehouse in items.GroupBy(i => i.WarehouseId))
            {
                var taken = new HashSet<short>(warehouse.Select(i => i.Slot));
                var extras = warehouse.GroupBy(i => i.Slot).OrderBy(g => g.Key)
                    .SelectMany(shared => shared.OrderBy(i => i.Id).Skip(1));
                foreach (var id in extras.Select(i => i.Id))
                {
                    var free = Enumerable.Range(0, short.MaxValue).Select(Convert.ToInt16).First(s => !taken.Contains(s));
                    taken.Add(free);
                    await context.Set<WarehouseItem>().Where(i => i.Id == id)
                        .ExecuteUpdateAsync(s => s.SetProperty(i => i.Slot, free), cancellationToken);
                }
            }
        }
    }
}
