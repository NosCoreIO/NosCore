//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Defence;

[HandlesBCard(BCardEffect.DodgeAndDefencePercentDefenceIncreased)]
[HandlesBCard(BCardEffect.DodgeAndDefencePercentDefenceReduced, Reduces = true)]
[HandlesBCard(BCardEffect.ItemDefenceIncreased)]
public sealed class DefencePercent : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.DefencePercent += context.Value;
}
