//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NosCore.Packets.Enumerations;
using NosCore.Database.Entities;
using NosCore.Shared.Enumerations;

namespace NosCore.Database
{
    // Maximum MP and HP recovery used to be stored under each other's number.
    public static class CellonOptionNumbers
    {
        public const string RenumberingMigration = "20261224045025_PerfectionStonesAndCellonNumbers";

        // At every cellon level the HP recovery is below this many points per level and the maximum MP above.
        private const int MostRecoveryPerLevel = 20;

        public static async Task RenumberCellonOptionsAsync(this DbContext context, CancellationToken cancellationToken = default)
        {
            var history = context.GetService<IHistoryRepository>();
            if (!await history.ExistsAsync(cancellationToken))
            {
                return;
            }

            var applied = (await history.GetAppliedMigrationsAsync(cancellationToken)).Select(r => r.MigrationId).ToList();
            if (applied.Count == 0 || applied.Contains(RenumberingMigration))
            {
                return;
            }

            await context.Set<EquipmentOption>()
                .Where(o => o.Type == (byte)CellonType.Mp || o.Type == (byte)CellonType.HpRecovery)
                .Where(o => o.WearableInstance.Item.EquipmentSlot == EquipmentType.Necklace
                    || o.WearableInstance.Item.EquipmentSlot == EquipmentType.Ring
                    || o.WearableInstance.Item.EquipmentSlot == EquipmentType.Bracelet)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Type,
                    o => o.Value > o.Level * MostRecoveryPerLevel ? (byte)CellonType.Mp : (byte)CellonType.HpRecovery), cancellationToken);
        }
    }
}
