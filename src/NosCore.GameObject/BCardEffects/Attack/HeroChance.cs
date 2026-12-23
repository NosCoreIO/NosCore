//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Attack;

[HandlesBCard(BCardEffect.HeroSummonAndSyncHeroSummonChanceOnAttackSkill)]
public sealed class HeroChance : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context)
    {
        context.Totals.HeroChance += context.First;
        context.Totals.HeroDamagePercent += context.Second;
        context.Totals.HeroCardId = context.Buff?.CardId ?? 0;
    }
}
