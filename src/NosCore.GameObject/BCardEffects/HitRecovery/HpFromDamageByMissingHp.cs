//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.HitRecovery;

// The share of the damage grows with the missing HP: a quarter of the HP gone at FirstData 5 gives back 5%.
[HandlesBCard(BCardEffect.SummonedMonsterAttackHpFromDamageByMissingHp)]
public sealed class HpFromDamageByMissingHp : IBCardDamageDealtEffect
{
    public static void Apply(in BCardLineContext<HitRecoveryTotals> context)
    {
        var holder = context.Totals.Holder;
        if (holder.MaxHp > 0 && context.Card.FirstData > 0)
        {
            var missingPercent = (long)(holder.MaxHp - holder.Hp) * 100 / holder.MaxHp;
            context.Totals.Hp += context.Totals.Damage * missingPercent / context.Card.FirstData / 100;
        }
    }
}
