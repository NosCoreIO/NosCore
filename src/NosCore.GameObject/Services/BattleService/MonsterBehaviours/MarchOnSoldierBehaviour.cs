//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Services.BattleService.MonsterBehaviours;

// A monster that has just appeared in a time-space with no enemy in sight may march on one of the
// NPCs fighting in the room, however far away it stands. It weighs this once, and never for a player.
public sealed class MarchOnSoldierBehaviour(
    IAggroService aggroService,
    IMonsterTargetResolver targets,
    IRandomProvider random) : IMonsterBehaviour
{
    // In the traces 43 of 100 monsters set off this way.
    private const int MarchChance = 40;

    public int Order => 450;

    public ValueTask<BehaviourOutcome> RunAsync(INonPlayableEntity entity, IAliveEntity? target)
    {
        if (entity is MonsterComponentBundle { IsNewcomer: true } monster)
        {
            monster.IsNewcomer = false;
            if (target == null && monster.IsHostile && monster.NpcMonster.CanWalk && !monster.FightsForPlayers()
                && monster.MapInstance is { } map && random.Next(0, 100) < MarchChance
                && RandomSoldier(map) is { } soldier)
            {
                aggroService.AddThreat(monster, soldier, 1);
                target = targets.CurrentTarget(monster);
            }
        }

        return ValueTask.FromResult(BehaviourOutcome.PassOn(target));
    }

    private NpcComponentBundle? RandomSoldier(MapInstance map)
    {
        NpcComponentBundle? chosen = null;
        var seen = 0;
        foreach (var npc in map.EnumerateNpcs())
        {
            if (npc is { IsAlive: true, IsHostile: true } && random.Next(0, ++seen) == 0)
            {
                chosen = npc;
            }
        }

        return chosen;
    }
}
