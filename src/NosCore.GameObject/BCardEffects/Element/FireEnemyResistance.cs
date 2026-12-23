//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Element;

[HandlesBCard(BCardEffect.EnemyElementResistanceFireIncreased)]
[HandlesBCard(BCardEffect.EnemyElementResistanceFireDecreased, Reduces = true)]
public sealed class FireEnemyResistance : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.FoeFire += context.Value;
}
