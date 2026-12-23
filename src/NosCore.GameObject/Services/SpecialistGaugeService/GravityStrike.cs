//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.SpecialistGaugeService;

internal static class GravityStrike
{
    public static GaugeStrike Prepare(SkillInfo skill, int gravity, int antiGravity) =>
        skill.BCards.FirstOrDefault(b => b.Effect() == BCardEffect.HeatAndGravityDamageFromGravityPool) is { } collapse
            ? new GaugeStrike(
                skill with { DamagePercent = GaugeStrike.Raise(skill.DamagePercent, (gravity + antiGravity) * collapse.FirstData / 100) },
                gravity, antiGravity)
            : new GaugeStrike(skill);
}
