//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.BCardEffects.Gauge;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService;

// Distances are the truncated octile distance, the same integer the walk handler and the
// monster AI compare with.
public static class SkillReach
{
    public const byte TargetedSkill = 0;
    public const byte SelfSkill = 1;
    public const byte AllySkill = 2;
    public const byte GroundSkill = 3;

    // The caster may have stepped once between the click and the packet arriving.
    private const int LatencyCells = 1;

    // The server knows a walking target's next cell while the client still draws it up to two cells behind.
    private const int WalkingTargetCells = 2;

    // A skill without a range in its data is a melee one.
    private const int MeleeRange = 1;

    // A targeted or ally skill reaches its range; any other skill is centred on the caster, so the
    // target it names has to stand inside its area. A large monster can be hit from its edge.
    public static bool IsInReach(byte targetType, byte range, short targetRange, int distance, byte targetSize = 0,
        int rangeBonus = 0)
    {
        return targetType is TargetedSkill or AllySkill
            ? IsTargetInReach(range, distance, targetSize, rangeBonus)
            : distance <= targetRange + LatencyCells + targetSize;
    }

    // For the cell a ground skill or a dash names.
    public static bool IsCellInReach(byte range, int distance, int rangeBonus = 0)
    {
        return distance <= Reach(range, rangeBonus) + LatencyCells;
    }

    // For casts that name their targets whatever the skill's target type says, as each entity of a target list.
    public static bool IsTargetInReach(byte range, int distance, byte targetSize = 0, int rangeBonus = 0)
    {
        return distance <= Reach(range, rangeBonus) + WalkingTargetCells + targetSize;
    }

    // An entity a client lists for a splash has to stand within the splash around the skill's target.
    public static bool IsInSplash(short targetRange, int distanceFromTarget, byte targetSize = 0)
    {
        return distanceFromTarget <= targetRange + LatencyCells + targetSize;
    }

    // Pets, partners and NPCs are never larger than their cell, whatever their kind's data says.
    public static byte SizeOf(IAliveEntity entity) => entity is MonsterComponentBundle monster ? monster.NpcMonster.CellSize : (byte)0;

    // Type 72 subtype 3 and type 119 subtype 2: cells the bearer's cards add to or take from the range of its attacks.
    public static int RangeBonus(IBuffService buffs, IAliveEntity entity) =>
        buffs.GetActiveBuffs(entity).SelectMany(b => b.BCards).Sum(b => b.Effect() switch
        {
            BCardEffect.FearSkillAttackRangedIncreased => b.FirstData,
            BCardEffect.FearSkillAttackRangedDecreased => -b.FirstData,
            BCardEffect.HeatPointsAttackRangeByHeatPoints when entity is PlayerComponentBundle heated => HeatScale.Of(b, heated.GaugePoints),
            _ => 0,
        });

    public static bool ChangesRange(BCardEffect effect) => effect is BCardEffect.FearSkillAttackRangedIncreased
        or BCardEffect.FearSkillAttackRangedDecreased or BCardEffect.HeatPointsAttackRangeByHeatPoints;

    // Type 65 subtype 1: an attack that strikes an area strikes a wider one.
    public static short AreaOf(IBuffService buffs, IAliveEntity entity, SkillKind kind, short targetRange) =>
        kind == SkillKind.Attack && targetRange > 0
            ? (short)(targetRange + buffs.GetActiveBuffs(entity).SelectMany(b => b.BCards)
                .Where(b => b.Effect() == BCardEffect.FireCannoneerRangeBuffAoeIncreased).Sum(b => b.FirstData))
            : targetRange;

    // A shortened range still reaches the cell next to the caster.
    private static int Reach(byte range, int rangeBonus) => Math.Max(Math.Max((int)range, MeleeRange) + rangeBonus, MeleeRange);
}
