//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService;

public interface IDamageLeechService
{
    Task ApplyAsync(IAliveEntity attacker, int damageDealt);

    // Type 53 subtypes 31 and 32: a share of the damage taken given back as HP or MP.
    Task ReceiveAsync(IAliveEntity target, int damageTaken);

    // Type 110 subtypes 11 and 51: HP gained on every dodge, flat or as a share of the HP missing.
    Task DodgedAsync(IAliveEntity target);

    // Type 21 subtypes 3 to 5: HP or MP taken from the target and given to the attacker.
    // Type 20 subtype 5: a share of the target's remaining MP lost.
    Task DrainAsync(IAliveEntity attacker, IAliveEntity target, IReadOnlyList<BCardDto> skillCards);
}
