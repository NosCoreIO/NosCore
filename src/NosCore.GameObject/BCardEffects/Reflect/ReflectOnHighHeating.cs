//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Reflect;

[HandlesBCard(BCardEffect.HeatPointsEnemyHpReducedByDamageTakenOnHighHeating)]
public sealed class ReflectOnHighHeating : IBCardReflectEffect
{
    public static void Apply(in BCardLineContext<ReflectTotals> context)
    {
        if (context.Totals.HighlyHeated)
        {
            context.Totals.HpLoss += context.Totals.Share(context.Card.FirstData);
        }
    }
}
