//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Vitality;

// Subtype 51 moves both maxima together, by a percentage.
[HandlesBCard(BCardEffect.MaxHpmpMaximumHpmpIncreased)]
[HandlesBCard(BCardEffect.MaxHpmpMaximumHpmpDecreased, Reduces = true)]
public sealed class MaxHpAndMp : IBCardVitalityEffect
{
    public static void Apply(in BCardLineContext<VitalityTotals> context)
    {
        context.Totals.HpPercent += context.Value;
        context.Totals.MpPercent += context.Value;
    }
}
