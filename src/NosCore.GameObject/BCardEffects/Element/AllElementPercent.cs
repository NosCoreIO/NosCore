//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Element;

[HandlesBCard(BCardEffect.ElementPercentageIncreaseAllElements)]
[HandlesBCard(BCardEffect.ElementPercentageDecreaseAllElements, Reduces = true)]
public sealed class AllElementPercent : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.ElementPercentAll += context.Value;
}
