//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.ComponentModel;
using System.Linq;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService.DamageSteps;

[Description("Rolls whether the hit is critical and how much it adds. Magic never is.")]
public sealed class CriticalRoll(IRandomProvider random) : IDamageStep
{
    public void Apply(DamageRoll roll)
    {
        ref readonly var attacker = ref roll.Attacker;
        ref readonly var defender = ref roll.Defender;
        if (roll.Profile.Kind == AttackKind.Magical || attacker.CriticalChanceOverride == 0 || defender.CriticalReceivedChanceOverride == 0
            || (!CritsAsMarked(roll)
                && random.NextDouble() * 100 > Chance(roll.Profile, attacker, defender) + DamageModifiers.RaceCriticalBonus(attacker, defender)))
        {
            return;
        }

        var received = defender.CriticalDamageReceived + random.RollPercent(defender.CriticalDamageReceivedChance, int.MinValue, int.MaxValue);
        roll.CriticalBonus = Math.Max(0, roll.Profile.MainCritHit * (100 + received) / 100.0) / 100.0;
    }

    private bool CritsAsMarked(DamageRoll roll) =>
        roll.Defender.CriticalFromSkills?.Any(mark => mark.SkillVnum == roll.Skill.SkillVnum && random.RollsPercent(mark.CriticalChance)) == true;

    // An override from either side replaces the stats; the higher one wins.
    private static int Chance(AttackProfile profile, in CombatStats attacker, in CombatStats defender) =>
        (attacker.CriticalChanceOverride, defender.CriticalReceivedChanceOverride) switch
        {
            (null, null) => profile.MainCritChance + defender.CriticalReceivedChance,
            var (inflicted, received) => Math.Max(inflicted ?? 0, received ?? 0),
        };
}
