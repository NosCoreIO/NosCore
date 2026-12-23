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

// A falling meteorite or a planted bomb does nothing but strike around itself when its time comes.
public sealed class ExplosiveBehaviour(IClock clock, IBattleService battleService, ISkillCatalog skillCatalog)
    : IMonsterBehaviour
{
    public int Order => 200;

    public async ValueTask<BehaviourOutcome> RunAsync(INonPlayableEntity entity, IAliveEntity? target)
    {
        if (entity.MapInstance?.EcsWorld.TryGetComponent<ExplosiveComponent>(entity.Entity) is not { } explosive)
        {
            return BehaviourOutcome.PassOn(target);
        }

        if (explosive.ExplodesAt <= clock.GetCurrentInstant())
        {
            await battleService.StrikeAroundItselfAsync(entity, new HitArguments { Skill = skillCatalog.GetSkill(explosive.SkillVNum) });
        }

        return BehaviourOutcome.Driven;
    }
}
