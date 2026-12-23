//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Element;

[HandlesBCard(BCardEffect.ElementWaterIncreased)]
[HandlesBCard(BCardEffect.ElementWaterDecreased, Reduces = true)]
[HandlesBCard(BCardEffect.IncreaseDamageWaterIncreased)]
[HandlesBCard(BCardEffect.IncreaseDamageWaterDecreased, Reduces = true)]
public sealed class WaterElementPoints : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.ElementWater += context.Value;
}
