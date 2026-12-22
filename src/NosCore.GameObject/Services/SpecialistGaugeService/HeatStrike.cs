//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.BCardEffects.Gauge;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.SpecialistGaugeService;

internal static class HeatStrike
{
    public static GaugeStrike Prepare(SkillInfo skill, int heat, bool highlyHeated)
    {
        var lines = highlyHeated
            ? skill.BCards
            : skill.BCards.Where(b => b.Effect() != BCardEffect.HeatPointsPullEnemiesOnHighHeating).ToList();
        var burst = skill.BCards.FirstOrDefault(b => b.Effect() == BCardEffect.HeatAndGravityConsumeHeatForDamage);
        return new GaugeStrike(skill with
        {
            BCards = lines,
            AttackPercent = skill.AttackPercent + skill.BCards
                .Where(b => b.Effect() == BCardEffect.HeatPointsAttackByHeatPoints)
                .Sum(b => HeatScale.Of(b, heat)),
            DamagePercent = burst == null ? skill.DamagePercent : GaugeStrike.Raise(skill.DamagePercent, burst.FirstData * heat / 100),
        }, burst == null ? 0 : heat);
    }
}
