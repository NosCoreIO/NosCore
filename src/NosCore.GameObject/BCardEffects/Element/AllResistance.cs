//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Element;

// Type 13, the defender's side of the elemental exchange. Not to be confused
// with type 7, which is the attacker's elemental attack: these are read
// in the elemental damage step as a percentage taken off the incoming elemental
// damage.
// Type 94 states the same resistances with a percent sign; a resistance is already a
// percentage taken off the elemental damage, so the points add up with type 13.
[HandlesBCard(BCardEffect.ElementResistanceAllIncreased)]
[HandlesBCard(BCardEffect.ElementResistanceAllDecreased, Reduces = true)]
[HandlesBCard(BCardEffect.ElementResistancePercentageIncreaseAllElementsRes)]
[HandlesBCard(BCardEffect.ElementResistancePercentageDecreaseAllElementsRes, Reduces = true)]
public sealed class AllResistance : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.ResistAll += context.Value;
}
