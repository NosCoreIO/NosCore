//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Vitality;

// Subtype 51 moves both maxima together.
[HandlesBCard(BCardEffect.MaxHpmpMaximumHpmpIncreased)]
[HandlesBCard(BCardEffect.MaxHpmpMaximumHpmpDecreased, Reduces = true)]
public sealed class MaxHpAndMp : IBCardVitalityEffect
{
    public static void Apply(in BCardLineContext<VitalityTotals> context)
    {
        context.Totals.Hp += context.Value;
        context.Totals.Mp += context.Value;
    }
}
