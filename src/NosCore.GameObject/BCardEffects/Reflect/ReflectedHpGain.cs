//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Reflect;

[HandlesBCard(BCardEffect.ReflectionEnemyHpIncreased)]
public sealed class ReflectedHpGain : IBCardReflectEffect
{
    public static void Apply(in BCardLineContext<ReflectTotals> context)
        => context.Totals.HpGain += context.Totals.Share(context.Card.FirstData);
}
