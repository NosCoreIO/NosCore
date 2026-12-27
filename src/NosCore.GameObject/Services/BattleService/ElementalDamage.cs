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

        // An NPC without an element takes a monster's plainly, where players, mates and monsters without one take more.
        var elementalBoost = attacker.IsMonster && defender is { IsNpc: true, Element: 0 }
            ? 1
            : elements.GetMultiplier(attackElement, defender.Element);

        // The defender's own resistance, plus what the attacker does to it (type 14). A
        // "reduces the enemy's fire resistance by 20" arrives as -20, so the two simply add.
        var monsterResistance = attackElement switch
        {
            1 => Resistance(defender.FireResistance + attacker.EnemyFireResistance, defender.FireResistancePercent),
            2 => Resistance(defender.WaterResistance + attacker.EnemyWaterResistance, defender.WaterResistancePercent),
            3 => Resistance(defender.LightResistance + attacker.EnemyLightResistance, defender.LightResistancePercent),
            4 => Resistance(defender.DarkResistance + attacker.EnemyDarkResistance, defender.DarkResistancePercent),
            _ => 0,
        };

        // A player's neutral skill borrows the fairy's element without its rate, so only flat points count.
        var rate = skill.Element == 0 && !attacker.IsMonster ? 0 : attacker.ElementRate + attacker.ElementRateSp;
        var elementalDamage = (attack + 100) * (rate / 100.0) + attacker.ElementalAttack;
        elementalDamage = elementalDamage / 100.0 * (100 - monsterResistance) * elementalBoost * (100 + attacker.ElementPercent) / 100.0;
        return (int)Math.Max(0, elementalDamage);
    }

    public static int Resistance(int points, int percent) => (int)Math.Round(points * (100 + percent) / 100.0);

    // A skill carries the attacker's element when it has the same one, and so does a neutral skill of a
    // monster or of a player who is not transformed.
    public static byte HitElement(CombatStats attacker, SkillInfo skill) =>
        !attacker.ElementNullified
        && (skill.Element == attacker.Element || (skill.Element == 0 && attacker is { IsMonster: true } or { IsPlayer: true, IsTransformed: false }))
            ? attacker.Element
            : (byte)0;
}
