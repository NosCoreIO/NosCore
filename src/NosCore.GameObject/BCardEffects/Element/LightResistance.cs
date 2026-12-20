//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Element;

[HandlesBCard(BCardEffect.ElementResistanceLightIncreased)]
[HandlesBCard(BCardEffect.ElementResistanceLightDecreased, Reduces = true)]
[HandlesBCard(BCardEffect.ElementResistancePercentageIncreaseLightRes)]
[HandlesBCard(BCardEffect.ElementResistancePercentageDecreaseLightRes, Reduces = true)]
public sealed class LightResistance : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.ResistLight += context.Value;
}
