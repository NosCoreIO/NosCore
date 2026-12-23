//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Experience;

[HandlesBCard(BCardEffect.FairyXpIncreaseIncreaseFairyXpPoints)]
[HandlesBCard(BCardEffect.FairyXpIncreaseIncreaseFairyXpPointsNegated, Reduces = true)]
public sealed class FairyExperienceGain : IBCardExperienceEffect
{
    public static void Apply(in BCardLineContext<ExperienceTotals> context) => context.Totals.FairyExperience += context.Value;
}
