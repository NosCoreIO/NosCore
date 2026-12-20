//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Special;

[HandlesBCard(BCardEffect.MoraleLockMorale)]
[HandlesBCard(BCardEffect.MoraleLockMoraleNegated, Reduces = true)]
public sealed class MoraleLock : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.MoraleLocked += context.Signed(1);
}
