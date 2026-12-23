//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Critical;

[HandlesBCard(BCardEffect.CriticalDamageIncreased)]
[HandlesBCard(BCardEffect.CriticalDamageIncreasedInflictingReduced, Reduces = true)]
public sealed class CriticalDamage : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.CritDamage += context.Value;
}
