//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Diagnostics.CodeAnalysis;
using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.BattleService.MonsterBehaviours;

public interface IMonsterTargetResolver
{
    // The aggro target. Once it is gone, dead or hidden the aggro is dropped and passes to whoever
    // else has hurt the entity most and is still there to fight; null when nobody is.
    IAliveEntity? CurrentTarget(INonPlayableEntity entity);

    // Monsters, NPCs and players each number their ids on their own, so the id alone can
    // name several entities on one map.
    IAliveEntity? Resolve(INonPlayableEntity entity, VisualType visualType, long visualId);

    bool IsHiddenFrom(INonPlayableEntity entity, IAliveEntity target);

    bool IsOutOfSight(IAliveEntity target, double distance);
}

public sealed class MonsterTargetResolver(
    IAggroService aggroService,
    ISessionRegistry sessionRegistry,
    INpcCombatCatalog catalog,
    IBuffService buffService) : IMonsterTargetResolver, ISingletonService
{
    private const int UnseenBeyond = 5;

    public IAliveEntity? CurrentTarget(INonPlayableEntity entity)
    {
        var aggro = aggroService.Current(entity);
        if (!aggro.HasTarget) return null;

        var target = Resolve(entity, aggro.TargetVisualType, aggro.TargetVisualId);
        if (CanFight(entity, target)) return target;

        aggroService.Clear(entity);
        entity.ChasePath = null;

        if (NextAttacker(entity) is not { } next) return null;

        aggroService.AddThreat(entity, next.Attacker, next.Damage);
        return next.Attacker;
    }

    public bool IsHiddenFrom(INonPlayableEntity entity, IAliveEntity target) =>
        target is PlayerComponentBundle { Invisible: true }
        && !catalog.GetNpcBCards(entity.NpcMonster.NpcMonsterVNum)
            .Any(b => b.Effect() == BCardEffect.SpecialActionsSeeHiddenThings);

    public bool IsOutOfSight(IAliveEntity target, double distance) =>
        distance > UnseenBeyond && target is PlayerComponentBundle
        && buffService.HasEffect(target, BCardEffect.QuestInvisibleBeyondFiveSpaces);

    public IAliveEntity? Resolve(INonPlayableEntity entity, VisualType visualType, long visualId)
    {
        var map = entity.MapInstance;
        if (map == null) return null;

        switch (visualType)
        {
            case VisualType.Player:
                return sessionRegistry.GetClientSessionOnMap(entity.MapInstanceId, visualId) is { } client
                    && client.TryGetCharacter(out var player) && player.VisualId == visualId
                        ? player
                        : null;
            case VisualType.Monster:
                foreach (var monster in map.EnumerateMonsters())
                {
                    if (monster.VisualId == visualId) return monster;
                }
                return null;
            case VisualType.Npc:
                foreach (var session in sessionRegistry.GetClientSessionsByMapInstance(entity.MapInstanceId))
                {
                    if (!session.HasPlayerEntity) continue;
                    foreach (var mate in session.Character.Mates.Values)
                    {
                        if (mate.Entity is { } mateEntity && mateEntity.VisualId == visualId)
                        {
                            return mateEntity;
                        }
                    }
                }
                foreach (var npc in map.EnumerateNpcs())
                {
                    if (npc.VisualId == visualId) return npc;
                }
                return null;
            default:
                return null;
        }
    }

    private bool CanFight(INonPlayableEntity entity, [NotNullWhen(true)] IAliveEntity? target) =>
        target is { IsAlive: true } && !IsHiddenFrom(entity, target);

    // An attacker whose blow landed while the entity was busy with someone else holds no aggro,
    // and would otherwise be forgotten when that someone leaves.
    private (IAliveEntity Attacker, int Damage)? NextAttacker(INonPlayableEntity entity)
    {
        var world = entity.MapInstance?.EcsWorld;
        if (world == null) return null;

        (IAliveEntity Attacker, int Damage)? best = null;
        foreach (var (handle, damage) in entity.HitList)
        {
            if (damage <= (best?.Damage ?? 0) || !world.IsAlive(handle)
                || world.TryGetComponent<EntityIdentityComponent>(handle) is not { } identity
                || identity.VisualType == entity.VisualType)
            {
                continue;
            }

            var attacker = Resolve(entity, identity.VisualType, identity.VisualId);
            if (CanFight(entity, attacker))
            {
                best = (attacker, damage);
            }
        }

        return best;
    }
}
