//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Attack;

[HandlesBCard(BCardEffect.DamageDamageIncreased)]
[HandlesBCard(BCardEffect.DamageDamageDecreased, Reduces = true)]
[HandlesBCard(BCardEffect.ItemAttackIncreased)]
[HandlesBCard(BCardEffect.IncreaseAllAttack)]
[HandlesBCard(BCardEffect.DecreaseAllAttack, Reduces = true)]
public sealed class AllDamage : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.DamageAll += context.Value;
}
