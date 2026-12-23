//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.BCardEffects.Critical;

// "Provides a %s%% chance that %s causes a critical hit": the bearer is marked for one skill.
[HandlesBCard(BCardEffect.LordHatusNamedEffectCriticalChance)]
public sealed class CriticalFromSkill : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        (context.Totals.CriticalFromSkills ??= []).Add(new SkillBonus((short)context.Card.SecondData, 0, context.First));
}
