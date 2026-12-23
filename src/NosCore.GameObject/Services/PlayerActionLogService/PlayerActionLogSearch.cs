//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.PlayerActionLogService
{
    public sealed class PlayerActionLogSearch(IDao<PlayerActionLogDto, long> playerActionLogDao,
            IDao<CharacterDto, long> characterDao)
        : IPlayerActionLogSearch
    {
        public const int DefaultPageSize = 100;
        public const int MaxPageSize = 1000;

        public async Task<IReadOnlyList<PlayerActionLogEntry>> SearchAsync(PlayerActionLogFilter filter)
        {
            var query = playerActionLogDao.Where(_ => true);
            if (filter.CharacterId is { } characterId)
            {
                query = query.Where(a => a.CharacterId == characterId || a.OtherCharacterId == characterId);
            }

            if (filter.CharacterName is { } name)
            {
                var ids = (await characterDao.Where(c => c.Name == name).ToListAsync())
                    .Select(c => c.CharacterId).ToList();
                query = query.Where(a => ids.Contains(a.CharacterId)
                    || (a.OtherCharacterId != null && ids.Contains(a.OtherCharacterId.Value)));
            }

            if (filter.From is { } from)
            {
                query = query.Where(a => a.Time >= from);
            }

            if (filter.To is { } to)
            {
                query = query.Where(a => a.Time < to);
            }

            if (filter.Types is { Count: > 0 } types)
            {
                var wanted = types.ToList();
                query = query.Where(a => wanted.Contains(a.PlayerActionType));
            }

            if (filter.ItemVNum is { } vnum)
            {
                query = query.Where(a => a.ItemVNum == vnum);
            }

            if (filter.ItemInstanceId is { } instanceId)
            {
                query = query.Where(a => a.ItemInstanceId == instanceId);
            }

            var rows = await query
                .OrderByDescending(a => a.Time)
                .ThenByDescending(a => a.PlayerActionLogId)
                .Skip(Math.Max(filter.Skip, 0))
                .Take(Math.Clamp(filter.Take, 1, MaxPageSize))
                .ToListAsync();

            var characterIds = rows
                .SelectMany(a => a.OtherCharacterId is { } other ? [a.CharacterId, other] : new[] { a.CharacterId })
                .Distinct()
                .ToList();
            var names = (await characterDao.Where(c => characterIds.Contains(c.CharacterId)).ToListAsync())
                .ToDictionary(c => c.CharacterId, c => c.Name);

            return rows.Select(a => new PlayerActionLogEntry(a, names.GetValueOrDefault(a.CharacterId),
                    a.OtherCharacterId is { } other ? names.GetValueOrDefault(other) : null))
                .ToList();
        }
    }
}
