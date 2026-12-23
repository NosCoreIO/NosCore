//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Vitality;

[HandlesBCard(BCardEffect.MaxHpmpMaximumMpIncreased)]
[HandlesBCard(BCardEffect.MaxHpmpMaximumMpDecreased, Reduces = true)]
public sealed class MaxMp : IBCardVitalityEffect
{
    public static void Apply(in BCardLineContext<VitalityTotals> context) => context.Totals.Mp += context.Value;
}
