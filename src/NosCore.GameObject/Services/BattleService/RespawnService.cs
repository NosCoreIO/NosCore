//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.GameObject.Ecs;
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.MapInstanceAccessService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.BattleService;

public sealed class RespawnService(
    List<MapTypeMapDto> mapTypeMaps,
    List<MapTypeDto> mapTypes,
    List<RespawnMapTypeDto> respawnMapTypes,
    IMapInstanceAccessorService mapInstances,
    IRandomProvider random) : IRespawnService, ISingletonService
{
    private const int SpawnJitter = 5;

    public RespawnType? ResolveRespawnMapTypeId(short mapId)
    {
        var mapTypeIds = mapTypeMaps.Where(m => m.MapId == mapId).Select(m => m.MapTypeId).ToList();
        if (mapTypeIds.Count == 0) return null;
        return mapTypes.Where(t => mapTypeIds.Contains(t.MapTypeId))
            .Select(t => t.RespawnMapTypeId)
            .FirstOrDefault(id => id.HasValue);
    }

    public RespawnType? ResolveRevivalMapTypeId(PlayerComponentBundle character)
    {
        if (character.MapInstance is { IsAct4: true })
        {
            switch (character.Faction)
            {
                case FactionType.Angel:
                    return RespawnType.Act4Angel;
                case FactionType.Demon:
                    return RespawnType.Act4Demon;
            }
        }

        return ResolveRespawnMapTypeId(character.MapId);
    }

    public (short MapId, short X, short Y) GetRespawnLocation(PlayerComponentBundle character, RespawnType? respawnMapTypeId)
    {
        respawnMapTypeId ??= RespawnType.DefaultAct1;

        var saved = character.Respawns.FirstOrDefault(r => r.RespawnMapTypeId == respawnMapTypeId);
        return saved == null ? GetDefaultLocation(respawnMapTypeId.Value) : GetCellAround(saved.MapId, saved.X, saved.Y);
    }

    public (short MapId, short X, short Y) GetDefaultLocation(RespawnType respawnMapTypeId)
    {
        var catalog = respawnMapTypes.FirstOrDefault(r => r.RespawnMapTypeId == respawnMapTypeId)
                      ?? respawnMapTypes.FirstOrDefault(r => r.RespawnMapTypeId == RespawnType.DefaultAct1);
        return GetCellAround(catalog?.MapId ?? 1, catalog?.DefaultX ?? 80, catalog?.DefaultY ?? 116);
    }

    public (short MapId, short X, short Y) GetCellAround(short mapId, short baseX, short baseY)
    {
        const short side = 2 * SpawnJitter + 1;
        var cell = mapInstances.GetBaseMapById(mapId)?.Map
            .RandomWalkableCell(random, (short)(baseX - SpawnJitter), (short)(baseY - SpawnJitter), side, side);
        return (mapId, cell?.X ?? baseX, cell?.Y ?? baseY);
    }

    public bool SetRespawnPoint(PlayerComponentBundle character, short mapId, short x, short y)
    {
        var respawnMapTypeId = ResolveRespawnMapTypeId(mapId);
        if (!respawnMapTypeId.HasValue) return false;

        Upsert(character, respawnMapTypeId.Value, mapId, x, y);
        return true;
    }

    public (short MapId, short X, short Y)? GetReturnPoint(PlayerComponentBundle character, short mapId)
    {
        var returnMapTypeId = ResolveReturnMapTypeId(mapId);
        var saved = character.Respawns.FirstOrDefault(r => r.RespawnMapTypeId == returnMapTypeId);
        return saved == null ? null : (saved.MapId, saved.X, saved.Y);
    }

    public bool HasReturnPoint(PlayerComponentBundle character) =>
        character.Respawns.Any(r => IsReturnType(r.RespawnMapTypeId));

    // A character holds one point of return: saving one, or taking one a team mate shares, replaces the
    // last even when it lay in another group.
    public void SetReturnPoint(PlayerComponentBundle character, short mapId, short x, short y)
    {
        var returnMapTypeId = ResolveReturnMapTypeId(mapId);
        var held = character.Respawns.Where(r => IsReturnType(r.RespawnMapTypeId)).ToList();
        if (held.Count == 0)
        {
            Upsert(character, returnMapTypeId, mapId, x, y);
            return;
        }

        // Rows are only ever upserted, so an older point of another group is overwritten, not removed.
        foreach (var row in held)
        {
            row.RespawnMapTypeId = returnMapTypeId;
            row.MapId = mapId;
            row.X = x;
            row.Y = y;
        }
    }

    private bool IsReturnType(RespawnType respawnMapTypeId) =>
        respawnMapTypeId == RespawnType.ReturnAct1 || mapTypes.Any(t => t.ReturnMapTypeId == respawnMapTypeId);

    // Same fallback as the place of revival: a map without a return group counts as Act 1.
    private RespawnType ResolveReturnMapTypeId(short mapId)
    {
        var mapTypeIds = mapTypeMaps.Where(m => m.MapId == mapId).Select(m => m.MapTypeId).ToList();
        return mapTypes.Where(t => mapTypeIds.Contains(t.MapTypeId))
            .Select(t => t.ReturnMapTypeId)
            .FirstOrDefault(id => id.HasValue) ?? RespawnType.ReturnAct1;
    }

    private static void Upsert(PlayerComponentBundle character, RespawnType respawnMapTypeId, short mapId, short x, short y)
    {
        var existing = character.Respawns.FirstOrDefault(r => r.RespawnMapTypeId == respawnMapTypeId);
        if (existing == null)
        {
            character.Respawns.Add(new RespawnDto
            {
                CharacterId = character.CharacterId,
                MapId = mapId,
                X = x,
                Y = y,
                RespawnMapTypeId = respawnMapTypeId,
            });
        }
        else
        {
            existing.MapId = mapId;
            existing.X = x;
            existing.Y = y;
        }
    }
}
