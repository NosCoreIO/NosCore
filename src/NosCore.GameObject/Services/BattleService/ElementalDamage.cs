//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService;

// The share of a hit that comes from its element: the attacker's element rate against the target's
// resistance, scaled by how the two elements match up.
public static class ElementalDamage
{
    // Element matchup boosts: attackerElement x defenderElement → multiplier. 0 means
    // "no element".
    private static readonly double[,] ElementalBoost =
    {
        //            none  fire water light dark
        /* none */  { 1.0,  1.0, 1.0, 1.0,  1.0  },
        /* fire */  { 1.3,  1.0, 2.0, 1.0,  1.5  },
        /* water */ { 1.3,  2.0, 1.0, 1.5,  1.0  },
        /* light */ { 1.3,  1.5, 1.0, 1.0,  3.0  },
        /* dark */  { 1.3,  1.0, 1.5, 3.0,  1.0  },
    };

    public static int Compute(CombatStats attacker, CombatStats defender, SkillInfo skill, int attack)
    {
        var attackElement = HitElement(attacker, skill);
        if (attackElement == 0)
        {
            return 0;
        }

        var elementalBoost = ElementalBoost[Math.Min(attackElement, (byte)4), Math.Min(defender.Element, (byte)4)];

        // The defender's own resistance, plus what the attacker does to it (type 14). A
        // "reduces the enemy's fire resistance by 20" arrives as -20, so the two simply add.
        var monsterResistance = attackElement switch
        {
            1 => defender.FireResistance + attacker.EnemyFireResistance,
            2 => defender.WaterResistance + attacker.EnemyWaterResistance,
            3 => defender.LightResistance + attacker.EnemyLightResistance,
            4 => defender.DarkResistance + attacker.EnemyDarkResistance,
            _ => 0,
        };

        // A neutral skill borrows the fairy's element without its rate, so only flat points count.
        var rate = skill.Element == 0 ? 0 : attacker.ElementRate + attacker.ElementRateSp;
        var elementalDamage = (attack + 100) * (rate / 100.0) + attacker.ElementalAttack;
        elementalDamage = elementalDamage / 100.0 * (100 - monsterResistance) * elementalBoost * (100 + attacker.ElementPercent) / 100.0;
        return (int)Math.Max(0, elementalDamage);
    }

    // A skill carries the attacker's element when it has the same one, and so does a neutral skill of a
    // player who is not transformed.
    public static byte HitElement(CombatStats attacker, SkillInfo skill) =>
        !attacker.ElementNullified
        && (skill.Element == attacker.Element || (skill.Element == 0 && attacker is { IsPlayer: true, IsTransformed: false }))
            ? attacker.Element
            : (byte)0;
}
