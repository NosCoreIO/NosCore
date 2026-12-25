//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.BCardEffects.Defence;

// FirstData is the margin, SecondData the percentage: an attack whose weapon is upgraded no further than
// the bearer's armour plus the margin is that much stronger or weaker.
[HandlesBCard(BCardEffect.AbsorptionMeleeAttackIncreased)]
[HandlesBCard(BCardEffect.AbsorptionMeleeAttacklDecreased, Reduces = true)]
public sealed class MeleeDamageTakenFromLowUpgrade : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        (context.Totals.LowUpgradeAttack ??= []).Add(new LowUpgradeAttack(context.Card.FirstData, context.Second, AttackKind.Melee));
}
