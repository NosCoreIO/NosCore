//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Defence;

[HandlesBCard(BCardEffect.CalculatingLevelRangedDefenceIncreased)]
[HandlesBCard(BCardEffect.CalculatingLevelRangedDefenceReduced, Reduces = true)]
public sealed class RangedDefencePercent : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.DefenceRangedPercent += context.Value;
}
