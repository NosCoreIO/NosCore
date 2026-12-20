//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Defence;

[HandlesBCard(BCardEffect.DefenceMeleeIncreased)]
[HandlesBCard(BCardEffect.DefenceMeleeDecreased, Reduces = true)]
public sealed class MeleeDefence : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.DefenceMelee += context.Value;
}
