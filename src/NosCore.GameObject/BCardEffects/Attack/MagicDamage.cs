//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Attack;

[HandlesBCard(BCardEffect.DamageMagicalIncreased)]
[HandlesBCard(BCardEffect.DamageMagicalDecreased, Reduces = true)]
[HandlesBCard(BCardEffect.IncreaseMagicAttack)]
[HandlesBCard(BCardEffect.DecreaseMagicAttack, Reduces = true)]
public sealed class MagicDamage : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.DamageMagical += context.Value;
}
