//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Defence;

[HandlesBCard(BCardEffect.DefenceRangedIncreased)]
[HandlesBCard(BCardEffect.DefenceRangedDecreased, Reduces = true)]
public sealed class RangedDefence : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.DefenceRanged += context.Value;
}
