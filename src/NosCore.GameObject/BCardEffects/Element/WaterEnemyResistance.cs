//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Element;

[HandlesBCard(BCardEffect.EnemyElementResistanceWaterIncreased)]
[HandlesBCard(BCardEffect.EnemyElementResistanceWaterDecreased, Reduces = true)]
public sealed class WaterEnemyResistance : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.FoeWater += context.Value;
}
