//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Experience;

[HandlesBCard(BCardEffect.ItemExpIncreased)]
[HandlesBCard(BCardEffect.IncreaseXpGain)]
[HandlesBCard(BCardEffect.NormalAndJobExpIncreased)]
[HandlesBCard(BCardEffect.ItemExpIncreasedNegated, Reduces = true)]
[HandlesBCard(BCardEffect.DecreaseXpGain, Reduces = true)]
[HandlesBCard(BCardEffect.NormalAndJobExpIncreasedNegated, Reduces = true)]
public sealed class ExperienceGain : IBCardExperienceEffect
{
    public static void Apply(in BCardLineContext<ExperienceTotals> context) => context.Totals.Experience += context.Value;
}
