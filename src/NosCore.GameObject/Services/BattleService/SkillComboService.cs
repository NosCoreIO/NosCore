//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using NodaTime;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService;

// A skill with combo rows (most basic attacks) changes its animation and hits harder on given uses of a streak.
// Another skill, a miss or a pause ends the streak, and reaching the last combo row starts it over.
public sealed class SkillComboService(List<ComboDto> combos, IClock clock) : ISkillComboService, ISingletonService
{
    private static readonly Duration LongestPause = Duration.FromSeconds(3);

    // What each combo row adds to the attack. No recording shows a third row, which only two skills have, so it
    // keeps the second one's.
    private static readonly int[] RowAttackPercent = [5, 15];

    private readonly IReadOnlyDictionary<short, ComboDto[]> _bySkill = combos
        .GroupBy(c => c.SkillVNum)
        .ToDictionary(g => g.Key, g => g.OrderBy(c => c.Hit).ToArray());

    public SkillInfo? Advance(PlayerComponentBundle player, SkillInfo skill)
    {
        var now = clock.GetCurrentInstant();
        var goesOn = player.ComboSkillVnum == skill.SkillVnum && now - player.ComboUsedAt <= LongestPause;
        player.ComboSkillVnum = skill.SkillVnum;
        player.ComboUsedAt = now;
        player.ComboHit = (short)(goesOn ? player.ComboHit + 1 : 1);
        if (!_bySkill.TryGetValue(skill.SkillVnum, out var rows))
        {
            return null;
        }

        var row = Array.FindIndex(rows, c => c.Hit == player.ComboHit);
        if (row < 0)
        {
            return null;
        }

        if (row == rows.Length - 1)
        {
            player.ComboHit = 0;
        }

        return skill with
        {
            AttackAnimation = rows[row].Animation,
            Effect = rows[row].Effect,
            AttackPercent = skill.AttackPercent + RowAttackPercent[Math.Min(row, RowAttackPercent.Length - 1)],
            FirstOfStreak = skill,
        };
    }

    public void Break(PlayerComponentBundle player) => player.ComboHit = 0;
}
