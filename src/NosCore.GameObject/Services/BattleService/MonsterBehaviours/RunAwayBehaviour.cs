//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.Networking;
using NosCore.PathFinder.Interfaces;

namespace NosCore.GameObject.Services.BattleService.MonsterBehaviours;

// An entity under a Run Away buff (type 40 subtype 41) neither attacks nor chases while it lasts:
// it keeps its aggro target and steps away from it instead, at the pace of a chase, each cell the
// walkable neighbour that puts the most distance between the two. A cornered entity stays where it is.
public sealed class RunAwayBehaviour(IBuffService buffService, IHeuristic distanceCalculator, IClock clock) : IMonsterBehaviour
{
    public int Order => 700;

    public async ValueTask<BehaviourOutcome> RunAsync(INonPlayableEntity entity, IAliveEntity? target)
    {
        if (target == null || !buffService.HasEffect(entity, BCardEffect.SpecialActionsRunAway))
        {
            return BehaviourOutcome.PassOn(target);
        }

        await RunAwayAsync(entity, target);
        return BehaviourOutcome.Driven;
    }

    private async Task RunAwayAsync(INonPlayableEntity entity, IAliveEntity from)
    {
        entity.ChasePath = null;
        var map = entity.MapInstance;
        if (map == null || entity.Speed == 0 || !entity.NpcMonster.CanWalk || entity.IsLed()) return;

        var speed = ChaseBehaviour.ChaseSpeed(entity.Speed);
        var pace = ChasePathService.PerCell(speed);
        var now = clock.GetCurrentInstant();
        var movedAt = Instant.Max(entity.LastMove, now - ChasePathService.CatchUpLimit);
        var steps = (int)((now - movedAt) / pace);
        if (steps <= 0) return;

        entity.LastMove = movedAt + pace * steps;
        var x = entity.PositionX;
        var y = entity.PositionY;
        var distance = DistanceFrom(from, x, y);
        for (var step = 0; step < steps; step++)
        {
            var moved = false;
            var (bestX, bestY) = (x, y);
            for (var dx = -1; dx <= 1; dx++)
            {
                for (var dy = -1; dy <= 1; dy++)
                {
                    var nx = (short)(x + dx);
                    var ny = (short)(y + dy);
                    if ((dx == 0 && dy == 0) || !map.Map.IsWalkable(nx, ny)) continue;
                    // A diagonal step may not cut the corner of a blocked cell.
                    if (dx != 0 && dy != 0 && (!map.Map.IsWalkable(nx, y) || !map.Map.IsWalkable(x, ny))) continue;

                    var d = DistanceFrom(from, nx, ny);
                    if (d <= distance) continue;
                    distance = d;
                    (bestX, bestY) = (nx, ny);
                    moved = true;
                }
            }

            if (!moved) break;
            (x, y) = (bestX, bestY);
        }

        if (x == entity.PositionX && y == entity.PositionY) return;

        entity.PositionX = x;
        entity.PositionY = y;
        var move = entity.GenerateMove(x, y);
        move.Speed = speed;
        await map.SendPacketAsync(move);
    }

    private double DistanceFrom(IAliveEntity from, short x, short y) =>
        distanceCalculator.GetDistance((x, y), (from.PositionX, from.PositionY));
}
