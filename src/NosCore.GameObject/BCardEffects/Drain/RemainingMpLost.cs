//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.BCardEffects.Drain;

[HandlesBCard(BCardEffect.ReflectionRemainingMpLostChance)]
public sealed class RemainingMpLost : IBCardDrainEffect, IBCardPulseEffect
{
    public static void Apply(in BCardLineContext<DrainTotals> context)
    {
        if (context.Totals.Random.RollsPercent(context.Card.FirstData))
        {
            context.Totals.Target.Mp -= context.Totals.Target.Mp * Math.Clamp(context.Card.SecondData, 0, 100) / 100;
        }
    }

    public static void Apply(in BCardPulseContext context)
    {
        for (var i = context.Totals.Successes(context.Times, context.Card.FirstData); i > 0; i--)
        {
            (context.Totals.MpLosses ??= []).Add(context.Card.SecondData);
        }
    }
}
