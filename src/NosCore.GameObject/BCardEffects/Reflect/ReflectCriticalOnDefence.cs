//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.BCardEffects.Reflect;

[HandlesBCard(BCardEffect.ReflectCritOnDefence)]
public sealed class ReflectCriticalOnDefence : IBCardReflectEffect
{
    public static void Apply(in BCardLineContext<ReflectTotals> context)
    {
        if (context.Totals.Critical && context.Totals.Random.RollsPercent(context.Card.FirstData))
        {
            context.Totals.HpLoss += context.Totals.Share(context.Card.SecondData);
        }
    }
}
