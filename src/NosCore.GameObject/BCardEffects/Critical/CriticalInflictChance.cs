//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Critical;

[HandlesBCard(BCardEffect.SpecialCriticalInflictingChancePercent)]
public sealed class CriticalInflictChance : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.CritInflictedOverride = CriticalOverride.Raise(context.Totals.CritInflictedOverride, context.Value);
}
