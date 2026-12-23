//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Reflect;

// The bearer takes nothing from a blow while the card lasts; the attacker takes it, up to the card's value.
[HandlesBCard(BCardEffect.TauntSkillReflectsMaximumDamageFrom)]
[HandlesBCard(BCardEffect.TauntSkillReflectsMaximumDamageFromNegated)]
[HandlesBCard(BCardEffect.DamageConvertingSkillReflectMaximumReceivedDamage)]
public sealed class FullReflection : IBCardStatEffect, IBCardReflectEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.KeepsHp = true;

    public static void Apply(in BCardLineContext<ReflectTotals> context) =>
        context.Totals.HpLoss += Math.Min(context.Totals.Damage, context.Value);
}
