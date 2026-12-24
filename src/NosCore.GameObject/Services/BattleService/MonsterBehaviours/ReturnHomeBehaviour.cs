//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.MovementService;

namespace NosCore.GameObject.Services.BattleService.MonsterBehaviours;

// With nobody left to fight, a walker pulled away from its spawn paths back to it.
public sealed class ReturnHomeBehaviour(IChasePathService chasePath) : IMonsterBehaviour
{
    public int Order => 600;

    public async ValueTask<BehaviourOutcome> RunAsync(INonPlayableEntity entity, IAliveEntity? target)
    {
        if (target != null) return BehaviourOutcome.PassOn(target);
        if (!entity.IsMoving) return BehaviourOutcome.Idle;

        // Anywhere the idle drift can reach, it takes over; only a walker pulled further away heads back.
        if (!entity.MapInstance.Kind.WalkersStayNearHome
            || WalkPath.Steps(entity.PositionX, entity.PositionY, entity.FirstX, entity.FirstY) <= Map.Map.WanderLimit)
        {
            entity.ChasePath = null;
            return BehaviourOutcome.Idle;
        }

        return await chasePath.StepTowardAsync(entity, entity.FirstX, entity.FirstY, cellsToLeave: 0, entity.Speed)
            ? BehaviourOutcome.Driven
            : BehaviourOutcome.Idle;
    }
}
