//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Interfaces;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.BattleService;

// Tracks a monster's current aggro target. The move/attack AI (run from the map's life
// loop) reads Current() to decide whom to pursue. Leash duration is the grace window
// after which the monster forgets its last target if nothing else happened.
public interface IAggroService
{
    AggroSnapshot Current(IAliveEntity entity);

    // Makes it the target of a mob that has none; a mob already fighting somebody else stays on them.
    void Engage(IAliveEntity mob, IAliveEntity target);

    // The mob drops whoever it is fighting for this one.
    void TurnOn(IAliveEntity mob, IAliveEntity target);

    // The moment the mob may turn on somebody else who struck it: once between two of its blows, and again every few
    // seconds while it strikes nobody.
    bool TryDistract(IAliveEntity mob);

    // A blow the mob lands on its own target keeps the fight going as much as one it takes.
    void KeepFighting(IAliveEntity mob, VisualType targetType, long targetId);

    void Clear(IAliveEntity mob);
}

public readonly record struct AggroSnapshot(VisualType TargetVisualType, long TargetVisualId, bool HasTarget);
