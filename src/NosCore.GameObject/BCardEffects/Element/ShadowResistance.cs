//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Element;

[HandlesBCard(BCardEffect.ElementResistanceDarkIncreased)]
[HandlesBCard(BCardEffect.ElementResistanceDarkDecreased, Reduces = true)]
[HandlesBCard(BCardEffect.ElementResistancePercentageIncreaseDarkRes)]
[HandlesBCard(BCardEffect.ElementResistancePercentageDecreaseDarkRes, Reduces = true)]
public sealed class ShadowResistance : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.ResistDark += context.Value;
}
