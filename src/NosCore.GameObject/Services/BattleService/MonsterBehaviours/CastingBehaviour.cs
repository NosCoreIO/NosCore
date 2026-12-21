//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService.MonsterBehaviours;

// An entity winding up a skill stands still until its hit has resolved.
public sealed class CastingBehaviour(IClock clock) : IMonsterBehaviour
{
    public int Order => 100;

    public ValueTask<BehaviourOutcome> RunAsync(INonPlayableEntity entity, IAliveEntity? target) =>
        ValueTask.FromResult(entity.CastingUntil > clock.GetCurrentInstant()
            ? BehaviourOutcome.Driven
            : BehaviourOutcome.PassOn(target));
}
