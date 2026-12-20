//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Defence;

[HandlesBCard(BCardEffect.CalculatingLevelMagicDefenceIncreased)]
[HandlesBCard(BCardEffect.CalculatingLevelMagicDefenceReduced, Reduces = true)]
public sealed class MagicDefencePercent : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.DefenceMagicPercent += context.Value;
}
