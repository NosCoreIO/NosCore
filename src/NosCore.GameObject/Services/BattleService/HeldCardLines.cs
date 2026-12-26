//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService;

// Some lines of a skill name, in their third value, a card its caster must hold for them to count.
public static class HeldCardLines
{
    public static bool Counts(this IBuffService buffs, IAliveEntity caster, BCardDto line) =>
        !NamesHeldCard(line) || buffs.HasBuff(caster, (short)line.ThirdData);

    public static IReadOnlyList<BCardDto> CountingLines(this IBuffService buffs, IAliveEntity caster, IReadOnlyList<BCardDto> lines) =>
        lines.Any(NamesHeldCard) ? lines.Where(line => buffs.Counts(caster, line)).ToList() : lines;

    private static bool NamesHeldCard(BCardDto line) => line.SkillVNum != null && line.ThirdData > 0
        && line.Effect() is (BCardEffect.SkillCooldownResetChance or BCardEffect.SummonsSummons or BCardEffect.DrainAndStealLeechEnemyMp);
}
