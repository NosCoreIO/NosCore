//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Gauge;

// The card burns fuel at its interval for the damage it adds, and gives way to a weaker one once the bar is empty.
[HandlesBCard(BCardEffect.FuelPointsSpentForDamageNegated)]
public sealed class FuelBurnForDamage : IBCardStatEffect, IBCardPulseEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.DamageDealt += context.Second;

    public static void Apply(in BCardPulseContext context) => context.Totals.GaugePoints -= context.Times * context.Card.FirstData;
}
