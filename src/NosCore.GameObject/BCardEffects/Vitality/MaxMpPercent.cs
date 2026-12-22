//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Vitality;

[HandlesBCard(BCardEffect.MaxHpmpIncreasesMaximumMp)]
[HandlesBCard(BCardEffect.MaxHpmpDecreasesMaximumMp, Reduces = true)]
[HandlesBCard(BCardEffect.RecoveryMaxMpIncreased)]
[HandlesBCard(BCardEffect.RecoveryMaxMpDecreased, Reduces = true)]
[HandlesBCard(BCardEffect.MaxMpIncreased)]
[HandlesBCard(BCardEffect.MaxMpDecreased, Reduces = true)]
public sealed class MaxMpPercent : IBCardVitalityEffect
{
    public static void Apply(in BCardLineContext<VitalityTotals> context) => context.Totals.MpPercent += context.Value;
}
