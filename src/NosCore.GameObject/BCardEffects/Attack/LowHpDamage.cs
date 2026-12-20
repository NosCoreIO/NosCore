//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Attack;

// Damage dealt rises by SecondData percent while the holder's HP is below FirstData percent.
[HandlesBCard(BCardEffect.TeamArenaBuffLowHpAttackBonus)]
public sealed class LowHpDamage : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context)
    {
        if (context.IsBelowHpPercent(context.Card.FirstData))
        {
            context.Totals.DamageAll += context.Card.SecondData;
        }
    }
}
