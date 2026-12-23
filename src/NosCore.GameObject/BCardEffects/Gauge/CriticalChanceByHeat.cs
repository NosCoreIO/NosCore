//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.BCardEffects.Gauge;

[HandlesBCard(BCardEffect.FrozenDebuffCriticalChanceByHeatPoints)]
public sealed class CriticalChanceByHeat : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context)
    {
        if (context.Holder is PlayerComponentBundle holder)
        {
            context.Totals.CritInflicting += HeatScale.Of(context.Card, holder.GaugePoints);
        }
    }
}
