//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NodaTime;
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

    bool HasFullHolyEnergy(PlayerComponentBundle character);

    // What the skill is worth with the caster's bar as it is: the lines the bar pays for or allows stay, the
    // others go. Tokens are only spent while a token enhancement card is active, which ends with it.
    Task<SkillInfo> PrepareStrikeAsync(IAliveEntity caster, SkillInfo skill, IAliveEntity? helped = null);

    // High Heating or the step above it.
    bool IsHighlyHeated(PlayerComponentBundle character);

    // Adds and takes off the points a cast is worth.
    Task FillByCastAsync(PlayerComponentBundle character, SkillDto skill);

    // Whether the fuel the cast burned resets its cooldown.
    Task<bool> BuysCooldownResetAsync(PlayerComponentBundle character, SkillDto skill);

    // Points below zero empty the bar. The character holds the card of the step the bar stands at. Only gravity has second points.
    Task FillAsync(PlayerComponentBundle character, int points, int secondPoints = 0);

    // Holy energy runs out while its holder casts nothing, and at once when they die.
    Task DrainAsync(PlayerComponentBundle character, Instant now);

    // The bar starts over once the card of its last tier has run out.
    Task EndTierAsync(PlayerComponentBundle character, short cardId);
}
