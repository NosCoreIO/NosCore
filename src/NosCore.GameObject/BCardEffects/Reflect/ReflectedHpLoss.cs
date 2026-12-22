//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Reflect;

[HandlesBCard(BCardEffect.ReflectionEnemyHpDecreased)]
public sealed class ReflectedHpLoss : IBCardReflectEffect
{
    public static void Apply(in BCardLineContext<ReflectTotals> context)
        => context.Totals.HpLoss += Math.Min(context.Totals.Share(context.Card.FirstData), context.Totals.Cap);
}
