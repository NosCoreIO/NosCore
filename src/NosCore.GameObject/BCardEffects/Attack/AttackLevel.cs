//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Attack;

// Types 3 and 9 subtype 5 count in upgrade levels, the same scale as a weapon's or an
// armour's +N.
[HandlesBCard(BCardEffect.AttackPowerAttackLevelIncreased)]
[HandlesBCard(BCardEffect.AttackPowerAttackLevelDecreased, Reduces = true)]
public sealed class AttackLevel : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.AttackLevel += context.Value;
}
