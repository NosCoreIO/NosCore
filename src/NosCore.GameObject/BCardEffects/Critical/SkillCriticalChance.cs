//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.BCardEffects.Critical;

// Critical chance of the skill SecondData names.
[HandlesBCard(BCardEffect.AbsorptionAndPowerSkillCriticalIncreasedSkill)]
[HandlesBCard(BCardEffect.AbsorptionAndPowerSkillCriticalDecreasedSkill, Reduces = true)]
public sealed class SkillCriticalChance : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        (context.Totals.SkillBonuses ??= []).Add(new SkillBonus((short)context.Card.SecondData, 0, context.First));
}
