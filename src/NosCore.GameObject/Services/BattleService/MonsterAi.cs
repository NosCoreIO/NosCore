//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService.MonsterBehaviours;

namespace NosCore.GameObject.Services.BattleService;

// Aggro-driven AI for both monsters and NPCs (guards), called from MapInstance's life loop every
// 400ms. Each tick runs the entity's behaviours in order until one ends the turn.
public sealed class MonsterAi(IEnumerable<IMonsterBehaviour> behaviours) : IMonsterAi, ISingletonService
{
    private readonly IMonsterBehaviour[] ordered = behaviours.OrderBy(b => b.Order).ToArray();

    public async Task<bool> TickAsync(INonPlayableEntity entity)
    {
        if (!entity.IsAlive || entity.NpcMonster == null) return false;

        IAliveEntity? target = null;
        foreach (var behaviour in ordered)
        {
            var outcome = await behaviour.RunAsync(entity, target);
            if (outcome.EndsTurn) return outcome.Drove;

            target = outcome.Target;
        }

        return false;
    }
}
