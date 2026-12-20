//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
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

        if (entity.NpcMonster.CanWalk)
        {
            await chasePath.StepTowardAsync(entity, target.PositionX, target.PositionY, cellsToLeave: 1);
        }

        return BehaviourOutcome.Driven;
    }
}
