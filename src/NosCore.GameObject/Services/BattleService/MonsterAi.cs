//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Core.Observability;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.SkillService;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.PathfindingService;
using NosCore.Networking;
using NosCore.PathFinder.Interfaces;
using NosCore.Shared.Enumerations;
using Microsoft.Extensions.Logging;
using NosCore.GameObject.Services.MovementService;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.BattleService;

// Aggro-driven AI for both monsters and NPCs (guards), called from MapInstance's life
// loop every 400ms. Each tick:
//   1. Hostile entities without a target scan NoticeRange for the closest enemy; a
//      group member (GroupAttack) without one takes the target of a fighting member.
//      Two-faction rule — NPCs and players are same-side, monsters the other: NPCs
//      target monsters only, monsters target whichever of player/NPC is closer.
//   2. Once the basic attack is ready, each cooldown-ready skill is rolled against its own cast
//      chance, in random order, and the first that comes up replaces that attack; otherwise the
//      entity attacks with its basic attack skill, or a plain blow when it has none. If the
//      target is within range, enqueue a Hit via IBattleService and stamp the cooldown once the
//      hit was accepted.
//   3. Otherwise step toward the target along a cached JPS path, stopping beside it.
//      Stationary entities (CanWalk=false) never chase but still attack.
// An entity under a Run Away buff (type 40 subtype 41) neither attacks nor chases while it
// lasts: it keeps its aggro target and steps away from it instead.
// A target that leaves, dies or hides hands the aggro to the next one in the hit list who is
// still there. Once the aggro leash expires (aggroService.Current returns HasTarget=false)
// the entity paths back to FirstX/FirstY.
public sealed class MonsterAi : IMonsterAi, ISingletonService
{
    private readonly IBattleService battleService;
    private readonly IAggroService aggroService;
    private readonly IPathfindingService pathfindingService;
    private readonly ISessionRegistry sessionRegistry;
    private readonly IHeuristic distanceCalculator;
    private readonly INpcCombatCatalog catalog;
    private readonly IRandomProvider random;
    private readonly IMonsterChatterService chatter;
    private readonly IClock clock;
    private readonly ILogger<MonsterAi> logger;
    private readonly ILogLanguageLocalizer<LogLanguageKey> logLanguage;
    private readonly ISkillCatalog skillCatalog;
    private readonly IBuffService buffService;

