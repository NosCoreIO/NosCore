//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Vitality;

[HandlesBCard(BCardEffect.MaxHpmpMaximumHpIncreased)]
[HandlesBCard(BCardEffect.MaxHpmpMaximumHpDecreased, Reduces = true)]
public sealed class MaxHp : IBCardVitalityEffect
{
    public static void Apply(in BCardLineContext<VitalityTotals> context) => context.Totals.Hp += context.Value;
}
