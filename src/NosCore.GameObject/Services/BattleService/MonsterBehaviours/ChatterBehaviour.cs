//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService.MonsterBehaviours;

// A fighting entity shouts on its own roll each tick, about once every 20 seconds.
public sealed class ChatterBehaviour(IRandomProvider random, IMonsterChatterService chatter) : IMonsterBehaviour
{
    private const int ChatterOdds = 50;

    public int Order => 800;

    public async ValueTask<BehaviourOutcome> RunAsync(INonPlayableEntity entity, IAliveEntity? target)
    {
        if (target != null && random.Next(0, ChatterOdds) == 0)
        {
            await chatter.ShoutAsync(entity);
        }

        return BehaviourOutcome.PassOn(target);
    }
}
