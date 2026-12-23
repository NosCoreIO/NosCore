//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Element;

[HandlesBCard(BCardEffect.EnemyElementResistanceLightIncreased)]
[HandlesBCard(BCardEffect.EnemyElementResistanceLightDecreased, Reduces = true)]
public sealed class LightEnemyResistance : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.FoeLight += context.Value;
}
