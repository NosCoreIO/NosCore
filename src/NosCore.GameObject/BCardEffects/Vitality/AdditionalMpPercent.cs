//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Vitality;

[HandlesBCard(BCardEffect.QuestAdditionalMpPercent)]
public sealed class AdditionalMpPercent : IBCardVitalityEffect
{
    public static void Apply(in BCardLineContext<VitalityTotals> context)
    {
        context.Totals.AdditionalMpPercent += context.Value;
        context.Totals.AdditionalMpCap = Math.Max(context.Totals.AdditionalMpCap, context.Card.SecondData);
    }
}
