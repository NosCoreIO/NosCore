//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Attack;

[HandlesBCard(BCardEffect.HeroSummonAndSyncHeroSummonChanceIncreased)]
public sealed class HeroChanceIncreased : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.HeroChanceIncrease += context.First;
}
