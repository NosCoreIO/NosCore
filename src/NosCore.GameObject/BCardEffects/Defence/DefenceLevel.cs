//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Defence;

[HandlesBCard(BCardEffect.DefenceDefenceLevelIncreased)]
[HandlesBCard(BCardEffect.DefenceDefenceLevelDecreased, Reduces = true)]
public sealed class DefenceLevel : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.DefenceLevel += context.Value;
}
