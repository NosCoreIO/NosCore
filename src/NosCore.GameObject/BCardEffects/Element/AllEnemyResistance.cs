//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Element;

// Type 14, and the mirror of type 13: that one is the resistance of whoever
// is being hit, this is what the one hitting does to it. Both end up in the
// same subtraction in the elemental damage step.
[HandlesBCard(BCardEffect.EnemyElementResistanceAllIncreased)]
[HandlesBCard(BCardEffect.EnemyElementResistanceAllDecreased, Reduces = true)]
public sealed class AllEnemyResistance : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.FoeAll += context.Value;
}
