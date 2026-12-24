//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService.MonsterBehaviours;

// A target out of reach is followed until the entity stands beside it. Stationary entities
// (CanWalk=false) never chase but still keep the turn.
public sealed class ChaseBehaviour(IChasePathService chasePath) : IMonsterBehaviour
{
    public int Order => 1000;

    public async ValueTask<BehaviourOutcome> RunAsync(INonPlayableEntity entity, IAliveEntity? target)
    {
        if (target == null) return BehaviourOutcome.PassOn(target);

        if (entity.NpcMonster.CanWalk && !entity.IsLed())
        {
            await chasePath.StepTowardAsync(entity, target.PositionX, target.PositionY, cellsToLeave: 1, ChaseSpeed(entity.Speed));
        }

        return BehaviourOutcome.Driven;
    }

    // A chaser runs at half again its walking speed; walking home it is back to its own.
    public static byte ChaseSpeed(byte speed) => (byte)Math.Min(byte.MaxValue, speed * 3 / 2);
}
