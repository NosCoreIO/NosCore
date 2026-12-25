//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Element;

[HandlesBCard(BCardEffect.ElementResistancePercentageIncreaseLightRes)]
[HandlesBCard(BCardEffect.ElementResistancePercentageDecreaseLightRes, Reduces = true)]
public sealed class LightResistancePercent : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.ResistLightPercent += context.Value;
}