    public MonsterAi(
        IBattleService battleService,
        IAggroService aggroService,
        IPathfindingService pathfindingService,
        ISessionRegistry sessionRegistry,
        IHeuristic distanceCalculator,
        INpcCombatCatalog catalog,
        IRandomProvider random,
        IMonsterChatterService chatter,
        IClock clock,
        ISkillCatalog skillCatalog,
        IBuffService buffService,
        ILogger<MonsterAi> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    {
        this.battleService = battleService;
        this.aggroService = aggroService;
        this.pathfindingService = pathfindingService;
        this.sessionRegistry = sessionRegistry;
        this.distanceCalculator = distanceCalculator;
        this.catalog = catalog;
        this.random = random;
        this.chatter = chatter;
        this.clock = clock;
        this.skillCatalog = skillCatalog;
        this.buffService = buffService;
        this.logger = logger;
        this.logLanguage = logLanguage;
    }

    private static readonly Duration UnreachableRetry = Duration.FromSeconds(2);

    // The exclamation mark the noticed player sees over the monster's head.
    private const int NoticedEffect = 5000;

    // A fighting entity shouts on its own roll each tick, about once every 20 seconds.
    private const int ChatterOdds = 50;

    public async Task<bool> TickAsync(INonPlayableEntity entity)
    {
        if (!entity.IsAlive || entity.NpcMonster == null) return false;

        if (entity.CastingUntil > clock.GetCurrentInstant()) return true;

        if (entity.MapInstance?.EcsWorld.TryGetComponent<FallingMeteoriteComponent>(entity.Entity) is { } meteorite)
        {
            if (meteorite.FallsAt <= clock.GetCurrentInstant())
            {
                await battleService.StrikeAroundItselfAsync(entity, new HitArguments { Skill = skillCatalog.GetSkill(meteorite.SkillVNum) });
            }

            return true;
        }

        var target = CurrentTarget(entity);
        if (target == null && entity.IsHostile)
        {
            var noticed = DetectNearbyEnemy(entity);
            if (noticed != null)
            {
                aggroService.AddThreat(entity, noticed, 1);
                target = CurrentTarget(entity);
                if (noticed is PlayerComponentBundle player && !entity.NpcMonster.NoAggresiveIcon)
                {
                    await player.SendPacketAsync(entity.GenerateEff(NoticedEffect));
                }
            }
        }

        if (target == null && entity.NpcMonster.GroupAttack != (byte)GroupAttackType.None)
        {
            var groupTarget = TargetOfGroup(entity);
            if (groupTarget != null)
            {
                aggroService.AddThreat(entity, groupTarget, 1);
                target = CurrentTarget(entity);
            }
        }

        if (target == null)
        {
            return await TryReturnHomeAsync(entity);
        }

        if (buffService.HasEffect(entity, BCardEffect.SpecialActionsRunAway))
        {
            await RunAwayAsync(entity, target);
            return true;
        }

        if (random.Next(0, ChatterOdds) == 0)
        {
            await chatter.ShoutAsync(entity);
        }

        var basic = BasicAttack(entity);
        var skill = (IsReady(entity, basic) ? PickSkill(entity) : null) ?? basic;
        var distance = (int)distanceCalculator.GetDistance(
            (entity.PositionX, entity.PositionY),
            (target.PositionX, target.PositionY));

        if (distance <= skill.SkillRange || ReachesAroundItself(skill))
        {
            await AttackAsync(entity, target, skill, basic);
        }
        else if (entity.NpcMonster.CanWalk)
        {
            await StepAlongPathAsync(entity, target.PositionX, target.PositionY, cellsToLeave: 1);
        }

        return true;
    }

    // Only the monster's own notice is skipped: a player who hits it still draws its aggro.
    private bool IgnoredUntilAttacked(MapInstance map, PlayerComponentBundle player, double distance) =>
        map.MapInstanceType == MapInstanceType.BaseMapInstance
            && buffService.HasEffect(player, BCardEffect.SpecialBehaviourMonstersIgnoreUntilAttacked)
        || distance > UnseenBeyond && buffService.HasEffect(player, BCardEffect.QuestInvisibleBeyondFiveSpaces);

    private const int UnseenBeyond = 5;

    private bool IsHiddenFrom(INonPlayableEntity entity, IAliveEntity target) =>
        target is PlayerComponentBundle { Invisible: true }
        && !catalog.GetNpcBCards(entity.NpcMonster.NpcMonsterVNum)
            .Any(b => b.Effect() == BCardEffect.SpecialActionsSeeHiddenThings);

    // The aggro target. Once it is gone, dead or hidden the aggro is dropped and passes to whoever
    // else has hurt the entity most and is still there to fight; null when nobody is.
    private IAliveEntity? CurrentTarget(INonPlayableEntity entity)
    {
        var aggro = aggroService.Current(entity);
        if (!aggro.HasTarget) return null;

        var target = ResolveTarget(entity, aggro.TargetVisualType, aggro.TargetVisualId);
        if (CanFight(entity, target)) return target;

        aggroService.Clear(entity);
        entity.ChasePath = null;

        if (NextAttacker(entity) is not { } next) return null;

        aggroService.AddThreat(entity, next.Attacker, next.Damage);
        return next.Attacker;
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

            var attacker = ResolveTarget(entity, identity.VisualType, identity.VisualId);
            if (CanFight(entity, attacker))
            {
                best = (attacker, damage);
            }
        }

        return best;
    }

