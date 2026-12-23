//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Vitality;

[HandlesBCard(BCardEffect.MaxHpmpIncreasesMaximumHp)]
[HandlesBCard(BCardEffect.MaxHpmpDecreasesMaximumHp, Reduces = true)]
[HandlesBCard(BCardEffect.RecoveryMaxHpIncreased)]
[HandlesBCard(BCardEffect.RecoveryMaxHpDecreased, Reduces = true)]
[HandlesBCard(BCardEffect.NoDefeatAndNoDamageMaxHpIncreased)]
[HandlesBCard(BCardEffect.NoDefeatAndNoDamageMaxHpDecreased, Reduces = true)]
[HandlesBCard(BCardEffect.MaxHpIncreased)]
[HandlesBCard(BCardEffect.MaxHpDecreased, Reduces = true)]
public sealed class MaxHpPercent : IBCardVitalityEffect
{
    public static void Apply(in BCardLineContext<VitalityTotals> context) => context.Totals.HpPercent += context.Value;
}
