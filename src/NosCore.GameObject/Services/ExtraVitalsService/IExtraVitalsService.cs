//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.ExtraVitalsService;

public interface IExtraVitalsService
{
    /// <summary>
    /// Tops the pools up with what the cards of a snack give, and tells whether there was room for any of it.
    /// </summary>
    Task<bool> FillAsync(PlayerComponentBundle player, IReadOnlyCollection<BCardDto> bCards);

    /// <summary>
    /// Pays for a blow out of the extra HP and returns how much of it the target's own HP is spared.
    /// </summary>
    Task<int> CoverHpAsync(IAliveEntity target, int damage);

    /// <summary>
    /// How much of a skill's cost the extra MP would cover, without spending it.
    /// </summary>
    int MpCoverage(PlayerComponentBundle player, int cost);

    /// <summary>
    /// Pays for a skill out of the extra MP and returns how much of the cost the player's own MP is spared.
    /// </summary>
    Task<int> CoverMpAsync(PlayerComponentBundle player, int cost);
}
