//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Services.BattleService;

// Walks everyone on the map once, whoever they are, and lets Hostility say who may be struck and who may be helped.
public sealed class TargetResolver(ISessionRegistry sessionRegistry) : ITargetResolver
{
    public IReadOnlyList<IAliveEntity> Resolve(IAliveEntity attacker, IAliveEntity primaryTarget, SkillInfo skill)
    {
        if (!skill.IsAoe)
        {
            return new[] { primaryTarget };
        }

        var results = new List<IAliveEntity>(capacity: 8) { primaryTarget };
        var mapInstance = primaryTarget.MapInstance;
        if (mapInstance == null)
        {
            return results;
        }

        var pattern = SkillCells.Parse(skill.CellPattern);
        var cells = pattern == null ? null
            : skill.CellsAroundTarget
                ? SkillCells.Resolve(pattern, primaryTarget.PositionX, primaryTarget.PositionY,
                    (short)((2 * primaryTarget.PositionX) - attacker.PositionX),
                    (short)((2 * primaryTarget.PositionY) - attacker.PositionY))
                : SkillCells.Resolve(pattern, attacker.PositionX, attacker.PositionY,
                    primaryTarget.PositionX, primaryTarget.PositionY);

        var centre = skill.TargetType == SkillReach.TargetedSkill ? primaryTarget : attacker;
        CollectInArea(attacker, mapInstance, cells, centre.PositionX, centre.PositionY, skill.TargetRange,
            primaryTarget, results);
        return results;
    }

    public IReadOnlyList<IAliveEntity> ResolveArea(IAliveEntity attacker, MapInstance mapInstance, short x, short y,
        SkillInfo skill)
    {
        var results = new List<IAliveEntity>(capacity: 8);
        CollectInArea(attacker, mapInstance, null, x, y, skill.TargetRange, null, results);
        return skill.BCards.Any(b => b.Effect() == BCardEffect.FalconSkillFalconFocusLowestHp)
            && results.MinBy(t => t.Hp) is { } weakest
            ? [weakest]
            : results;
    }

    public IReadOnlyList<IAliveEntity> ResolveAround(IAliveEntity holder, MapInstance mapInstance, int range)
    {
        var results = new List<IAliveEntity>();
        CollectInArea(holder, mapInstance, null, holder.PositionX, holder.PositionY, range, null, results);
        return results;
    }

    public IReadOnlyList<IAliveEntity> ResolveAroundBody(IAliveEntity holder, MapInstance mapInstance, int range) =>
        Everyone(mapInstance).Where(other => WithinRange(holder.PositionX, holder.PositionY, other.PositionX, other.PositionY, range)
            && !IsSame(holder, other) && !IsQuestGiver(other)
            && Hostility.CanBeStruck(holder, other)).ToList();

    public IReadOnlyList<IAliveEntity> ResolveAlliesAround(IAliveEntity holder, MapInstance mapInstance, int range) =>
        FriendsAround(holder, mapInstance, range).Where(friend => friend is PlayerComponentBundle or MonsterComponentBundle).ToList();

    public IReadOnlyList<IAliveEntity> ResolveSupported(IAliveEntity caster, IAliveEntity recipient, MapInstance mapInstance,
        SkillInfo skill)
    {
        if (skill.SupportsTeam)
        {
            return [caster, .. Team(caster, mapInstance)];
        }

        if (skill.TargetType != SkillReach.SelfSkill || skill.HitType != TargetHitType.SingleAoeTargetHit)
        {
            return [recipient];
        }

        // A monster's and an NPC's group skills help their own kind; everyone else's help players, NosMates and
        // the NPCs that fight or walk about, not the shopkeepers.
        return [caster, .. FriendsAround(caster, mapInstance, skill.TargetRange).Where(friend => caster switch
        {
            MonsterComponentBundle => friend is MonsterComponentBundle,
            NpcComponentBundle => friend is NpcComponentBundle,
            _ => friend is PlayerComponentBundle or MateComponentBundle || friend is NpcComponentBundle npc && (npc.IsHostile || npc.IsMoving || npc.IsEscort),
        })];
    }

