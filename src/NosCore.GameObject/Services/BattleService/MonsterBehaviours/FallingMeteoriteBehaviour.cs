//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.SkillService;

namespace NosCore.GameObject.Services.BattleService.MonsterBehaviours;

// A falling meteorite does nothing but strike around itself once it lands.
public sealed class FallingMeteoriteBehaviour(IClock clock, IBattleService battleService, ISkillCatalog skillCatalog)
    : IMonsterBehaviour
{
    public int Order => 200;

    public async ValueTask<BehaviourOutcome> RunAsync(INonPlayableEntity entity, IAliveEntity? target)
    {
        if (entity.MapInstance?.EcsWorld.TryGetComponent<FallingMeteoriteComponent>(entity.Entity) is not { } meteorite)
        {
            return BehaviourOutcome.PassOn(target);
        }

        if (meteorite.FallsAt <= clock.GetCurrentInstant())
        {
            await battleService.StrikeAroundItselfAsync(entity, new HitArguments { Skill = skillCatalog.GetSkill(meteorite.SkillVNum) });
        }

        return BehaviourOutcome.Driven;
    }
}
