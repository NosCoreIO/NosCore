//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.BCardEffects.Reflect;

[HandlesBCard(BCardEffect.ReflectOnDefence)]
public sealed class ReflectOnDefence : IBCardReflectEffect
{
    public static void Apply(in BCardLineContext<ReflectTotals> context)
    {
        if (context.Totals.Random.RollsPercent(context.Card.FirstData))
        {
            context.Totals.HpLoss += Math.Min(context.Totals.Share(context.Card.SecondData), context.Totals.Cap);
        }
    }
}
