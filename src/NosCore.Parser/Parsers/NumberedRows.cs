//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao;
using NosCore.Dao.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers
{
    // Tables the parser numbers from 1 on every run: rows past the new set would outlive a rerun.
    public static class NumberedRows
    {
        public static async Task ReplaceAsync<TDto, TKey>(IDao<TDto, TKey> dao, IReadOnlyCollection<TDto> rows,
            Func<TDto, TKey> key) where TKey : notnull
        {
            var kept = rows.Select(key).ToHashSet();
            var stale = (await dao.LoadAllAsync()).Select(key).Where(k => !kept.Contains(k)).ToList();
            if (stale.Count > 0)
            {
                await dao.TryDeleteAsync(stale).OrThrowAsync();
            }

            await dao.TryInsertOrUpdateAsync(rows).OrThrowAsync();
        }
    }
}
