//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using System;

namespace NosCore.GameObject.Services.MovementService;

public interface IWalkService
{
    // Charges the step from the character's current cell to (x, y) against its walking
    // allowance, at its own speed unless another is given. The caller moves the character once
    // this returns true.
    bool TryStep(PlayerComponentBundle character, short x, short y, byte? speed = null);

    // Same for a mate or an escort, which the player's client walks one step after the other.
    bool TryStep(IWalkedEntity entity, short x, short y);
}

public sealed class WalkService(IClock clock) : IWalkService
{
    public bool TryStep(PlayerComponentBundle character, short x, short y, byte? speed = null)
    {
        var now = clock.GetCurrentInstant();
        if (OwedAfterStep(character, x, y, speed ?? character.Speed, character.WalkMillisecondsOwed, now - character.LastMove,
            character.MapInstance.Map.IsWalkable) is not { } owed)
        {
            return false;
        }

        character.WalkMillisecondsOwed = owed;
        character.LastMove = now;
        return true;
    }

    public bool TryStep(IWalkedEntity entity, short x, short y)
    {
        var now = clock.GetCurrentInstant();
        if (OwedAfterStep(entity, x, y, entity.Speed, entity.WalkMillisecondsOwed, now - entity.LastMove,
            entity.MapInstance.Map.IsWalkableForMate) is not { } owed)
        {
            return false;
        }

        entity.WalkMillisecondsOwed = owed;
        entity.LastMove = now;
        return true;
    }

    private static double? OwedAfterStep(IAliveEntity walker, short x, short y, byte speed, double owedBefore, Duration elapsed,
        Func<short, short, bool> isWalkable)
    {
        if (!isWalkable(x, y))
        {
            return null;
        }

        var cells = WalkPath.Steps(walker.PositionX, walker.PositionY, x, y);
        var cost = WalkAllowance.Cost(cells, speed);
        var owed = WalkAllowance.OwedAfter(owedBefore, elapsed.TotalMilliseconds, cost);
        return WalkAllowance.IsAffordable(owed, cost, speed, walker.MapInstance.PlayersCompete)
            && WalkPath.Exists(walker.PositionX, walker.PositionY, x, y, isWalkable)
                ? owed
                : null;
    }
}
