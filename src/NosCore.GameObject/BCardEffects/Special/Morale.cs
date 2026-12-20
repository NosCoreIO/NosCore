//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Special;

[HandlesBCard(BCardEffect.MoraleMoraleIncreased)]
[HandlesBCard(BCardEffect.MoraleMoraleDecreased, Reduces = true)]
public sealed class Morale : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.Morale += context.Value;
}
