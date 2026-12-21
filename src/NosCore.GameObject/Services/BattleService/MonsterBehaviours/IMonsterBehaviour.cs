//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService.MonsterBehaviours;

// One thing a monster or NPC may do on its AI tick. Behaviours run by ascending Order, each handed
// the target as the ones before it left it, until one ends the turn. A boss behaviour is one more
// class slotted into that order.
public interface IMonsterBehaviour
{
    int Order { get; }

    ValueTask<BehaviourOutcome> RunAsync(INonPlayableEntity entity, IAliveEntity? target);
}

public readonly record struct BehaviourOutcome
{
    private BehaviourOutcome(bool endsTurn, bool drove, IAliveEntity? target)
    {
        EndsTurn = endsTurn;
        Drove = drove;
        Target = target;
    }

    public bool EndsTurn { get; }

    // Whether the entity was driven this tick; when it was not, the life loop lets it drift.
    public bool Drove { get; }

    public IAliveEntity? Target { get; }

    public static BehaviourOutcome PassOn(IAliveEntity? target) => new(false, false, target);

    public static BehaviourOutcome Driven => new(true, true, null);

    public static BehaviourOutcome Idle => new(true, false, null);
}
