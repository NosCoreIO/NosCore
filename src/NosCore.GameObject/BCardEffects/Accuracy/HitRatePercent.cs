//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Accuracy;

[HandlesBCard(BCardEffect.IncreaseHitRate)]
[HandlesBCard(BCardEffect.HitRateIncreasedPercent)]
[HandlesBCard(BCardEffect.DecreaseHitRate, Reduces = true)]
[HandlesBCard(BCardEffect.IncreaseConcentration)]
[HandlesBCard(BCardEffect.DecreaseConcentration, Reduces = true)]
public sealed class HitRatePercent : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.HitRatePercent += context.Value;
}
