//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService;

// The effects that hide their bearer, whichever card brings them, until it attacks.
public static class Hiding
{
    private static readonly IReadOnlyList<BCardEffect> Effects =
    [
        BCardEffect.SpecialActionsHide,
        BCardEffect.FalconSkillHide,
        BCardEffect.FourthGlacernonFamilyRaidInvisibleEvenWhenAttacked,
    ];

    public static bool Hides(BCardEffect effect) => Effects.Contains(effect);

    public static bool IsHidden(this IBuffService buffs, IAliveEntity bearer) =>
        Effects.Any(effect => buffs.HasEffect(bearer, effect));

    public static async Task RevealAsync(this IBuffService buffs, IAliveEntity bearer)
    {
        foreach (var effect in Effects)
        {
            await buffs.RemoveEffectAsync(bearer, effect);
        }
    }
}
