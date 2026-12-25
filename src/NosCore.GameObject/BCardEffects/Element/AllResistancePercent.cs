//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Element;

// Type 94: a share of the resistance itself, added up over the cards and taken last.
[HandlesBCard(BCardEffect.ElementResistancePercentageIncreaseAllElementsRes)]
[HandlesBCard(BCardEffect.ElementResistancePercentageDecreaseAllElementsRes, Reduces = true)]
public sealed class AllResistancePercent : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.ResistAllPercent += context.Value;
}
