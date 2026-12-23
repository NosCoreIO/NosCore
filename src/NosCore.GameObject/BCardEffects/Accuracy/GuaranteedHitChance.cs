//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Accuracy;

// Type 16. The file gives X1 and X2 the same sentence, so the second slot
// carries no meaning of its own and both add - and in the data no skill
// declares one with a negative value anyway.
[HandlesBCard(BCardEffect.GuarantedDodgeRangedAttackAttackHitChance)]
[HandlesBCard(BCardEffect.GuarantedDodgeRangedAttackAttackHitChanceNegated)]
public sealed class GuaranteedHitChance : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.GuaranteedHit += context.Value;
}
