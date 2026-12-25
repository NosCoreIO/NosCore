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
    // home), re-planning when the goal changed or the path ran out. The walker covers
    // `speed / 3` cells a second, the pace monsters keep on the official server, and the
    // `mv` it sends carries that speed. The path starts at the first step, not at the cell
    // the entity stands on, and the last `cellsToLeave` cells of it are never entered (a
    // chaser stops beside its target). Returns whether the entity is still on its way: no
    // path, nothing left to walk or a blocked cell means it stays put.
    Task<bool> StepTowardAsync(INonPlayableEntity entity, short goalX, short goalY, int cellsToLeave, byte speed);
}

public sealed class ChasePathService(IPathfindingService pathfindingService, IClock clock) : IChasePathService, ISingletonService
{
    private static readonly Duration UnreachableRetry = Duration.FromSeconds(2);
    private const double MillisecondsPerCellAtSpeedOne = 3000;

    private static readonly Duration CatchUpLimit = Duration.FromSeconds(1);

    public static Duration PerCell(byte speed) => Duration.FromMilliseconds(MillisecondsPerCellAtSpeedOne / speed);

    // A walker that stood still is not owed the time it stood: it may only catch up a second, or the
    // one cell that takes a slower walker longer.
    public static Instant WalkingSince(Instant lastStepAt, Instant now, Duration pace) =>
        Instant.Max(lastStepAt, now - Duration.Max(CatchUpLimit, pace));

    public async Task<bool> StepTowardAsync(INonPlayableEntity entity, short goalX, short goalY, int cellsToLeave, byte speed)
    {
        var map = entity.MapInstance;
        if (map == null || speed == 0) return false;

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
            var paceFrom = cache is { Unreachable: false } ? cache.LastStepAt : Instant.MinValue;
            cache = path.Count == 0
                ? new CachedPath(goalX, goalY, path, now, true)
                : new CachedPath(goalX, goalY, path, paceFrom, false);
            entity.ChasePath = cache;
        }

        var pace = PerCell(speed);
        var from = WalkingSince(cache.LastStepAt, now, pace);
        var cellsLeft = cache.Path.Count - cellsToLeave;
        if (cellsLeft <= 0) return false;

        var stepCount = Math.Min(cellsLeft, (int)((now - from) / pace));
        if (stepCount <= 0) return true;

        var dest = cache.Path[stepCount - 1];
        cache.Path.RemoveRange(0, stepCount);
        entity.ChasePath = cache with { LastStepAt = from + pace * stepCount };

        if (!map.Map.IsWalkable((short)dest.Item1, (short)dest.Item2)) return false;

        entity.PositionX = (short)dest.Item1;
        entity.PositionY = (short)dest.Item2;
        var move = entity.GenerateMove(entity.PositionX, entity.PositionY);
        move.Speed = speed;
        await map.SendPacketAsync(move);
        return true;
    }
}
