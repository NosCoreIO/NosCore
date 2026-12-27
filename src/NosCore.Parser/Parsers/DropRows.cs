//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.StaticEntities;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers
{
    public static class DropRows
    {
        // Brings the stored rows in line with the parsed ones in place, so a rerun neither keeps stale drops
        // nor spends new ids. The same item can stand in a list more than once, with a lower chance for a
        // larger amount, so the rows of one item pair up in their order.
        public static async Task SyncAsync(IDao<DropDto, short> dropDao, IEnumerable<DropDto> stored, IEnumerable<DropDto> drops)
        {
            var storedRows = stored.OrderBy(s => s.DropId).ToLookup(s => (s.MonsterVNum, s.MapTypeId, s.MapId, s.VNum));
            var kept = new HashSet<short>();
            var changed = new List<DropDto>();
            foreach (var group in drops.GroupBy(s => (s.MonsterVNum, s.MapTypeId, s.MapId, s.VNum)))
            {
                var rows = storedRows[group.Key].ToList();
                foreach (var (drop, index) in group.Select((drop, index) => (drop, index)))
                {
                    if (index >= rows.Count)
                    {
                        changed.Add(drop);
                        continue;
                    }

                    var row = rows[index];
                    kept.Add(row.DropId);
                    if ((row.Amount, row.DropChance) != (drop.Amount, drop.DropChance))
                    {
                        row.Amount = drop.Amount;
                        row.DropChance = drop.DropChance;
                        changed.Add(row);
                    }
                }
            }

            await dropDao.TryDeleteAsync(storedRows.SelectMany(s => s).Where(s => !kept.Contains(s.DropId)).Select(s => s.DropId).ToList()).OrThrowAsync();
            await dropDao.TryInsertOrUpdateAsync(changed).OrThrowAsync();
        }
    }
}
