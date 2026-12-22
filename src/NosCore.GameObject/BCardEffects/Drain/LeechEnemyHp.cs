//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.BCardEffects.Drain;

[HandlesBCard(BCardEffect.DrainAndStealLeechEnemyHp)]
public sealed class LeechEnemyHp : IBCardDrainEffect
{
    public static void Apply(in BCardLineContext<DrainTotals> context)
    {
        var (attacker, target) = (context.Totals.Attacker, context.Totals.Target);
        if (context.Totals.Random.RollsPercent(context.Card.FirstData))
        {
            var hp = Math.Max(0, Math.Min(context.Card.SecondData, target.Hp - 1));
            target.Hp -= hp;
            attacker.Hp = Math.Min(attacker.MaxHp, attacker.Hp + hp);
        }
    }
}
