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
[HandlesBCard(BCardEffect.AbsorptionMagicalAttackIncreased)]
[HandlesBCard(BCardEffect.AbsorptionMagicalAttacksDecreased, Reduces = true)]
public sealed class MagicDamageTakenFromLowUpgrade : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        (context.Totals.LowUpgradeAttack ??= []).Add(new LowUpgradeAttack(context.Card.FirstData, context.Second, AttackKind.Magical));
}
