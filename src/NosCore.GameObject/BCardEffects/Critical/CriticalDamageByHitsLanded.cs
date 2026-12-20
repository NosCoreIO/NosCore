//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Critical;

// 108/31: the final critical damage dealt grows with each critical hit landed while the card lasts.
[HandlesBCard(BCardEffect.IncreaseCritDamageWithCount)]
public sealed class CriticalDamageByHitsLanded : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context)
    {
        if (context.Buff is { } buff)
        {
            context.Totals.FinalCrit += context.Card.FirstData * Math.Min(buff.CriticalHitsLanded, context.Card.SecondData);
        }
    }
}
