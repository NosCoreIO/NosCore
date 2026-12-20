//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Element;

[HandlesBCard(BCardEffect.ElementResistanceFireIncreased)]
[HandlesBCard(BCardEffect.ElementResistanceFireDecreased, Reduces = true)]
[HandlesBCard(BCardEffect.ElementResistancePercentageIncreaseFireRes)]
[HandlesBCard(BCardEffect.ElementResistancePercentageDecreaseFireRes, Reduces = true)]
public sealed class FireResistance : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.ResistFire += context.Value;
}
