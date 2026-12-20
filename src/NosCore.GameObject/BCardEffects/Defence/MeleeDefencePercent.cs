//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Defence;

[HandlesBCard(BCardEffect.CalculatingLevelMeleeDefenceIncreased)]
[HandlesBCard(BCardEffect.CalculatingLevelMeleeDefenceReduced, Reduces = true)]
public sealed class MeleeDefencePercent : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.DefenceMeleePercent += context.Value;
}
