//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Defence;

[HandlesBCard(BCardEffect.DefenceMagicalIncreased)]
[HandlesBCard(BCardEffect.DefenceMagicalDecreased, Reduces = true)]
public sealed class MagicDefence : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.DefenceMagical += context.Value;
}
