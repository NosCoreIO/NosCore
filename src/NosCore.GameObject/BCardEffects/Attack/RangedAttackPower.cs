//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Attack;

[HandlesBCard(BCardEffect.AttackPowerRangedAttacksIncreased)]
[HandlesBCard(BCardEffect.AttackPowerRangedAttacksDecreased, Reduces = true)]
public sealed class RangedAttackPower : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.AttackRanged += context.Value;
}
