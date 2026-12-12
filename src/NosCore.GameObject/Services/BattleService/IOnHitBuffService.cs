//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.BattleService;

public interface IOnHitBuffService
{
    Task TriggerAsync(IAliveEntity attacker, IAliveEntity defender, bool defenderKilled, IReadOnlyList<BCardDto> skillBCards,
        bool usesSecondaryWeapon, ElementType skillElement = ElementType.Neutral);

    // An attack the defender dodged: its cards that answer a dodge roll their card on the defender.
    Task DodgedAsync(IAliveEntity defender);
}
