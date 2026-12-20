//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Defence;

[HandlesBCard(BCardEffect.MultDefenceMeleeDefenceIncreased)]
[HandlesBCard(BCardEffect.MultDefenceMeleeDefenceDecreased, Reduces = true)]
public sealed class MeleeDefenceFactor : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.FactorDefenceMelee += context.Value;
}
