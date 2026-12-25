//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService;

// What the shell options of both players do to a hit between them.
public static class PvpShellRolls
{
    // Each "ignores ... resistance in PvP" option works one hit in four.
    private const int IgnoreResistanceChance = 25;

    // "Increases PvP damage by %s%% with a probability of 15%%".
    private const int OccasionalDamageChance = 15;

    // The armour shell's dodge works on magic too, and gives way to the attacker's "always hit"
    // weapon shell option the way the type 16 dodge gives way to the type 16 hit.
    public static bool Dodges(IRandomProvider random, CombatStats attacker, CombatStats defender, AttackKind kind)
    {
        var chance = defender.PvpShell.DodgeChance(kind);
        return chance > 0 && !attacker.PvpShell.AlwaysHits && random.NextDouble() * 100 < chance;
    }

    public static (CombatStats Attacker, CombatStats Defender) Apply(IRandomProvider random, CombatStats attacker, CombatStats defender)
    {
        var shell = attacker.PvpShell;
        var defenceIncrease = defender.PvpShell.DefenceIncrease;
        int Reduced(int defence) =>
            defence * (100 + defenceIncrease) / 100 * Math.Max(0, 100 - shell.EnemyDefenceReduction) / 100;
        int Resistance(int resistance, bool ignores) =>
            ignores && random.NextDouble() * 100 < IgnoreResistanceChance ? 0 : resistance;

        return (
            attacker with
            {
                EnemyFireResistance = attacker.EnemyFireResistance + shell.EnemyFireResistance,
                EnemyWaterResistance = attacker.EnemyWaterResistance + shell.EnemyWaterResistance,
                EnemyLightResistance = attacker.EnemyLightResistance + shell.EnemyLightResistance,
                EnemyDarkResistance = attacker.EnemyDarkResistance + shell.EnemyDarkResistance,
                GuaranteedHitChance = shell.AlwaysHits ? 100 : attacker.GuaranteedHitChance,
                ChanceDamage = shell.OccasionalDamagePercent > 0
                    ? [.. attacker.ChanceDamage ?? [], new ChanceDamage(OccasionalDamageChance, shell.OccasionalDamagePercent)]
                    : attacker.ChanceDamage,
            },
            defender with
            {
                DefenceDodge = defender.DefenceDodge * Math.Max(0, 100 + defender.PvpDodgePercent) / 100,
                DistanceDefenceDodge = defender.DistanceDefenceDodge * Math.Max(0, 100 + defender.PvpDodgePercent) / 100,
                Defence = Reduced(defender.Defence),
                DistanceDefence = Reduced(defender.DistanceDefence),
                MagicDefence = Reduced(defender.MagicDefence),
                ArmourDefence = Reduced(defender.ArmourDefence),
                ArmourDistanceDefence = Reduced(defender.ArmourDistanceDefence),
                ArmourMagicDefence = Reduced(defender.ArmourMagicDefence),
                FireResistance = Resistance(defender.FireResistance, shell.IgnoresFireResistance),
                WaterResistance = Resistance(defender.WaterResistance, shell.IgnoresWaterResistance),
                LightResistance = Resistance(defender.LightResistance, shell.IgnoresLightResistance),
                DarkResistance = Resistance(defender.DarkResistance, shell.IgnoresDarkResistance),
            });
    }
}
