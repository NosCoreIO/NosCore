//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Critical;

// 11/51: the final critical damage taken shrinks with each critical hit taken while the card lasts.
[HandlesBCard(BCardEffect.BlockCriticalDamageReducedPerHit)]
public sealed class CriticalDamageTakenByHitsTaken : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context)
    {
        if (context.Buff is { } buff)
        {
            context.Totals.FinalCritTaken -= context.Card.FirstData * Math.Min(buff.CriticalHitsTaken, context.Card.SecondData);
        }
    }
}
