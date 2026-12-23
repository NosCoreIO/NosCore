//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Accuracy;

[HandlesBCard(BCardEffect.TargetRangedHitRateIncreased)]
[HandlesBCard(BCardEffect.TargetRangedHitRateDecreased, Reduces = true)]
public sealed class RangedHitRate : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.HitRateRanged += context.Value;
}
