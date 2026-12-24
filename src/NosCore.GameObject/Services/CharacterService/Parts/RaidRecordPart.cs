//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.RaidService;

namespace NosCore.GameObject.Services.CharacterService.Parts;

public class RaidRecordPart(IDao<RaidWinDto, Guid> raidWinDao, IDao<RaidHelpDto, Guid> raidHelpDao) : ICharacterPart
{
    public int Order => 520;

    public async Task LoadAsync(PlayerComponentBundle player)
    {
        player.RaidWins = (await StoredWinsAsync(player.CharacterId)).ToImmutableDictionary(w => w.RaidId, w => new RaidWins(w.LastWonAt, w.Wins));
        player.RaidHelps = (await StoredHelpsAsync(player.CharacterId)).ToImmutableDictionary(h => h.RaidId, h => h.HelpedAt);
    }

    public async Task SaveAsync(PlayerComponentBundle player)
    {
        if (player.RaidWins is { Count: > 0 } wins)
        {
            await SaveWinsAsync(player.CharacterId, wins);
        }

        if (player.RaidHelps is { Count: > 0 } helps)
        {
            await SaveHelpsAsync(player.CharacterId, helps);
        }
    }

    private async Task SaveWinsAsync(long characterId, ImmutableDictionary<short, RaidWins> wins)
    {
        var stored = (await StoredWinsAsync(characterId)).ToDictionary(w => w.RaidId);
        var changed = new List<RaidWinDto>();
        foreach (var (raidId, won) in wins)
        {
            var row = stored.GetValueOrDefault(raidId) ?? new RaidWinDto { Id = Guid.NewGuid(), CharacterId = characterId, RaidId = raidId };
            if (row.Wins == won.Count && row.LastWonAt == won.LastWonAt)
            {
                continue;
            }

            row.Wins = won.Count;
            row.LastWonAt = won.LastWonAt;
            changed.Add(row);
        }

        if (changed.Count > 0)
        {
            await raidWinDao.TryInsertOrUpdateAsync(changed).OrFailAsync("RaidWin upsert");
        }
    }

    private async Task SaveHelpsAsync(long characterId, ImmutableDictionary<short, Instant> helps)
    {
        var stored = (await StoredHelpsAsync(characterId)).ToDictionary(h => h.RaidId);
        var changed = new List<RaidHelpDto>();
        foreach (var (raidId, helpedAt) in helps)
        {
            var row = stored.GetValueOrDefault(raidId) ?? new RaidHelpDto { Id = Guid.NewGuid(), CharacterId = characterId, RaidId = raidId };
            if (row.HelpedAt == helpedAt)
            {
                continue;
            }

            row.HelpedAt = helpedAt;
            changed.Add(row);
        }

        if (changed.Count > 0)
        {
            await raidHelpDao.TryInsertOrUpdateAsync(changed).OrFailAsync("RaidHelp upsert");
        }
    }

    private Task<List<RaidWinDto>> StoredWinsAsync(long characterId) =>
        raidWinDao.Where(w => w.CharacterId == characterId).ToListAsync();

    private Task<List<RaidHelpDto>> StoredHelpsAsync(long characterId) =>
        raidHelpDao.Where(h => h.CharacterId == characterId).ToListAsync();
}