    public bool CanSupport(IAliveEntity caster, IAliveEntity recipient) =>
        IsSame(caster, recipient) || Hostility.AreFriends(caster, recipient, sessionRegistry);

    private IEnumerable<IAliveEntity> Team(IAliveEntity caster, MapInstance mapInstance)
    {
        if (caster is not (PlayerComponentBundle or MateComponentBundle)
            || caster.ControllingPlayer(sessionRegistry) is not { } owner)
        {
            return [];
        }

        return owner.Mates.Values.Select(mate => mate.Entity).OfType<IAliveEntity>().Prepend(owner)
            .Where(member => member.IsAlive && ReferenceEquals(member.MapInstance, mapInstance) && !IsSame(member, caster));
    }

    private IEnumerable<IAliveEntity> FriendsAround(IAliveEntity helper, MapInstance mapInstance, int range) =>
        Everyone(mapInstance).Where(other => other.IsAlive && !IsSame(helper, other)
            && WithinRange(helper.PositionX, helper.PositionY, other.PositionX, other.PositionY, range)
            && Hostility.AreFriends(helper, other, sessionRegistry));

    private IEnumerable<IAliveEntity> Everyone(MapInstance mapInstance)
    {
        foreach (var monster in mapInstance.EnumerateMonsters())
        {
            yield return monster;
        }

        foreach (var npc in mapInstance.EnumerateNpcs())
        {
            yield return npc;
        }

        foreach (var session in sessionRegistry.GetClientSessionsByMapInstance(mapInstance.MapInstanceId))
        {
            if (!session.HasPlayerEntity)
            {
                continue;
            }

            var player = session.Character;
            yield return player;
            foreach (var mate in player.Mates.EnumerateValues())
            {
                if (mate.Entity is { } entity && ReferenceEquals(entity.MapInstance, mapInstance))
                {
                    yield return entity;
                }
            }
        }
    }

    private void CollectInArea(IAliveEntity attacker, MapInstance mapInstance, HashSet<(short X, short Y)>? cells,
        short cx, short cy, int range, IAliveEntity? primaryTarget, List<IAliveEntity> results)
    {
        if (!Hostility.CanCast(attacker))
        {
            return;
        }

        // Where it stands comes first: most of a crowded map is out of reach.
        results.AddRange(Everyone(mapInstance).Where(entity => IsHit(cells, cx, cy, entity, range)
            && !IsSame(entity, attacker)
            && (primaryTarget == null || !IsSame(entity, primaryTarget))
            && !IsQuestGiver(entity)
            && Hostility.CanBeStruck(attacker, entity)));
    }

    // Struck only by an attack aimed at it: an area skill on the wave it called must not cost the player the next one.
    private static bool IsQuestGiver(IAliveEntity entity) =>
        entity is MonsterComponentBundle { NpcMonster.SummonsForQuestId: not null };

    private static bool IsSame(IAliveEntity one, IAliveEntity other) =>
        one.VisualId == other.VisualId && one.VisualType == other.VisualType;

    private static bool IsHit(HashSet<(short X, short Y)>? cells, short cx, short cy, IAliveEntity entity, int range)
    {
        return cells != null ? cells.Contains((entity.PositionX, entity.PositionY))
            : WithinRange(cx, cy, entity.PositionX, entity.PositionY, range + SkillReach.SizeOf(entity));
    }

    // An area is a square with its corners cut off.
    private static bool WithinRange(short cx, short cy, short x, short y, int range)
    {
        return Math.Abs(cx - x) <= range && Math.Abs(cy - y) <= range && Math.Abs(cx - x) + Math.Abs(cy - y) <= 2 * ((2 * range + 1) / 3) + 1;
    }
}
