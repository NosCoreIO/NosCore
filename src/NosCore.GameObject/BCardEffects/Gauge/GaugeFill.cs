//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;

namespace NosCore.GameObject.BCardEffects.Gauge;

[HandlesBCard(BCardEffect.TokenSystemGaugeIncrease)]
[HandlesBCard(BCardEffect.HeatAndGravityGainSharpness)]
[HandlesBCard(BCardEffect.HeatAndGravityLoseSharpness)]
[HandlesBCard(BCardEffect.HeatAndGravityGainGravity)]
[HandlesBCard(BCardEffect.HeatAndGravityGainAntiGravity)]
[HandlesBCard(BCardEffect.SquadAndGravityGravPointsReduced)]
[HandlesBCard(BCardEffect.SquadAndGravityAntiGravPointsReduced)]
[HandlesBCard(BCardEffect.FuelPointsGainHeat)]
[HandlesBCard(BCardEffect.FuelPointsLoseHeat)]
[HandlesBCard(BCardEffect.MaxMpSpentForFuelPoints)]
[HandlesBCard(BCardEffect.SummonAndRecoverHpHolyEnergyFilled)]
[HandlesBCard(BCardEffect.SummonAndRecoverHpHolyEnergyEmptied)]
public sealed class GaugeFill : IBCardPulseEffect
{
    public static void Apply(in BCardPulseContext context)
    {
        var (points, secondPoints) = Points(context.Card);
        context.Totals.GaugePoints += context.Times * points;
        context.Totals.SecondGaugePoints += context.Times * secondPoints;
    }

    // What a line adds to its holder's bar, below zero when it empties it. Only gravity has a second value.
    public static (int Points, int SecondPoints) Points(BCardDto card) => card.Effect() switch
    {
        BCardEffect.TokenSystemGaugeIncrease or BCardEffect.HeatAndGravityGainSharpness or BCardEffect.FuelPointsGainHeat
            or BCardEffect.SummonAndRecoverHpHolyEnergyFilled => (card.FirstData, 0),
        BCardEffect.HeatAndGravityLoseSharpness or BCardEffect.FuelPointsLoseHeat
            or BCardEffect.SummonAndRecoverHpHolyEnergyEmptied => (-card.FirstData, 0),
        BCardEffect.MaxMpSpentForFuelPoints => (card.SecondData, 0),
        BCardEffect.HeatAndGravityGainGravity => (card.FirstData, -card.SecondData),
        BCardEffect.HeatAndGravityGainAntiGravity => (-card.SecondData, card.FirstData),
        BCardEffect.SquadAndGravityGravPointsReduced => (-card.FirstData, 0),
        BCardEffect.SquadAndGravityAntiGravPointsReduced => (0, -card.FirstData),
        _ => (0, 0),
    };
}
