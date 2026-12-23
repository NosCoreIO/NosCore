//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Vitality;

[HandlesBCard(BCardEffect.QuestAdditionalHpPercent)]
public sealed class AdditionalHpPercent : IBCardVitalityEffect
{
    public static void Apply(in BCardLineContext<VitalityTotals> context)
    {
        context.Totals.AdditionalHpPercent += context.Value;
        context.Totals.AdditionalHpCap = Math.Max(context.Totals.AdditionalHpCap, context.Card.SecondData);
    }
}
