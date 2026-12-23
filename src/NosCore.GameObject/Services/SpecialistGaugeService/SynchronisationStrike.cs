//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.SpecialistGaugeService;

internal static class SynchronisationStrike
{
    public static GaugeStrike Prepare(SkillInfo skill, int level) => new(skill with
    {
        DamagePercent = GaugeStrike.Raise(skill.DamagePercent, level * skill.BCards
            .Where(b => b.Effect() == BCardEffect.HeroSummonAndSyncFinalDamagePerSyncBuffLevel)
            .Sum(b => b.FirstData)),
    });
}
