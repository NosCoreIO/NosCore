//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.BCardEffects.Drain;

[HandlesBCard(BCardEffect.DrainAndStealLeechEnemyMp)]
public sealed class LeechEnemyMp : IBCardDrainEffect, IBCardPulseEffect
{
    public static void Apply(in BCardLineContext<DrainTotals> context)
    {
        var (attacker, target) = (context.Totals.Attacker, context.Totals.Target);
        if (context.Totals.Random.RollsPercent(context.Card.FirstData))
        {
            var mp = Math.Max(0, Math.Min(context.Second, target.Mp));
            target.Mp -= mp;
            attacker.Mp = Math.Min(attacker.MaxMp, attacker.Mp + mp);
        }
    }

    public static void Apply(in BCardPulseContext context) =>
        context.Totals.DrainedMp += context.Totals.Successes(context.Times, context.Card.FirstData)
            * BattleStatsProvider.ScaleSecondByLevel(context.Card, context.Buff.CasterLevel ?? context.Totals.Bearer.Level);
}
