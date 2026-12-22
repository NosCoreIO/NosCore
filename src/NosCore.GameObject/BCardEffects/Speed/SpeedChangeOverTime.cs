//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Speed;

// "Movement speed is increased by %s (max. %s)": one more step at each interval of the card.
[HandlesBCard(BCardEffect.SummonedMonsterAttackMovementSpeedCapped)]
[HandlesBCard(BCardEffect.SummonedMonsterAttackMovementSpeedCappedNegated, Reduces = true)]
public sealed class SpeedChangeOverTime : IBCardSpeedEffect, IBCardPulseEffect
{
    public static void Apply(in BCardLineContext<SpeedTotals> context)
    {
        var change = (int)Math.Min(context.Card.FirstData * (context.Totals.Buff?.PulsesFired(context.Card) ?? 0), context.Card.SecondData);
        context.Totals.Bonus += context.Reduces ? -change : change;
    }

    public static void Apply(in BCardPulseContext context) => context.Totals.SpeedChanged = true;
}
