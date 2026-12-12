//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService;

public interface ILimitedUseChanceService
{
    /// <summary>Rolls the bearer's 128/51 cards that have uses left and spends one when a roll lands.</summary>
    bool TryDodge(IAliveEntity bearer);

    /// <summary>Rolls the bearer's 128/52 cards that have uses left and spends one when a roll lands.</summary>
    bool TryGuaranteeHit(IAliveEntity bearer);

    /// <summary>Counts a critical hit on each of the bearer's 108/31 cards still below their cap.</summary>
    void CountCriticalHit(IAliveEntity bearer);

    /// <summary>Counts a critical hit taken on each of the bearer's 11/51 cards still below their cap.</summary>
    void CountCriticalHitTaken(IAliveEntity bearer);

    /// <summary>The cap of a 66/51 card with uses left that holds this critical hit down, spending one; null when none does.</summary>
    int? SpendCriticalDamageCap(IAliveEntity bearer, int damage);
}
