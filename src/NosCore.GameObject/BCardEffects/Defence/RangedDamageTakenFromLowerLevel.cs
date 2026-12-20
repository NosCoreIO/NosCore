//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.BCardEffects.Defence;

// FirstData is the level margin, SecondData the percentage: an attacker below the bearer's level
// plus the margin deals that much more or less.
[HandlesBCard(BCardEffect.AbsorptionRangedAttackIncreased)]
[HandlesBCard(BCardEffect.AbsorptionRangedAttackDecreased, Reduces = true)]
public sealed class RangedDamageTakenFromLowerLevel : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        (context.Totals.LowLevelDamageTaken ??= []).Add(new LowLevelDamageTaken(context.Card.FirstData, context.Second, AttackKind.Ranged));
}
