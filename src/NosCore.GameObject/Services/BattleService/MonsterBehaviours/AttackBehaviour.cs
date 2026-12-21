//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Core.Observability;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.SkillService;
using NosCore.PathFinder.Interfaces;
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
    ILogger<AttackBehaviour> logger,
    ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IMonsterBehaviour
{
    public int Order => 900;

    public async ValueTask<BehaviourOutcome> RunAsync(INonPlayableEntity entity, IAliveEntity? target)
    {
        if (target == null) return BehaviourOutcome.PassOn(target);

        var basic = BasicAttack(entity);
        var ready = IsReady(entity, basic);
        var ordered = ready ? Ordered(entity) : null;
        var skill = ordered ?? (ready ? PickSkill(entity) : null) ?? basic;
        var distance = (int)distanceCalculator.GetDistance(
            (entity.PositionX, entity.PositionY),
            (target.PositionX, target.PositionY));

        if (distance > skill.SkillRange && !ReachesAroundItself(skill)
            && !(ordered != null && skill.Skill?.TargetType == SkillReach.SelfSkill))
        {
            return BehaviourOutcome.PassOn(target);
        }

        if (ordered != null && entity is MonsterComponentBundle obeying)
        {
            obeying.OrderedSkill = null;
        }

        await AttackAsync(entity, target, skill, basic, ordered != null);
        return BehaviourOutcome.Driven;
    }

    // The skill a script told the monster to cast on its next move, whatever its chance or its cooldown.
    private ChosenSkill? Ordered(INonPlayableEntity entity) =>
        entity is MonsterComponentBundle { OrderedSkill: { } vnum } && skillCatalog.GetSkill(vnum) is { } dto
            ? Chosen(entity, dto)
            : null;

    private static ChosenSkill Chosen(INonPlayableEntity entity, SkillDto dto) => new(
        SkillVnum: dto.SkillVNum,
        CastId: dto.CastId,
        SkillRange: Reach(dto),
        CooldownMs: Math.Max(BasicCooldownStepMs, dto.Cooldown * BasicCooldownStepMs),
        CastTimeMs: CastTimes.Milliseconds(entity, dto.CastTime),
        Skill: dto,
        MpCost: dto.MpCost);

    public static Duration BasicCooldown(NpcMonsterDto npcMonster) =>
        Duration.FromMilliseconds(Math.Max(BasicCooldownStepMs, npcMonster.BasicCooldown * BasicCooldownStepMs));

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
                SkillRange: Math.Max(1, Math.Max((int)dto.Range, npcMonster.BasicRange)),
                CooldownMs: cooldownMs,
                CastTimeMs: CastTimes.Milliseconds(entity, dto.CastTime),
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
            if (skillCatalog.GetSkill(sk.SkillVNum) is not { } dto || dto.MpCost > entity.Mp)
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
                Stamp(cooldowns.Value, skill, basic, now.Plus(Duration.FromMilliseconds(skill.CastTimeMs)));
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
