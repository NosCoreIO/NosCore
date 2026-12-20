//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Attack;

[HandlesBCard(BCardEffect.DamageRangedIncreased)]
[HandlesBCard(BCardEffect.DamageRangedDecreased, Reduces = true)]
[HandlesBCard(BCardEffect.IncreaseRangedAttack)]
[HandlesBCard(BCardEffect.DecreaseRangedAttack, Reduces = true)]
public sealed class RangedDamage : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.DamageRanged += context.Value;
}
