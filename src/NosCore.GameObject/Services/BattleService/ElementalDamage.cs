//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.ElementService;
using System;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService;

// The share of a hit that comes from its element: the attacker's element rate against the target's
// resistance, scaled by how the two elements match up.
public static class ElementalDamage
{
    public static int Compute(CombatStats attacker, CombatStats defender, SkillInfo skill, int attack,
        IElementService elements)
    {
        var attackElement = HitElement(attacker, skill);
        if (attackElement == 0)
        {
            return 0;
        }

        var elementalBoost = elements.GetMultiplier(attackElement, defender.Element);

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

        // A player's neutral skill borrows the fairy's element without its rate, so only flat points count.
        var rate = skill.Element == 0 && !attacker.IsMonster ? 0 : attacker.ElementRate + attacker.ElementRateSp;
        var elementalDamage = (attack + 100) * (rate / 100.0) + attacker.ElementalAttack;
        elementalDamage = elementalDamage / 100.0 * (100 - monsterResistance) * elementalBoost * (100 + attacker.ElementPercent) / 100.0;
        return (int)Math.Max(0, elementalDamage);
    }

    // A skill carries the attacker's element when it has the same one, and so does a neutral skill of a
    // monster or of a player who is not transformed.
    public static byte HitElement(CombatStats attacker, SkillInfo skill) =>
        !attacker.ElementNullified
        && (skill.Element == attacker.Element || (skill.Element == 0 && attacker is { IsMonster: true } or { IsPlayer: true, IsTransformed: false }))
            ? attacker.Element
            : (byte)0;
}
