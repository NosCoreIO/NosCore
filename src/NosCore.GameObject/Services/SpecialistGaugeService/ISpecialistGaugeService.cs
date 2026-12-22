//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.SpecialistGaugeService;

public interface ISpecialistGaugeService
{
    // Opens the bar of the specialist the character has become, empty, or closes it.
    Task ResetAsync(PlayerComponentBundle character);

    bool HoldsTokensFor(PlayerComponentBundle character, SkillDto skill);

    // Pays for the best token effect the skill offers and returns the skill with only the lines that were paid for.
    // Tokens are only spent while a token enhancement card is active, which ends with it.
    Task<SkillInfo> SpendTokensAsync(IAliveEntity caster, SkillInfo skill);

    Task FillByCastAsync(PlayerComponentBundle character, SkillDto skill);

    Task FillAsync(PlayerComponentBundle character, int points);

    // The bar starts over once the card of its last tier has run out.
    Task EndTierAsync(PlayerComponentBundle character, short cardId);
}
