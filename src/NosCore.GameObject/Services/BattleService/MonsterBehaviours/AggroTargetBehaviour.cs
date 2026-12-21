//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService.MonsterBehaviours;

public sealed class AggroTargetBehaviour(IMonsterTargetResolver targets) : IMonsterBehaviour
{
    public int Order => 300;

    public ValueTask<BehaviourOutcome> RunAsync(INonPlayableEntity entity, IAliveEntity? target) =>
        ValueTask.FromResult(BehaviourOutcome.PassOn(targets.CurrentTarget(entity)));
}