    private async Task<bool> TryReturnHomeAsync(INonPlayableEntity entity)
    {
        if (!entity.IsMoving) return false;

        // Anywhere the idle drift can reach, it takes over; only a walker pulled further away heads back.
        if (WalkPath.Steps(entity.PositionX, entity.PositionY, entity.FirstX, entity.FirstY) <= Map.Map.WanderLimit)
        {
            entity.ChasePath = null;
            return false;
        }

        return await StepAlongPathAsync(entity, entity.FirstX, entity.FirstY, cellsToLeave: 0);
    }

    // A monster's cooldowns, basic and skill alike, count fifths of a second where a player's skill
    // cooldown counts tenths: no monster casts a skill again sooner than twice its Skill.dat cooldown.
    private const int BasicCooldownStepMs = 200;

    // Paced by the monster's basic cooldown whether it strikes with a skill or a plain blow.
    private ChosenSkill BasicAttack(INonPlayableEntity entity)
    {
        var npcMonster = entity.NpcMonster;
        var cooldownMs = Math.Max(BasicCooldownStepMs, (npcMonster.BasicCooldown + AttackTimeChange(entity)) * BasicCooldownStepMs);
        if (BasicAttackSkill(catalog.GetSkills(npcMonster.NpcMonsterVNum)) is { } basic
            && skillCatalog.GetSkill(basic.SkillVNum) is { } dto)
        {
            return new ChosenSkill(
                SkillVnum: BasicAttackKey,
                CastId: dto.CastId,
                SkillRange: Math.Max(1, (int)dto.Range),
                CooldownMs: cooldownMs,
                CastTimeMs: dto.CastTime * 100,
                Skill: dto);
        }

        return new ChosenSkill(
            SkillVnum: BasicAttackKey,
            CastId: 0,
            SkillRange: Math.Max(1, (int)npcMonster.BasicRange),
            CooldownMs: cooldownMs);
    }

    private static NpcMonsterSkillDto? BasicAttackSkill(IReadOnlyList<NpcMonsterSkillDto> skills)
    {
        for (var i = 0; i < skills.Count; i++)
        {
            if (skills[i].IsBasicAttack)
            {
                return skills[i];
            }
        }

        return null;
    }

    // The cooldown slot the basic attack is stamped under; no skill has vnum 0.
    private const short BasicAttackKey = 0;

    private bool IsReady(INonPlayableEntity entity, ChosenSkill skill) =>
        entity.MapInstance?.EcsWorld.TryGetComponent<SkillCooldownComponent>(entity.Entity) is not { } cooldowns
        || !cooldowns.NextUsableAt.TryGetValue(skill.SkillVnum, out var readyAt)
        || readyAt <= clock.GetCurrentInstant();

    // Steps added to or taken off the time between basic attacks, as the basic cooldown counts them.
    private int AttackTimeChange(INonPlayableEntity entity)
    {
        var change = 0;
        foreach (var buff in buffService.GetActiveBuffs(entity))
        {
            for (var i = 0; i < buff.BCards.Count; i++)
            {
                var bCard = buff.BCards[i];
                switch (bCard.Effect())
                {
                    case BCardEffect.ModeAttackTimeIncreased: change += Math.Abs(bCard.FirstData); break;
                    case BCardEffect.ModeAttackTimeDecreased: change -= Math.Abs(bCard.FirstData); break;
                }
            }
        }

        return change;
    }

