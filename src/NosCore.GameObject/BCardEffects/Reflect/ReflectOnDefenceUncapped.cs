//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.BCardEffects.Reflect;

[HandlesBCard(BCardEffect.ReflectOnDefenceNegated)]
public sealed class ReflectOnDefenceUncapped : IBCardReflectEffect
{
    public static void Apply(in BCardLineContext<ReflectTotals> context)
    {
        if (context.Totals.Random.RollsPercent(context.Card.FirstData))
        {
            context.Totals.HpLoss += context.Totals.Share(context.Card.SecondData);
        }
    }
}
