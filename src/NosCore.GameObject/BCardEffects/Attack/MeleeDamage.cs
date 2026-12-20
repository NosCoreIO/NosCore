//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Attack;

[HandlesBCard(BCardEffect.DamageMeleeIncreased)]
[HandlesBCard(BCardEffect.DamageMeleeDecreased, Reduces = true)]
[HandlesBCard(BCardEffect.IncreaseMeleeAttack)]
[HandlesBCard(BCardEffect.DecreaseMeleeAttack, Reduces = true)]
public sealed class MeleeDamage : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.DamageMelee += context.Value;
}
