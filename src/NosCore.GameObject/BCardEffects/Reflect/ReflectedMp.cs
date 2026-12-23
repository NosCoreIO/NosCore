//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Reflect;

[HandlesBCard(BCardEffect.ReflectionEnemyMpIncreased)]
[HandlesBCard(BCardEffect.ReflectionEnemyMpDecreased, Reduces = true)]
public sealed class ReflectedMp : IBCardReflectEffect
{
    public static void Apply(in BCardLineContext<ReflectTotals> context)
        => context.Totals.MpChange += context.Reduces
            ? -context.Totals.Share(context.Card.FirstData)
            : context.Totals.Share(context.Card.FirstData);
}
