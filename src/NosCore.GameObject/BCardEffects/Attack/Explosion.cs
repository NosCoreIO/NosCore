//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Attack;

[HandlesBCard(BCardEffect.SpecialDamageAndExplosionsExplosionCauses)]
public sealed class Explosion : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context)
    {
        context.Totals.ExplosionRadius = Math.Max(context.Totals.ExplosionRadius, (int)context.Card.FirstData);
        context.Totals.ExplosionDamage += context.Card.SecondData;
    }
}
