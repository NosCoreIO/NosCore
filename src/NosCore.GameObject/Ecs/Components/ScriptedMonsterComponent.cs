//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Instances.Abstractions;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;

namespace NosCore.GameObject.Ecs.Components;

// HpThresholds loses each threshold as it is crossed, so a monster healed above one does not run it again.
// A target is one of the monsters a raid room's counter waits for. A held skill is cast only when a script orders it,
// and the ordered skill is the one the monster casts on its next move. A monster with FallsAtPercent dies on the hit
// that leaves it with less than that share of its maximum HP. A newcomer has not yet weighed marching on a soldier.
public record struct ScriptedMonsterComponent(bool IsBonus, Action<IInstanceRun>? DeathStep, Action<IInstanceRun>? HitStep,
    IReadOnlyList<HpThreshold> HpThresholds, bool IsTarget, IReadOnlyList<short>? HeldSkills = null,
    IReadOnlyDictionary<short, SkillSounds>? SkillSounds = null, short? OrderedSkill = null, Leap? Leap = null,
    Action<IInstanceRun>? KillStep = null, short? SummonSpread = null, byte FallsAtPercent = 0,
    bool IsNewcomer = false, IReadOnlyList<short>? Jumps = null);

// A monster in the air: the skill it is winding up, whom it leapt at and, once it is settled, the cell it comes down on.
public readonly record struct Leap(short SkillVNum, VisualType TargetVisualType, long TargetVisualId, (short X, short Y)? Landing = null);
