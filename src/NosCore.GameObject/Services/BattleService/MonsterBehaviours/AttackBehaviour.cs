//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Core.Observability;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.SkillService;
using NosCore.PathFinder.Interfaces;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.BattleService.MonsterBehaviours;

// Once the basic attack is ready, each cooldown-ready skill is rolled against its own cast chance,
// in random order, and the first that comes up replaces that attack; otherwise the entity attacks
// with its basic attack skill, or a plain blow when it has none. That skill reaches as far as the
// entity's own basic range when that is the longer of the two. A target within range is hit and
// the cooldown stamped once the hit was accepted; one out of range is left to the chase.
public sealed class AttackBehaviour(
    IBattleService battleService,
    IAggroService aggroService,
    IHeuristic distanceCalculator,
    INpcCombatCatalog catalog,
    IRandomProvider random,
    IClock clock,
    ISkillCatalog skillCatalog,
    IBuffService buffService,
    ICastTermsService castTerms,
    ILogger<AttackBehaviour> logger,
    ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IMonsterBehaviour
{
    public int Order => 900;

    public async ValueTask<BehaviourOutcome> RunAsync(INonPlayableEntity entity, IAliveEntity? target)
    {
        if (target == null) return BehaviourOutcome.PassOn(target);

        if (catalog.CurrentModeBCards(entity).Any(card => card.Effect() == BCardEffect.SpecialAttackNoAttack)) return BehaviourOutcome.PassOn(target);

        var basic = BasicAttack(entity);
        var ready = IsReady(entity, basic);
        var ordered = ready || entity.IsSunWolf() ? Ordered(entity) : null;
        var distance = (int)distanceCalculator.GetDistance(
            (entity.PositionX, entity.PositionY),
            (target.PositionX, target.PositionY));
        var inSight = distance <= 1 || entity is not MonsterComponentBundle
            || entity.MapInstance?.Map.HasLineOfSight(entity.PositionX, entity.PositionY, target.PositionX, target.PositionY) == true;
        var skill = ordered ?? (ready ? PickSkill(entity, basic, distance, inSight) : null) ?? basic;

        if (!CanReach(entity, skill, distance, ordered != null, inSight) && !ReachesAroundItself(skill.Skill))
        {
            return BehaviourOutcome.PassOn(target);
        }

        if (skill.SkillVnum == BasicAttackKey && NeverStrikes(entity))
        {
            // The turn is spent all the same, so its skills are not rolled again at every tick.
            if (ready && entity.MapInstance?.EcsWorld.TryGetComponent<SkillCooldownComponent>(entity.Entity) is { } cooldowns)
            {
                Stamp(entity, cooldowns, basic, basic, clock.GetCurrentInstant());
            }

            return BehaviourOutcome.PassOn(target);
        }

        if (ordered != null)
        {
            entity.ForgetOrder();
        }

        await AttackAsync(entity, target, skill, basic, ordered != null);
        return BehaviourOutcome.Driven;
    }

    private bool CanReach(INonPlayableEntity entity, ChosenSkill skill, int distance, bool ordered, bool inSight)
    {
        if (distance > skill.SkillRange && !(ordered && skill.Skill?.TargetType == SkillReach.SelfSkill))
        {
            return false;
        }

        return inSight || (skill.Skill is { } dto ? StrikesAroundCaster(dto) : catalog.SummonsInPlaceOfABlow(entity).Any());
    }

    private static bool StrikesAroundCaster(SkillDto dto) =>
        SkillInfo.IsStrikeAroundCaster(dto.SkillVNum, dto.TargetType, (TargetHitType)dto.HitType, dto.TargetRange);

    // A rooted plant of readiness 0, such as a Pii Pod, takes blows without returning any. In a raid it does strike.
    private static bool NeverStrikes(INonPlayableEntity entity) =>
        entity.NpcMonster is { BasicHitChance: 0, CanWalk: false, Race: (byte)MonsterRace.LowLevel, RaceType: (byte)MonsterRaceType.Plant }
        && entity.MapInstance?.MapInstanceType != MapInstanceType.RaidInstance;

    // The skill a script or a wolf's owner told the entity to cast on its next move, whatever its chance or its cooldown.
    private ChosenSkill? Ordered(INonPlayableEntity entity) =>
        entity.OrderedSkillVNum() is { } vnum && skillCatalog.GetSkill(vnum) is { } dto
            ? Chosen(entity, dto)
            : null;

    private ChosenSkill Chosen(INonPlayableEntity entity, SkillDto dto) => new(
        SkillVnum: dto.SkillVNum,
        CastId: dto.CastId,
        SkillRange: Reach(entity, dto),
        CooldownMs: Math.Max(BasicCooldownStepMs, castTerms.CooldownMs(entity, dto.SkillVNum,
            dto.Cooldown * BasicCooldownStepMs, KindOf(dto))),
        CastTimeMs: CastTimeMs(entity, dto),
        Skill: dto,
        MpCost: castTerms.MpCost(entity, dto.MpCost));

    private int CastTimeMs(INonPlayableEntity entity, SkillDto dto) => castTerms.CastTimeMs(entity, dto.CastTime, KindOf(dto));

    private static AttackKind KindOf(SkillDto dto) => DamageCalculator.KindOf(dto.Type, CharacterClassType.Adventurer, dto.UsesSecondaryWeapon);

    public static Duration BasicCooldown(NpcMonsterDto npcMonster) =>
        Duration.FromMilliseconds(Math.Max(ShortestPauseMs, npcMonster.BasicCooldown * BasicCooldownStepMs));

    // A monster's cooldowns, basic and skill alike, count fifths of a second where a player's skill
    // cooldown counts tenths: no monster casts a skill again sooner than twice its Skill.dat cooldown.
    private const int BasicCooldownStepMs = 200;

    // In the traces a Cuby, whose basic cooldown is 0, never strikes twice within 0.6 seconds.
    private const int ShortestPauseMs = 600;

    // In the traces a Sun Wolf strikes every 1.2 seconds, a tenth for each step of its basic cooldown.
    private const int SunWolfCooldownStepMs = 100;

    // Paced by the monster's basic cooldown whether it strikes with a skill or a plain blow.
    private ChosenSkill BasicAttack(INonPlayableEntity entity)
    {
        var npcMonster = entity.NpcMonster;
        var cooldownMs = Math.Max(ShortestPauseMs, (npcMonster.BasicCooldown + AttackTimeChange(entity)) * (entity.IsSunWolf() ? SunWolfCooldownStepMs : BasicCooldownStepMs));
        if (catalog.BasicAttackSkill(npcMonster.NpcMonsterVNum) is { } basic
            && skillCatalog.GetSkill(basic.SkillVNum) is { } dto)
        {
            return new ChosenSkill(
                SkillVnum: BasicAttackKey,
                CastId: dto.CastId,
                SkillRange: Math.Max(1, Math.Max((int)dto.Range, BlowRange(entity)) + castTerms.RangeBonus(entity)),
                CooldownMs: cooldownMs,
                CastTimeMs: CastTimeMs(entity, dto),
                Skill: dto);
        }

        return new ChosenSkill(
            SkillVnum: BasicAttackKey,
            CastId: 0,
            SkillRange: Math.Max(1, BlowRange(entity) + castTerms.RangeBonus(entity)),
            CooldownMs: cooldownMs,
            CastTimeMs: castTerms.CastTimeMs(entity, npcMonster.BasicArea,
                DamageCalculator.KindOf(npcMonster.AttackClass, CharacterClassType.Adventurer)));
    }

    // A mode can set the range of the plain blow: an enraged Wiggler closes in on its target.
    private int BlowRange(INonPlayableEntity entity) =>
        catalog.CurrentModeBCards(entity).FirstOrDefault(card => card.Effect() == BCardEffect.ModeRange)?.FirstData
        ?? entity.NpcMonster.BasicRange;

    // The cooldown slot the basic attack is stamped under; no skill has vnum 0.
    private const short BasicAttackKey = 0;

    private bool IsReady(INonPlayableEntity entity, ChosenSkill skill) =>
        entity.MapInstance?.EcsWorld.TryGetComponent<SkillCooldownComponent>(entity.Entity) is not { } cooldowns
        || !cooldowns.NextUsableAt.TryGetValue(skill.SkillVnum, out var readyAt)
        || readyAt <= clock.GetCurrentInstant();

    // Steps added to or taken off the time between basic attacks, as the basic cooldown counts them.
    private int AttackTimeChange(INonPlayableEntity entity)
    {
        var change = AttackTimeChange(catalog.CurrentModeBCards(entity));
        foreach (var buff in buffService.GetActiveBuffs(entity))
        {
            change += AttackTimeChange(buff.BCards);
        }

        return change;
    }

    private static int AttackTimeChange(IReadOnlyList<BCardDto> bCards)
    {
        var change = 0;
        for (var i = 0; i < bCards.Count; i++)
        {
            switch (bCards[i].Effect())
            {
                case BCardEffect.ModeAttackTimeIncreased: change += Math.Abs(bCards[i].FirstData); break;
                case BCardEffect.ModeAttackTimeDecreased: change -= Math.Abs(bCards[i].FirstData); break;
            }
        }

        return change;
    }


    // Each cooldown-ready skill the entity has the mana for is rolled against its own cast chance,
    // in random order; the first that comes up is cast. A selected skill is only used if in range;
    // otherwise the AI pursues.
    private ChosenSkill? PickSkill(INonPlayableEntity entity, ChosenSkill basic, int distance, bool inSight)
    {
        var map = entity.MapInstance;
        if (map == null) return null;

        var skills = catalog.GetSkills(entity.NpcMonster.NpcMonsterVNum);
        if (skills.Count == 0) return null;

        var cooldowns = map.EcsWorld.TryGetComponent<SkillCooldownComponent>(entity.Entity);
        if (cooldowns == null) return null;

        var held = entity is MonsterComponentBundle scripted ? scripted.HeldSkills : null;
        Span<int> order = skills.Count <= 32 ? stackalloc int[skills.Count] : new int[skills.Count];
        var candidates = 0;
        for (var i = 0; i < skills.Count; i++)
        {
            if (!skills[i].IsBasicAttack && skills[i].Rate > 0 && held?.Contains(skills[i].SkillVNum) != true)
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
            if (skillCatalog.GetSkill(sk.SkillVNum) is not { } dto || castTerms.MpCost(entity, dto.MpCost) > entity.Mp)
            {
                continue;
            }
            var reach = Reach(entity, dto);
            // A shot blocked by cover leaves other skills available. Out-of-range picks still lead to pursuit.
            if (!inSight && distance <= reach && !StrikesAroundCaster(dto) && !ReachesAroundItself(dto))
            {
                continue;
            }
            if (!NeverStrikes(entity) && KeptForTargetsOutOfBlowReach(sk, dto, reach, basic, distance))
            {
                continue;
            }
            if (random.Next(0, 100) >= sk.Rate)
            {
                continue;
            }
            return Chosen(entity, dto);
        }
        return null;
    }

    // A single-target skill that is usually cast and outreaches the plain blow waits for a target the blow
    // cannot reach. Area skills, rare ones and those without a cooldown are cast at any distance.
    private static bool KeptForTargetsOutOfBlowReach(NpcMonsterSkillDto known, SkillDto skill, int reach, ChosenSkill basic, int distance) =>
        known.Rate >= UsualCastChance
        && skill.Cooldown > 0
        && skill.TargetType != SkillReach.SelfSkill
        && (TargetHitType)skill.HitType == TargetHitType.SingleTargetHit
        && reach > basic.SkillRange
        && distance <= basic.SkillRange;

    // In the traces skills cast 70% of the time or more are kept and those cast 60% or less are not.
    private const short UsualCastChance = 70;

    // A monster of the highest readiness strikes the moment its cooldown ends. The others often stand
    // still for a second or more first. No trace shows how long one of readiness 0 waits, so those do not.
    private Duration PauseBeforeNextBlow(INonPlayableEntity entity)
    {
        var readiness = entity.NpcMonster.BasicHitChance;
        if (readiness is 0 or >= AlwaysReady || entity.IsSunWolf() || random.Next(0, AlwaysReady) < readiness - 1)
        {
            return Duration.Zero;
        }

        var seconds = 1;
        while (random.Next(0, 10) >= readiness + 4)
        {
            seconds++;
        }

        return Duration.FromSeconds(seconds);
    }

    private const byte AlwaysReady = 5;

    private async Task AttackAsync(INonPlayableEntity entity, IAliveEntity target, ChosenSkill skill, ChosenSkill basic,
        bool ordered = false)
    {
        var map = entity.MapInstance;
        if (map == null) return;

        var cooldowns = map.EcsWorld.TryGetComponent<SkillCooldownComponent>(entity.Entity);
        var now = clock.GetCurrentInstant();
        if (!ordered && cooldowns != null &&
            cooldowns.Value.NextUsableAt.TryGetValue(skill.SkillVnum, out var readyAt) &&
            readyAt > now)
        {
            return;
        }

        if (skill.CastTimeMs > 0)
        {
            // The life loop must not wait out the cast: the monster stands still until the hit
            // has resolved on its own. Its cooldowns run from the blow, not from the start of the cast.
            if (cooldowns != null)
            {
                Stamp(entity, cooldowns.Value, skill, basic, now.Plus(Duration.FromMilliseconds(skill.CastTimeMs)));
            }

            entity.Mp = Math.Max(0, entity.Mp - skill.MpCost);
            entity.CastingUntil = Instant.MaxValue;
            // The hit must not inherit the tick's map scope, or it would run beside the tick
            // instead of queueing on the map like any other work.
            using (ExecutionContext.SuppressFlow())
            {
                _ = Task.Run(() => HitAfterCastAsync(entity, target, map, skill));
            }

            return;
        }

        // The blow can knock out a pet, whose entity is gone by the time it returns.
        var (targetType, targetId) = (target.VisualType, target.VisualId);
        var accepted = await battleService.Hit(entity, target, Arguments(skill));

        if (!accepted)
        {
            return;
        }

        aggroService.KeepFighting(entity, targetType, targetId);

        entity.Mp = Math.Max(0, entity.Mp - skill.MpCost);
        if (cooldowns != null)
        {
            Stamp(entity, cooldowns.Value, skill, basic, now);
        }
    }

    // A cooldown of a whole number of map ticks ends together with a tick. In the traces a monster
    // strikes on the tick after that one, and only a Sun Wolf on that very tick.
    private static readonly Duration StepMargin = Duration.FromMilliseconds(50);

    // A skill takes the place of a basic attack, so the next one waits out the basic cooldown too.
    private void Stamp(INonPlayableEntity entity, SkillCooldownComponent cooldowns, ChosenSkill skill, ChosenSkill basic, Instant now)
    {
        var from = now.Plus(entity.IsSunWolf() ? -StepMargin : StepMargin);
        cooldowns.NextUsableAt[skill.SkillVnum] = from.Plus(Duration.FromMilliseconds(skill.CooldownMs));
        cooldowns.NextUsableAt[basic.SkillVnum] = from.Plus(Duration.FromMilliseconds(basic.CooldownMs)).Plus(PauseBeforeNextBlow(entity));
    }

    // The blow lands as work of the map the cast began on, so nobody leaves that map while it is dealt.
    private async Task HitAfterCastAsync(INonPlayableEntity entity, IAliveEntity target, MapInstance map, ChosenSkill skill)
    {
        try
        {
            await map.Executor.RunHandlerAsync(async () =>
            {
                try
                {
                    if (map.EcsWorld.IsAlive(entity.Entity) && map.EcsWorld.IsAlive(target.Entity))
                    {
                        await StrikeAsync(entity, target, map, skill);
                    }
                }
                finally
                {
                    if (map.EcsWorld.IsAlive(entity.Entity))
                    {
                        entity.CastingUntil = Instant.MinValue;
                    }
                }
            });
        }
        catch (ObjectDisposedException) when (map.Executor.IsClosed)
        {
        }
        catch (Exception ex)
        {
            logger.LogError(ex, logLanguage[LogLanguageKey.MONSTER_CAST_FAILED], skill.SkillVnum, entity.VisualId);
            NosCoreMetrics.RecordFailure(FailureBoundary.MapEntity);
        }
    }

    private async Task StrikeAsync(INonPlayableEntity entity, IAliveEntity target, MapInstance map, ChosenSkill skill)
    {
        // The blow can knock out a pet, whose entity is gone by the time it returns.
        var (targetType, targetId) = (target.VisualType, target.VisualId);
        if (await battleService.Hit(entity, target, Arguments(skill)) && map.EcsWorld.IsAlive(entity.Entity))
        {
            aggroService.KeepFighting(entity, targetType, targetId);
        }
    }

    private static HitArguments Arguments(ChosenSkill skill) =>
        new() { SkillId = skill.CastId, Skill = skill.Skill, BasicAttack = skill.Skill == null };

    // A skill that only hands cards to the caster and its side is cast wherever the target is.
    // A self skill that strikes around the caster is cast on a target in its area or in its range, whichever is
    // wider: in the traces a raid boss casts one of area 5 and range 50 on a target 15 cells away.
    private int Reach(INonPlayableEntity entity, SkillDto skill)
    {
        var range = Math.Max(1, skill.Range + castTerms.RangeBonus(entity));
        return skill.TargetType == SkillReach.SelfSkill && (TargetHitType)skill.HitType != TargetHitType.SingleTargetHit
            ? Math.Max(range, castTerms.Area(entity, skill.Kind, skill.TargetRange))
            : range;
    }

    private bool ReachesAroundItself(SkillDto? dto) =>
        dto != null && SkillInfo.IsSupportForItsSide(dto.TargetType, (TargetHitType)dto.HitType, dto.Kind, dto.Range,
            catalog.GetSkillBCards(dto.SkillVNum));

    private readonly record struct ChosenSkill(short SkillVnum, long CastId, int SkillRange, int CooldownMs, int CastTimeMs = 0, SkillDto? Skill = null, int MpCost = 0);
}
