//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Accuracy;

[HandlesBCard(BCardEffect.TargetMeleeHitRateIncreased)]
[HandlesBCard(BCardEffect.TargetMeleeHitRateDecreased, Reduces = true)]
public sealed class MeleeHitRate : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.HitRateMelee += context.Value;
}
