//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Accuracy;

[HandlesBCard(BCardEffect.TargetAllHitRateIncreased)]
[HandlesBCard(BCardEffect.TargetAllHitRateDecreased, Reduces = true)]
public sealed class AllHitRate : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.HitRate += context.Value;
}
