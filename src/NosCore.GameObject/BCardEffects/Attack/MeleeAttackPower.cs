//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Attack;

[HandlesBCard(BCardEffect.AttackPowerMeleeAttacksIncreased)]
[HandlesBCard(BCardEffect.AttackPowerMeleeAttacksDecreased, Reduces = true)]
public sealed class MeleeAttackPower : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.AttackMelee += context.Value;
}