    // Returns the closest qualifying enemy within NoticeRange. Two-faction rule:
    // NPCs and players are on one side, monsters on the other. NPCs and the monsters
    // summoned to their side scan the monster pool; monsters scan both players and
    // NPCs and just take the closest, no player preference.
    private IAliveEntity? DetectNearbyEnemy(INonPlayableEntity entity)
    {
        var map = entity.MapInstance;
        if (map == null) return null;

        var range = (int)Math.Max(entity.NpcMonster.NoticeRange, (short)1);
        IAliveEntity? best = null;
        var bestDistance = double.MaxValue;
        var from = (entity.PositionX, entity.PositionY);

        // Distance first: it is one read, and most candidates are out of range.
        bool Closer(PositionComponent at, out double distance)
        {
            distance = distanceCalculator.GetDistance(from, (at.PositionX, at.PositionY));
            return distance <= range && distance < bestDistance;
        }

        if (entity.FightsForPlayers())
        {
            foreach (var monster in map.EnumerateMonsters())
            {
                if (!Closer(monster, out var d)
                    || !monster.IsAlive || monster.NpcMonster == null || monster.FightsForPlayers()) continue;
                bestDistance = d;
                best = monster;
            }
            return best;
        }

        foreach (var session in sessionRegistry.GetClientSessionsByMapInstance(entity.MapInstanceId))
        {
            if (!session.HasPlayerEntity) continue;
            var player = session.Character;
            if (!Closer(player, out var d) || !player.IsAlive || IsHiddenFrom(entity, player)
                || IgnoredUntilAttacked(map, player, d) || BattleService.AreOnTheSameSide(entity, player)) continue;
            bestDistance = d;
            best = player;
        }
        foreach (var npc in map.EnumerateNpcs())
        {
            if (!Closer(npc, out var d) || !npc.IsAlive || npc.NpcMonster == null) continue;
            bestDistance = d;
            best = npc;
        }
        return best;
    }

    // A group member that is not fighting joins whatever another member of its group is
    // fighting, once that target comes within its own notice range.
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

        var target = ResolveTarget(entity, aggro.TargetVisualType, aggro.TargetVisualId);
        if (target is not { IsAlive: true } || target.VisualType == entity.VisualType) return null;

        var d = distanceCalculator.GetDistance(
            (entity.PositionX, entity.PositionY),
            (target.PositionX, target.PositionY));
        if (d > UnseenBeyond && target is PlayerComponentBundle player
            && buffService.HasEffect(player, BCardEffect.QuestInvisibleBeyondFiveSpaces))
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

    // Monsters, NPCs and players each number their ids on their own, so the id alone can
    // name several entities on one map.
    private IAliveEntity? ResolveTarget(INonPlayableEntity entity, VisualType visualType, long visualId)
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

