//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.HitRecovery;

[HandlesBCard(BCardEffect.HpFromMissingHpOnDodge)]
public sealed class HpFromMissingHpOnDodge : IBCardDodgeEffect
{
    public static void Apply(in BCardLineContext<HitRecoveryTotals> context)
        => context.Totals.Hp += (long)(context.Totals.Holder.MaxHp - context.Totals.Holder.Hp) * context.Card.FirstData / 100;
}
