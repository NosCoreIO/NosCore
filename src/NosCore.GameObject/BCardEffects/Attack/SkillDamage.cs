//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.BCardEffects.Attack;

// Damage of the skill SecondData names.
[HandlesBCard(BCardEffect.AbsorptionAndPowerSkillDamageIncreasedSkill)]
[HandlesBCard(BCardEffect.AbsorptionAndPowerSkillDamageDecreasedSkill, Reduces = true)]
public sealed class SkillDamage : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        (context.Totals.SkillBonuses ??= []).Add(new SkillBonus((short)context.Card.SecondData, context.First, 0));
}
