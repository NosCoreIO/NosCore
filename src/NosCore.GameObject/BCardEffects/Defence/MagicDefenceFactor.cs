//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Defence;

[HandlesBCard(BCardEffect.MultDefenceMagicalDefenceIncreased)]
[HandlesBCard(BCardEffect.MultDefenceMagicalDefenceDecreased, Reduces = true)]
public sealed class MagicDefenceFactor : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.FactorDefenceMagical += context.Value;
}
