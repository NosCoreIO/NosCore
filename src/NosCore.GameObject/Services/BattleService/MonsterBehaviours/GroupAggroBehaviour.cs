//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.PathFinder.Interfaces;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.BattleService.MonsterBehaviours;

// A group member that is not fighting joins whatever another member of its group is
// fighting, once that target comes within its own notice range.
public sealed class GroupAggroBehaviour(
    IAggroService aggroService,
    IMonsterTargetResolver targets,
    IHeuristic distanceCalculator) : IMonsterBehaviour
{
    public int Order => 500;

    public ValueTask<BehaviourOutcome> RunAsync(INonPlayableEntity entity, IAliveEntity? target)
    {
        if (target == null && entity.NpcMonster.GroupAttack != (byte)GroupAttackType.None
            && TargetOfGroup(entity) is { } groupTarget)
        {
            aggroService.AddThreat(entity, groupTarget, 1);
            target = targets.CurrentTarget(entity);
        }

        return ValueTask.FromResult(BehaviourOutcome.PassOn(target));
    }

    private IAliveEntity? TargetOfGroup(INonPlayableEntity entity)
    {
        var map = entity.MapInstance;
        if (map == null) return null;

        var range = (int)Math.Max(entity.NpcMonster.NoticeRange, (short)1);
        if (entity.VisualType == VisualType.Npc)
        {
            foreach (var npc in map.EnumerateNpcs())
            {
                if (TargetOfMember(entity, npc, range) is { } target) return target;
            }
            return null;
        }

        foreach (var monster in map.EnumerateMonsters())
        {
            if (TargetOfMember(entity, monster, range) is { } target) return target;
        }
        return null;
    }

    private IAliveEntity? TargetOfMember<TMember>(INonPlayableEntity entity, TMember member, int range)
        where TMember : INonPlayableEntity
    {
        if (member.VisualId == entity.VisualId || !member.IsAlive || !SameGroup(entity.NpcMonster, member.NpcMonster)
            || member.FightsForPlayers() != entity.FightsForPlayers())
        {
            return null;
        }

        var aggro = aggroService.Current(member);
        if (!aggro.HasTarget) return null;

        var target = targets.Resolve(entity, aggro.TargetVisualType, aggro.TargetVisualId);
        if (target is not { IsAlive: true } || target.VisualType == entity.VisualType) return null;

        var d = distanceCalculator.GetDistance(
            (entity.PositionX, entity.PositionY),
            (target.PositionX, target.PositionY));
        if (targets.IsOutOfSight(target, d))
        {
            return null;
        }

        return d <= range ? target : null;
    }

    private static bool SameGroup(NpcMonsterDto entity, NpcMonsterDto? other)
    {
        if (other == null || other.GroupAttack != entity.GroupAttack) return false;

        return (GroupAttackType)entity.GroupAttack switch
        {
            GroupAttackType.SameRace => other.Race == entity.Race,
            GroupAttackType.SameIcon => other.IconId == entity.IconId,
            _ => false
        };
    }
}
