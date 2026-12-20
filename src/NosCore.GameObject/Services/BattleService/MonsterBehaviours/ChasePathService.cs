//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Core.Observability;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.MovementService;
using NosCore.GameObject.Services.PathfindingService;
using NosCore.Networking;

namespace NosCore.GameObject.Services.BattleService.MonsterBehaviours;

public interface IChasePathService
{
    // Walks a cached JPS path toward the goal (a target's cell, or the spawn cell to go
    // home), re-planning when the goal changed or the path ran out. Consumes `Speed / 2`
    // cells per tick: the 400ms life-loop cadence is already the rate limit. The path
    // starts at the first step, not at the cell the entity stands on, and the last
    // `cellsToLeave` cells of it are never entered (a chaser stops beside its target).
    // Returns whether the entity moved; no path or a blocked cell just means it stays put.
    Task<bool> StepTowardAsync(INonPlayableEntity entity, short goalX, short goalY, int cellsToLeave);
}

public sealed class ChasePathService(IPathfindingService pathfindingService, IClock clock) : IChasePathService, ISingletonService
{
    private static readonly Duration UnreachableRetry = Duration.FromSeconds(2);

    public async Task<bool> StepTowardAsync(INonPlayableEntity entity, short goalX, short goalY, int cellsToLeave)
    {
        var map = entity.MapInstance;
        if (map == null || entity.Speed == 0) return false;

        var cache = entity.ChasePath;
        var now = clock.GetCurrentInstant();

        // A goal the last search found no way to is searched for again only after a pause; a
        // target out of reach would otherwise cost a full search on every tick.
        if (cache is { Unreachable: true } && now - cache.LastStepAt < UnreachableRetry)
        {
            return false;
        }

        var goalMoved = cache == null || cache.TargetX != goalX || cache.TargetY != goalY;
        // A path cached before the entity was moved elsewhere (a respawn) no longer starts next to it.
        var leftPath = cache is { Path.Count: > 0 }
            && WalkPath.Steps(cache.Path[0].Item1, cache.Path[0].Item2, entity.PositionX, entity.PositionY) > 1;

        if (cache == null || goalMoved || leftPath || cache.Path.Count == 0)
        {
            var pathfinder = pathfindingService.ForMap(map.Map);
            var started = Stopwatch.GetTimestamp();
            var path = pathfinder.FindPath(
                    (entity.PositionX, entity.PositionY),
                    (goalX, goalY))
                .ToList();
            NosCoreMetrics.PathSearchDuration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            NosCoreMetrics.PathSearches.Add(1, new KeyValuePair<string, object?>("found", path.Count > 0));
            cache = new CachedPath(goalX, goalY, path, now, path.Count == 0);
            entity.ChasePath = cache;
        }

        var stepCount = Math.Min(cache.Path.Count - cellsToLeave, Math.Max(1, entity.Speed / 2));
        if (stepCount <= 0) return false;

        var dest = cache.Path[stepCount - 1];
        cache.Path.RemoveRange(0, stepCount);
        entity.ChasePath = cache with { LastStepAt = clock.GetCurrentInstant() };

        if (!map.Map.IsWalkable((short)dest.Item1, (short)dest.Item2)) return false;

        entity.PositionX = (short)dest.Item1;
        entity.PositionY = (short)dest.Item2;
        await map.SendPacketAsync(entity.GenerateMove(entity.PositionX, entity.PositionY));
        return true;
    }
}
