//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.BCardEffects.HitRecovery;

[HandlesBCard(BCardEffect.AngerSkillReduceEnemyHpByDamageChance)]
public sealed class HpLostOnDamageDealtChance : IBCardDamageDealtEffect
{
    public static void Apply(in BCardLineContext<HitRecoveryTotals> context)
    {
        if (context.Totals.Random.RollsPercent(context.Card.SecondData))
        {
            context.Totals.HpLossPercent += context.Card.FirstData;
        }
    }
}
