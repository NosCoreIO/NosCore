//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.BattleService;

// Given a primary target, walks the map instance for everyone else the skill should also
// damage. Single-target skills return exactly one entity; AOE skills walk monsters/NPCs
// via MapInstance and players via ISessionRegistry (since players aren't in the ECS
// query path yet). Each candidate must pass the same BattleService.CanAttack rule as the
// primary target.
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
        results.RemoveAll(target => target.VisualType != VisualType.Player && holder.FightsForPlayers() == target.FightsForPlayers()
            || target.VisualType == holder.VisualType && target.VisualId == holder.VisualId);
        return results;
    }

    public IReadOnlyList<IAliveEntity> ResolveAlliesAround(IAliveEntity holder, MapInstance mapInstance, int range)
    {
        var results = new List<IAliveEntity>();
        foreach (var monster in mapInstance.EnumerateMonsters())
        {
            if (IsAlly(holder, monster) && WithinRange(holder.PositionX, holder.PositionY, monster.PositionX, monster.PositionY, range))
            {
                results.Add(monster);
            }
        }

        foreach (var session in sessionRegistry.GetClientSessionsByMapInstance(mapInstance.MapInstanceId))
        {
            if (session.HasPlayerEntity && IsAlly(holder, session.Character)
                && WithinRange(holder.PositionX, holder.PositionY, session.Character.PositionX, session.Character.PositionY, range))
            {
                results.Add(session.Character);
            }
        }

        return results;
    }

    private static bool IsAlly(IAliveEntity holder, IAliveEntity other) =>
        other.IsAlive && !(other.VisualType == holder.VisualType && other.VisualId == holder.VisualId)
        && holder.FightsForPlayers() == other.FightsForPlayers()
        && (holder is not PlayerComponentBundle || other is not PlayerComponentBundle || !BattleService.CanAttack(holder, other));

    private void CollectInArea(IAliveEntity attacker, MapInstance mapInstance, HashSet<(short X, short Y)>? cells,
        short cx, short cy, int range, IAliveEntity? primaryTarget, List<IAliveEntity> results)
    {
        foreach (var monster in mapInstance.EnumerateMonsters())
        {
            if (primaryTarget != null && monster.VisualId == primaryTarget.VisualId && monster.VisualType == primaryTarget.VisualType) continue;
            // A monster's area spares itself and the monsters on its side.
            if (monster.VisualType == attacker.VisualType && monster.VisualId == attacker.VisualId) continue;
            if (attacker.VisualType != VisualType.Player && monster.FightsForPlayers() == attacker.FightsForPlayers()) continue;
            if (!BattleService.CanAttack(attacker, monster)) continue;
            if (IsHit(cells, cx, cy, monster.PositionX, monster.PositionY, range))
            {
                results.Add(monster);
            }
        }

        foreach (var session in sessionRegistry.GetClientSessionsByMapInstance(mapInstance.MapInstanceId))
        {
            if (!session.HasPlayerEntity) continue;
            var player = session.Character;
            var isPrimary = primaryTarget != null && player.VisualId == primaryTarget.VisualId && primaryTarget.VisualType == VisualType.Player;
            var isAttacker = player.VisualId == attacker.VisualId && attacker.VisualType == VisualType.Player;
            if (!isPrimary && !isAttacker && BattleService.CanAttack(attacker, player)
                && IsHit(cells, cx, cy, player.PositionX, player.PositionY, range))
            {
                results.Add(player);
            }

            // A player's partner and pet stand in the area as the player does.
            foreach (var mate in player.Mates.Values)
            {
                if (mate.Entity is not { IsAlive: true } entity || !ReferenceEquals(entity.MapInstance, mapInstance)) continue;
                if (primaryTarget != null && entity.VisualId == primaryTarget.VisualId && primaryTarget.VisualType == entity.VisualType) continue;
                if (BattleService.CanAttack(attacker, entity) && IsHit(cells, cx, cy, entity.PositionX, entity.PositionY, range))
                {
                    results.Add(entity);
                }
            }
        }
    }

    private static bool IsHit(HashSet<(short X, short Y)>? cells, short cx, short cy, short x,
        short y, int range)
    {
        return cells != null ? cells.Contains((x, y)) : WithinRange(cx, cy, x, y, range);
    }

    private static bool WithinRange(short cx, short cy, short x, short y, int range)
    {
        return Math.Abs(cx - x) <= range && Math.Abs(cy - y) <= range;
    }
}
