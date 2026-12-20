//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Element;

[HandlesBCard(BCardEffect.ElementResistanceWaterIncreased)]
[HandlesBCard(BCardEffect.ElementResistanceWaterDecreased, Reduces = true)]
[HandlesBCard(BCardEffect.ElementResistancePercentageIncreaseWaterRes)]
[HandlesBCard(BCardEffect.ElementResistancePercentageDecreaseWaterRes, Reduces = true)]
public sealed class WaterResistance : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.ResistWater += context.Value;
}
