//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Special;

[HandlesBCard(BCardEffect.MoraleIgnoreEnemyMorale)]
[HandlesBCard(BCardEffect.MoraleIgnoreEnemyMoraleNegated, Reduces = true)]
public sealed class IgnoreEnemyMorale : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.IgnoresEnemyMorale += context.Signed(1);
}
