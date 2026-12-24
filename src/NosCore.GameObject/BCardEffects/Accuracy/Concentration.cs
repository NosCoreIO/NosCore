//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Accuracy;

[HandlesBCard(BCardEffect.TargetMagicalConcentrationIncreased)]
[HandlesBCard(BCardEffect.TargetMagicalConcentrationDecreased, Reduces = true)]
public sealed class Concentration : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.Concentration += context.Value;
}
