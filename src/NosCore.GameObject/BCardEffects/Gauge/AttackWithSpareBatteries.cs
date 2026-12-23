//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.BCardEffects.Gauge;

// SecondData % attack while the holder has at least FirstData tokens.
[HandlesBCard(BCardEffect.AttackForSpareBatteryTokens)]
public sealed class AttackWithSpareBatteries : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context)
    {
        if (context.Holder is PlayerComponentBundle holder && holder.GaugeTokens >= context.Card.FirstData)
        {
            context.Totals.DamageAll += context.Card.SecondData;
        }
    }
}