    // Each cooldown-ready skill the entity has the mana for is rolled against its own cast chance,
    // in random order; the first that comes up is cast. A selected skill is only used if in range;
    // otherwise the AI pursues.
    private ChosenSkill? PickSkill(INonPlayableEntity entity)
    {
        var map = entity.MapInstance;
        if (map == null) return null;

        var skills = catalog.GetSkills(entity.NpcMonster.NpcMonsterVNum);
        if (skills.Count == 0) return null;

        var cooldowns = map.EcsWorld.TryGetComponent<SkillCooldownComponent>(entity.Entity);
        if (cooldowns == null) return null;

        Span<int> order = skills.Count <= 32 ? stackalloc int[skills.Count] : new int[skills.Count];
        var candidates = 0;
        for (var i = 0; i < skills.Count; i++)
        {
            if (!skills[i].IsBasicAttack && skills[i].Rate > 0)
            {
                order[candidates++] = i;
            }
        }

        for (var i = candidates - 1; i > 0; i--)
        {
            var j = random.Next(0, i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }

        var now = clock.GetCurrentInstant();
        foreach (var index in order[..candidates])
        {
            var sk = skills[index];
            if (cooldowns.Value.NextUsableAt.TryGetValue(sk.SkillVNum, out var readyAt) && readyAt > now)
            {
                continue;
            }
            if (skillCatalog.GetSkill(sk.SkillVNum) is not { } dto || dto.MpCost > entity.Mp)
            {
                continue;
            }
            if (random.Next(0, 100) >= sk.Rate)
            {
                continue;
            }
            return new ChosenSkill(
                SkillVnum: dto.SkillVNum,
                CastId: dto.CastId,
                SkillRange: Reach(dto),
                CooldownMs: Math.Max(BasicCooldownStepMs, dto.Cooldown * BasicCooldownStepMs),
                CastTimeMs: dto.CastTime * 100,
                Skill: dto,
                MpCost: dto.MpCost);
        }
        return null;
    }

    private async Task AttackAsync(INonPlayableEntity entity, IAliveEntity target, ChosenSkill skill, ChosenSkill basic)
    {
        var map = entity.MapInstance;
        if (map == null) return;

        var cooldowns = map.EcsWorld.TryGetComponent<SkillCooldownComponent>(entity.Entity);
        var now = clock.GetCurrentInstant();
        if (cooldowns != null &&
            cooldowns.Value.NextUsableAt.TryGetValue(skill.SkillVnum, out var readyAt) &&
            readyAt > now)
        {
            return;
        }

        if (skill.CastTimeMs > 0)
        {
            // The life loop must not wait out the cast: the monster stands still until the hit
            // has resolved on its own.
            if (cooldowns != null)
            {
                Stamp(cooldowns.Value, skill, basic, now);
            }

            entity.Mp = Math.Max(0, entity.Mp - skill.MpCost);
            entity.CastingUntil = Instant.MaxValue;
            _ = HitAfterCastAsync(entity, target, skill);
            return;
        }

        var accepted = await battleService.Hit(entity, target, Arguments(skill));

        if (!accepted)
        {
            return;
        }

        aggroService.KeepFighting(entity, target);

        entity.Mp = Math.Max(0, entity.Mp - skill.MpCost);
        if (cooldowns != null)
        {
            Stamp(cooldowns.Value, skill, basic, now);
        }
    }

    // A skill takes the place of a basic attack, so the next one waits out the basic cooldown too.
    private static void Stamp(SkillCooldownComponent cooldowns, ChosenSkill skill, ChosenSkill basic, Instant now)
    {
        cooldowns.NextUsableAt[skill.SkillVnum] = now.Plus(Duration.FromMilliseconds(skill.CooldownMs));
        cooldowns.NextUsableAt[basic.SkillVnum] = now.Plus(Duration.FromMilliseconds(basic.CooldownMs));
    }

    private async Task HitAfterCastAsync(INonPlayableEntity entity, IAliveEntity target, ChosenSkill skill)
    {
        try
        {
            if (await battleService.Hit(entity, target, Arguments(skill)))
            {
                aggroService.KeepFighting(entity, target);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, logLanguage[LogLanguageKey.MONSTER_CAST_FAILED], skill.SkillVnum, entity.VisualId);
            NosCoreMetrics.RecordFailure(FailureBoundary.MapEntity);
        }
        finally
        {
            if (entity.MapInstance?.EcsWorld.IsAlive(entity.Entity) == true)
            {
                entity.CastingUntil = Instant.MinValue;
            }
        }
    }

    // Walks a cached JPS path toward the goal (a target's cell, or the spawn cell to go
    // home), re-planning when the goal changed or the path ran out. Consumes `Speed / 2`
    // cells per tick: the 400ms life-loop cadence is already the rate limit. The path
    // starts at the first step, not at the cell the entity stands on, and the last
    // `cellsToLeave` cells of it are never entered (a chaser stops beside its target).
    // Returns whether the entity moved; no path or a blocked cell just means it stays put.
    private async Task<bool> StepAlongPathAsync(INonPlayableEntity entity, short goalX, short goalY, int cellsToLeave)
    {
        var map = entity.MapInstance;
        if (map == null || entity.Speed == 0) return false;

        var cache = entity.ChasePath;
        var now = clock.GetCurrentInstant();

        // A goal the last search found no way to is searched for again only after a pause; a
        // target out of reach would otherwise cost a full search on every tick.
        if (cache is { Unreachable: true } && now - cache.LastStepAt < UnreachableRetry)
        {
            return false;
        }

        var goalMoved = cache == null || cache.TargetX != goalX || cache.TargetY != goalY;
        // A path cached before the entity was moved elsewhere (a respawn) no longer starts next to it.
        var leftPath = cache is { Path.Count: > 0 }
            && WalkPath.Steps(cache.Path[0].Item1, cache.Path[0].Item2, entity.PositionX, entity.PositionY) > 1;

        if (cache == null || goalMoved || leftPath || cache.Path.Count == 0)
        {
            var pathfinder = pathfindingService.ForMap(map.Map);
            var started = Stopwatch.GetTimestamp();
            var path = pathfinder.FindPath(
                    (entity.PositionX, entity.PositionY),
                    (goalX, goalY))
                .ToList();
            NosCoreMetrics.PathSearchDuration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            NosCoreMetrics.PathSearches.Add(1, new KeyValuePair<string, object?>("found", path.Count > 0));
            cache = new CachedPath(goalX, goalY, path, now, path.Count == 0);
            entity.ChasePath = cache;
        }

        var stepCount = Math.Min(cache.Path.Count - cellsToLeave, Math.Max(1, entity.Speed / 2));
        if (stepCount <= 0) return false;

        var dest = cache.Path[stepCount - 1];
        cache.Path.RemoveRange(0, stepCount);
        entity.ChasePath = cache with { LastStepAt = clock.GetCurrentInstant() };

        if (!map.Map.IsWalkable((short)dest.Item1, (short)dest.Item2)) return false;

        entity.PositionX = (short)dest.Item1;
        entity.PositionY = (short)dest.Item2;
        await map.SendPacketAsync(entity.GenerateMove(entity.PositionX, entity.PositionY));
        return true;
    }

    // Speed / 2 cells per tick like a chase, each one the walkable neighbour that puts the most
    // distance between the entity and what it runs from. A cornered entity stays where it is.
    private async Task RunAwayAsync(INonPlayableEntity entity, IAliveEntity from)
    {
        entity.ChasePath = null;
        var map = entity.MapInstance;
        if (map == null || entity.Speed == 0 || !entity.NpcMonster.CanWalk) return;

        var x = entity.PositionX;
        var y = entity.PositionY;
        var distance = DistanceFrom(from, x, y);
        for (var step = 0; step < Math.Max(1, entity.Speed / 2); step++)
        {
            var moved = false;
            var (bestX, bestY) = (x, y);
            for (var dx = -1; dx <= 1; dx++)
            {
                for (var dy = -1; dy <= 1; dy++)
                {
                    var nx = (short)(x + dx);
                    var ny = (short)(y + dy);
                    if ((dx == 0 && dy == 0) || !map.Map.IsWalkable(nx, ny)) continue;
                    // A diagonal step may not cut the corner of a blocked cell.
                    if (dx != 0 && dy != 0 && (!map.Map.IsWalkable(nx, y) || !map.Map.IsWalkable(x, ny))) continue;

                    var d = DistanceFrom(from, nx, ny);
                    if (d <= distance) continue;
                    distance = d;
                    (bestX, bestY) = (nx, ny);
                    moved = true;
                }
            }

            if (!moved) break;
            (x, y) = (bestX, bestY);
        }

        if (x == entity.PositionX && y == entity.PositionY) return;

        entity.PositionX = x;
        entity.PositionY = y;
        await map.SendPacketAsync(entity.GenerateMove(x, y));
    }

    private double DistanceFrom(IAliveEntity from, short x, short y) =>
        distanceCalculator.GetDistance((x, y), (from.PositionX, from.PositionY));

    private static HitArguments Arguments(ChosenSkill skill) =>
        new() { SkillId = skill.CastId, Skill = skill.Skill, BasicAttack = skill.Skill == null };

    // A skill that only hands cards to the caster and its side is cast wherever the target is.
    // A self skill that strikes around the caster reaches as far as its area.
    private static int Reach(SkillDto skill) =>
        Math.Max(1, skill.TargetType == SkillReach.SelfSkill && (TargetHitType)skill.HitType != TargetHitType.SingleTargetHit
            ? (int)skill.TargetRange
            : (int)skill.Range);

    private bool ReachesAroundItself(ChosenSkill skill) =>
        skill.Skill is { } dto && SkillInfo.IsSupportForItsSide(dto.TargetType, (TargetHitType)dto.HitType,
            catalog.GetSkillBCards(dto.SkillVNum));

    private readonly record struct ChosenSkill(short SkillVnum, long CastId, int SkillRange, int CooldownMs, int CastTimeMs = 0, SkillDto? Skill = null, int MpCost = 0);
}
