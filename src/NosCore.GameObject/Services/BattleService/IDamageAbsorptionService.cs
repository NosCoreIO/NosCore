//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService;

public interface IDamageAbsorptionService
{
    /// <summary>
    /// Rolls the target's 70/11 and 70/12 cards against a blow. Null when none takes the blow;
    /// otherwise the HP the target loses instead of the damage, negative when it is healed.
    /// </summary>
    int? Absorb(IAliveEntity target, int damage);
}
