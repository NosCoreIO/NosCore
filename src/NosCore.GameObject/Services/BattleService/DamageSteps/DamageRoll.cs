//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.BattleService.DamageSteps;

// One hit on its way through the steps. The stats are fields because they are too large to copy at each read.
public sealed class DamageRoll(CombatStats attacker, CombatStats defender, SkillInfo skill)
{
    public CombatStats Attacker = attacker;
    public CombatStats Defender = defender;
    public AttackProfile Profile;

    public SkillInfo Skill { get; } = skill;

    public bool Missed { get; set; }

    // The share a critical adds, or null when the hit is not critical.
    public double? CriticalBonus { get; set; }

    // The weapon's own part of the attack, until AttackBonuses adds it.
    public int Weapon { get; set; }

    public int Attack { get; set; }

    // The element the hit carries, 0 for none, and the damage it adds.
    public byte Element { get; set; }

    public int ElementalDamage { get; set; }

    public long Damage { get; set; }

    public bool OnyxDragon { get; set; }

    public bool IsPvp => Attacker.IsPlayer && Defender.IsPlayer;

    public bool IsMonsterOnPet => Attacker.IsMonster && Defender.IsPet;

    public int LevelDifference => Attacker.Morale - (Attacker.IgnoresEnemyMorale ? Defender.Level : Defender.Morale);

    public DamageResult Result => Missed
        ? new DamageResult(0, SuPacketHitMode.Miss)
        : new DamageResult((int)Math.Min(Damage, int.MaxValue),
            CriticalBonus == null ? SuPacketHitMode.SuccessAttack : SuPacketHitMode.CriticalAttack, OnyxDragon);
}
