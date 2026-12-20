//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Attack;

[HandlesBCard(BCardEffect.SpecialDamageAndExplosionsSurroundingDamage)]
public sealed class SurroundingDamage : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context)
    {
        context.Totals.SurroundingChance += context.Card.FirstData;
        context.Totals.SurroundingRadius = Math.Max(context.Totals.SurroundingRadius, (int)context.Card.SecondData);
    }
}
