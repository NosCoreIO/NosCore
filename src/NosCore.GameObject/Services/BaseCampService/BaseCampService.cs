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
using Microsoft.Extensions.Options;
using NodaTime;
using NosCore.Core.Configuration;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceAccessService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.BaseCampService;

// Each side may keep one base camp per channel, planted with its flag anywhere in Glacernon.
// Its players can teleport to it once it is built; its enemies can tear it down.
public sealed class BaseCampService(IClock clock, ISessionRegistry sessionRegistry,
    IMapInstanceAccessorService mapInstanceAccessorService, INpcMonsterCatalog npcMonsters,
    IAggroService aggroService, IDao<BaseCampDto, Guid> campDao, IOptions<WorldConfiguration> worldConfiguration)
    : IBaseCampService, ISingletonService
{
    public static readonly Duration ConstructionTime = Duration.FromMinutes(30);

    private readonly Lock _lock = new();
    private readonly Dictionary<FactionType, Camp> _camps = new();
    private readonly Dictionary<FactionType, Planned> _planned = new();

    public bool HasCamp(FactionType faction)
    {
        lock (_lock)
        {
            return _camps.ContainsKey(faction) || _planned.ContainsKey(faction);
        }
    }

    public (Guid MapInstanceId, short X, short Y)? FinishedCamp(FactionType faction)
    {
        var now = clock.GetCurrentInstant();
        lock (_lock)
        {
            return _camps.TryGetValue(faction, out var camp) && camp.BuiltAt <= now
                ? (camp.MapInstanceId, camp.X, camp.Y)
                : null;
        }
    }

    public BaseCampDto? Plan(PlayerComponentBundle builder, short campVNum)
    {
        if (builder.MapInstance is not { } map || npcMonsters.GetNpcMonster(campVNum) == null)
        {
            return null;
        }

        lock (_lock)
        {
            var row = _camps.TryGetValue(builder.Faction, out var standing) ? standing.RowId : Guid.NewGuid();
            if (!_planned.TryAdd(builder.Faction, new Planned(row)))
            {
                return null;
            }

            return new BaseCampDto
            {
                Id = row,
                ServerId = worldConfiguration.Value.ServerId,
                Faction = builder.Faction,
                MonsterVNum = campVNum,
                MapId = map.Map.MapId,
                MapX = builder.PositionX,
                MapY = builder.PositionY,
                BuiltAt = clock.GetCurrentInstant() + ConstructionTime,
            };
        }
    }

    public async Task<bool> StoreAsync(BaseCampDto plan) => !worldConfiguration.Value.Act4Channel
        || await MapExecutor.StepAwayAsync(() => campDao.TryInsertOrUpdateAsync(plan)) != null;

    public async Task BuildAsync(BaseCampDto plan)
    {
        if (Raise(plan) is not var (map, building, replaced))
        {
            return;
        }

        if (replaced != null)
        {
            await TearDownAsync(replaced);
        }

        await map.SendPacketAsync(building.GenerateIn());
        var message = plan.Faction == FactionType.Angel ? Game18NConstString.AngelCampBuilt : Game18NConstString.DevilCampBuilt;
        await Task.WhenAll(Act4Players().Select(p => p.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, message))));
    }

    public async Task EndPlanAsync(BaseCampDto plan)
    {
        lock (_lock)
        {
            if (!_planned.Remove(plan.Faction, out var planned) || !planned.CampFell || _camps.ContainsKey(plan.Faction))
            {
                return;
            }
        }

        await DeleteAsync(plan.Id);
    }

    public async Task RestoreAsync()
    {
        if (!worldConfiguration.Value.Act4Channel)
        {
            return;
        }

        var serverId = worldConfiguration.Value.ServerId;
        foreach (var row in await campDao.Where(c => c.ServerId == serverId).ToListAsync())
        {
            Raise(row);
        }
    }

    public async Task<bool> CampFellAsync(MonsterComponentBundle monster)
    {
        Camp fallen;
        lock (_lock)
        {
            var standing = _camps.FirstOrDefault(c => c.Value.MapInstanceId == monster.MapInstance.MapInstanceId
                && c.Value.MonsterId == monster.VisualId);
            if (standing.Value == null)
            {
                return false;
            }

            fallen = standing.Value;
            _camps.Remove(standing.Key);
            if (_planned.TryGetValue(standing.Key, out var planned) && planned.RowId == fallen.RowId)
            {
                // The camp being planted is stored in the same row, so what becomes of it is known once that ends.
                planned.CampFell = true;
                return true;
            }
        }

        await DeleteAsync(fallen.RowId);
        return true;
    }

    private Task DeleteAsync(Guid row) => worldConfiguration.Value.Act4Channel
        ? MapExecutor.StepAwayAsync(() => campDao.TryDeleteAsync(row).OrThrowAsync())
        : Task.CompletedTask;

    private (MapInstance Map, MonsterComponentBundle Building, Camp? Replaced)? Raise(BaseCampDto plan)
    {
        if (mapInstanceAccessorService.GetBaseMapById(plan.MapId) is not { } map
            || npcMonsters.GetNpcMonster(plan.MonsterVNum) is not { } campMonster)
        {
            return null;
        }

        var building = map.SpawnMonster(campMonster, plan.MapX, plan.MapY, false, false);
        building.Faction = plan.Faction;
        Camp? replaced;
        lock (_lock)
        {
            _camps.TryGetValue(plan.Faction, out replaced);
            _camps[plan.Faction] = new Camp(plan.Id, map.MapInstanceId, building.VisualId, plan.MapX, plan.MapY, plan.BuiltAt);
        }

        return (map, building, replaced);
    }

    private async Task TearDownAsync(Camp camp)
    {
        if (mapInstanceAccessorService.GetMapInstance(camp.MapInstanceId) is not { } map
            || map.GetMonsterById((int)camp.MonsterId) is not { IsAlive: true } building)
        {
            return;
        }

        building.IsAlive = false;
        aggroService.Clear(building);
        await map.SendPacketAsync(new OutPacket { VisualType = VisualType.Monster, VisualId = building.VisualId });
    }

    private IEnumerable<PlayerComponentBundle> Act4Players() => sessionRegistry.GetCharacters(p => p.MapInstance is { IsAct4: true });

    // A side's camp from the moment its flag is used until it stands or could not be paid for.
    private sealed class Planned(Guid rowId)
    {
        public Guid RowId { get; } = rowId;

        public bool CampFell { get; set; }
    }

    private sealed record Camp(Guid RowId, Guid MapInstanceId, long MonsterId, short X, short Y, Instant BuiltAt);
}
