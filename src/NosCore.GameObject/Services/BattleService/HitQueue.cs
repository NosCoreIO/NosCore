//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Shared.Enumerations;
using NosCore.GameObject.Ecs.Components;
using NosCore.Data.Enumerations.Battle;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Arch.Core;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Core.Concurrency;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Entities;
using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.BattleService;

// Hits are applied on the target's map executor, one at a time and in arrival order, so
// they are serialized with everything else that changes HP on that map: the life tick's
// regeneration, potions, rewards. A target that has left the map or is gone by the time
// its turn comes is not hit.
public sealed class HitQueue(
    IDamageCalculator damageCalculator,
    IBattleStatsProvider statsProvider,
    IBuffService buffService,
    IRegenerationService regenerationService,
    IVitalityService vitalityService,
    IOnHitBuffService onHitBuffService,
    IDamageLeechService damageLeechService,
    IDamageReflectionService damageReflectionService,
    IManaShieldService manaShieldService,
    IMagicArmourService magicArmourService,
    IDamageAbsorptionService damageAbsorptionService,
    ILimitedUseChanceService limitedUseChance,
    IAggroService aggroService,
    IRandomProvider random,
    IRaidDamageService raidDamage,
    ILogger<HitQueue> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IHitQueue, ISingletonService
{
    // For entities that are on no map at all.
    private readonly AsyncLock _offMap = new();

    public async Task<HitOutcome> EnqueueAsync(HitRequest request)
    {
        if (!request.Target.IsAlive)
        {
            Cancel(request);
            return await request.Completion.Task;
        }

        try
        {
            var map = request.Target.MapInstance;
            if (map == null)
            {
                using (await _offMap.AcquireAsync())
                {
                    await TryApplyHit(request);
                }
            }
            else if (MapExecutor.IsInsideAny && !map.Executor.IsCurrent)
            {
                // Work on one map does not wait for another; the target is not where the blow is.
                Cancel(request);
            }
            else
            {
                await map.Executor.RunAsync(() => ApplyOnMapAsync(map, request));
            }
        }
        catch (ObjectDisposedException)
        {
            Cancel(request);
        }

        return await request.Completion.Task;
    }

    private Task ApplyOnMapAsync(MapInstance map, HitRequest request)
    {
        if (!map.EcsWorld.IsAlive(request.Target.Entity))
        {
            Cancel(request);
            return Task.CompletedTask;
        }

        return TryApplyHit(request);
    }

    // Damage received in PvP is reduced by at most 75%.
    private const int MaxPvpDefencePercent = 75;

    public static int PvpDamage(int damage, CombatStats attacker, CombatStats defender) =>
        (int)((long)damage / 2
            * Math.Max(0, 100 + attacker.PvpAttackPercent + FactionDamagePercent(attacker, defender)) / 100
            * (100 - Math.Min(MaxPvpDefencePercent, defender.PvpDefencePercent)) / 100);

    private static int FactionDamagePercent(CombatStats attacker, CombatStats defender) => defender.Faction switch
    {
        FactionType.Angel => attacker.AngelDamagePercent,
        FactionType.Demon => attacker.DemonDamagePercent,
        _ => 0,
    };

    private static void Cancel(HitRequest request) =>
        request.Completion.TrySetResult(new HitOutcome(HitStatus.Cancelled, 0, SuPacketHitMode.SuccessAttack, false));

    private async Task RefreshVitalityAsync(IAliveEntity entity)
    {
        if (entity is PlayerComponentBundle character)
        {
            await vitalityService.RefreshAndNotifyAsync(character);
        }
    }

    // async because the effects a blow carries are awaited below: they have to follow the
    // blow, not race it.
    private async Task TryApplyHit(HitRequest request)
    {
        try
        {
            if (request.Cancellation.IsCancellationRequested)
            {
                request.Completion.TrySetResult(new HitOutcome(HitStatus.Cancelled, 0, SuPacketHitMode.SuccessAttack, false));
                return;
            }

            var target = request.Target;
            if (!target.IsAlive)
            {
                request.Completion.TrySetResult(new HitOutcome(HitStatus.Cancelled, 0, SuPacketHitMode.SuccessAttack, false));
                return;
            }

            var isPvp = request.Origin is PlayerComponentBundle && target is PlayerComponentBundle;
            if (buffService.HasEffect(request.Origin, BCardEffect.NoDefeatAndNoDamageNeverCauseDamage)
                || buffService.HasEffect(target, BCardEffect.NoDefeatAndNoDamageNeverReceiveDamage))
            {
                request.Completion.TrySetResult(new HitOutcome(HitStatus.Missed, 0, SuPacketHitMode.Miss, false));
                return;
            }

            var attackerStats = statsProvider.GetStats(request.Origin) with
            {
                TargetDistance = Math.Max(Math.Abs(request.Origin.PositionX - target.PositionX), Math.Abs(request.Origin.PositionY - target.PositionY)),
            };
            var defenderStats = statsProvider.GetStats(target);
            var debuffOnly = request.Skill.Kind == SkillKind.Debuff;
            var rolled = !debuffOnly && request.Skill.FixedDamage == null;
            if (rolled && limitedUseChance.TryGuaranteeHit(request.Origin))
            {
                attackerStats = attackerStats with { GuaranteedHitChance = 100 };
            }
            else if (rolled && (buffService.HasEffect(target, BCardEffect.DodgeAndInflictChance) || limitedUseChance.TryDodge(target)))
            {
                defenderStats = defenderStats with { GuaranteedDodgeChance = 100 };
            }

            var damage = debuffOnly ? new DamageResult(0, SuPacketHitMode.NoDamageSuccess)
                : request.Skill.FixedDamage is { } fixedDamage ? new DamageResult(fixedDamage, SuPacketHitMode.SuccessAttack)
                : damageCalculator.Calculate(attackerStats, defenderStats, request.Skill);
            if (request.Skill.DamagePercent != 100 && request.Skill.FixedDamage == null)
            {
                damage = damage with { Damage = (int)((long)damage.Damage * request.Skill.DamagePercent / 100) };
            }
            if (damage.HitMode == SuPacketHitMode.CriticalAttack)
            {
                limitedUseChance.CountCriticalHit(request.Origin);
                limitedUseChance.CountCriticalHitTaken(target);
            }
            if (request.IsPrimaryTarget && !debuffOnly)
            {
                await buffService.CountAttackMadeAsync(request.Origin);
            }

            if (isPvp && !debuffOnly && request.Skill.FixedDamage == null)
            {
                damage = damage with { Damage = PvpDamage(damage.Damage, attackerStats, defenderStats) };
            }

            if (!debuffOnly && damage.HitMode != SuPacketHitMode.Miss && defenderStats.MaxHpPercentPerHit > 0)
            {
                damage = damage with { Damage = Math.Max(1, target.MaxHp * defenderStats.MaxHpPercentPerHit / 100), OnyxDragon = false };
            }

            if (damage.HitMode == SuPacketHitMode.CriticalAttack
                && limitedUseChance.SpendCriticalDamageCap(target, damage.Damage) is { } cap)
            {
                damage = damage with { Damage = cap };
            }

            if (damage.HitMode == SuPacketHitMode.Miss || (damage.Damage <= 0 && !debuffOnly))
            {
                if (damage.HitMode == SuPacketHitMode.Miss)
                {
                    await damageLeechService.DodgedAsync(target);
                    await onHitBuffService.DodgedAsync(target);
                }

                request.Completion.TrySetResult(new HitOutcome(HitStatus.Missed, 0, damage.HitMode, false));
                return;
            }

            // Damage proportional to HP rather than to the stats, on top of the blow.
            var hpBefore = target.Hp;
            var absorbed = debuffOnly ? null : damageAbsorptionService.Absorb(target, damage.Damage);
            if (absorbed != null)
            {
                damage = damage with { Damage = Math.Max(0, absorbed.Value), OnyxDragon = false };
            }

            var onyxDamage = damage.OnyxDragon ? damage.Damage / 2 : 0;
            var hpDamage = absorbed ?? await manaShieldService.AbsorbAsync(target,
                debuffOnly ? damage.Damage : await magicArmourService.AbsorbAsync(target, damage.Damage));
            var newHp = target.Hp - hpDamage - onyxDamage - PercentageHpLoss(request.Origin, target, request.Skill.BCards);
            if (hpDamage < 0)
            {
                newHp = Math.Min(newHp, Math.Max(target.Hp, target.MaxHp));
            }
            var overkill = 0;
            var killed = false;
            if (newHp <= 0 && (defenderStats.CannotDie || attackerStats.CannotKill))
            {
                newHp = 1;
            }
            else if (newHp <= 0)
            {
                overkill = -newHp;
                newHp = 0;
                killed = true;
            }
            target.Hp = newHp;
            if (killed)
            {
                // HealthComponent.IsAlive is independent of Hp in the ECS (the generated
                // setters only sync what's assigned), so we flip it explicitly here to keep
                // IAliveEntity.IsAlive honest for subsequent attackers and packet fields.
                FlipIsAlive(target, false);
                if (isPvp)
                {
                    await buffService.ApplyKillerHpCardsAsync(target, request.Origin);
                }

                await buffService.ClearAsync(target);
            }

            // A push, a pull or a charge, if the skill declares one. Before the hit list
            // below rather than after it: the credit for the blow does not depend on where
            // anybody ended up, but a later reader will expect the position to be settled.
            if (!killed)
            {
                await ApplySpecialActionsAsync(request.Skill.BCards, request.Origin, target,
                        defenderStats.ForcedMovementResistance, isPvp)
                    ;

                if (DrawsAttention(request.Skill.BCards))
                {
                    aggroService.Taunt(target, request.Origin);
                }
            }

            // Track contribution per attacker so reward distribution can weight by
            // damage dealt. Overkill damage is clipped so late arrivals don't get
            // credit for more than the target actually had.
            var credited = damage.Damage + onyxDamage - overkill;
            if (credited > 0)
            {
                var creditedHandle = request.Origin.CreditedHandle();
                target.HitList.AddOrUpdate(creditedHandle, credited, (_, existing) => existing + credited);
                if (target.FirstHitCharacterId == null
                    && target.MapInstance?.EcsWorld.TryGetComponent<PlayerComponent>(creditedHandle) is { } firstHitter)
                {
                    target.FirstHitCharacterId = firstHitter.CharacterId;
                }
            }

            var dealt = Math.Max(0, hpBefore - newHp);
            raidDamage.Landed(request.Origin, target, dealt + overkill);
            if (!killed && dealt > 0 && !ReferenceEquals(request.Origin, target))
            {
                await buffService.RemoveEffectAsync(target, BCardEffect.SeSpecialistEndsOnDamageTaken);
                await buffService.CountHitTakenAsync(target, dealt);
            }

            if (!killed)
            {
                await buffService.ShakeOffDebuffAsync(target);
                await damageReflectionService.ReflectAsync(target, request.Origin, dealt, damage.HitMode == SuPacketHitMode.CriticalAttack);
            }

            // Players get no standing regen until 4s after being hit. Monster damage doesn't need tracking; they don't
            // regen.
            if (target is PlayerComponentBundle hurtCharacter)
            {
                regenerationService.NotifyDamaged(hurtCharacter);
            }

            if (!killed && request.Skill.Duration > 0 && request.Skill.BCards.Count > 0)
            {
                await buffService
                    .ApplySkillBuffAsync(target, request.Skill.SkillVnum, request.Skill.Duration,
                        request.Skill.BCards, request.Origin)
                    ;

                await RefreshVitalityAsync(target);
                if (!ReferenceEquals(request.Origin, target))
                {
                    await RefreshVitalityAsync(request.Origin);
                }
            }

            if (!killed && request.Skill.BCards.Count > 0)
            {
                await buffService.InflictCardsAsync(target, request.Origin, request.Skill.BCards);
            }

            if (isPvp && !killed && attackerStats.PvpShell.MpDrain > 0 && !defenderStats.PvpShell.ProtectedFromManaDrain)
            {
                target.Mp = Math.Max(0, target.Mp - attackerStats.PvpShell.MpDrain);
            }

            await onHitBuffService.TriggerAsync(request.Origin, target, killed, request.Skill.BCards,
                request.Skill.UsesSecondaryWeapon, (ElementType)request.Skill.Element);
            await damageLeechService.ApplyAsync(request.Origin, dealt);
            if (!killed)
            {
                await damageLeechService.ReceiveAsync(target, dealt);
                await damageLeechService.DrainAsync(request.Origin, target, request.Skill.BCards);
            }

            request.Completion.TrySetResult(new HitOutcome(HitStatus.Landed, damage.Damage, damage.HitMode, killed, onyxDamage, newHp, hpBefore));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, logLanguage[LogLanguageKey.HIT_APPLY_FAILED], request.Target.Entity);
            request.Completion.TrySetException(ex);
        }
    }

    /// <summary>
    /// Type 37 subtype 31: "Decreases the opponent's HP by %s%%." 112 of the 122 declarations on
    /// skills are this subtype, and the case was not read at all.
    /// </summary>
    /// <remarks>
    /// The percentage is taken from maximum HP. The file says only "HP by %s%%"; off current HP
    /// the loss would halve and halve again without ever finishing anything, which is not what a
    /// skill declaring 90% is for.
    ///
    /// Subtype 32 hits the caster instead and no skill declares it, so it is left out.
    ///
    /// The loss can kill: it is part of the same subtraction as the blow, so the ordinary death
    /// path handles it and nothing says the effect must leave its victim standing.
    /// </remarks>
    private static int PercentageHpLoss(IAliveEntity origin, IAliveEntity target, IReadOnlyList<BCardDto> bCards)
    {
        var loss = 0;
        var distance = Math.Max(Math.Abs(origin.PositionX - target.PositionX), Math.Abs(origin.PositionY - target.PositionY));
        for (var i = 0; i < bCards.Count; i++)
        {
            var bCard = bCards[i];
            var percent = bCard.Effect() switch
            {
                BCardEffect.RecoveryAndDamagePercentDecreaseEnemyHp => bCard.FirstData,
                BCardEffect.BossMonstersSkillInflictDamageAfter when distance > bCard.FirstData => bCard.SecondData,
                BCardEffect.FourthGlacernonFamilyRaidAllInFieldReceiveDamage when distance <= bCard.FirstData => bCard.SecondData,
                _ => 0,
            };
            if (percent > 0)
            {
                loss += target.MaxHp * percent / 100;
            }
        }

        return loss;
    }

    private static void FlipIsAlive(IAliveEntity entity, bool alive)
    {
        switch (entity)
        {
            case PlayerComponentBundle p: p.IsAlive = alive; break;
            case MonsterComponentBundle m: m.IsAlive = alive; break;
            case NpcComponentBundle n: n.IsAlive = alive; break;
            case MateComponentBundle mate: mate.IsAlive = alive; break;
        }
    }

    /// <summary>
    /// Type 40, "Special Actions". Three of its subtypes are used by the game's skills, and all
    /// three move somebody:
    ///
    ///     11: Push your opponent back %s fields.          49 declarations
    ///     21: Draws enemies to %s fields away from you.    64
    ///     31: Charge at enemies within %s fields.          21
    /// </summary>
    /// <remarks>
    /// SUBTYPE 21 IS A PULL, not a taunt. The value is a distance - 0 to 4 across the file, and
    /// 0 means "up against you" - and the skills carrying it are called Drawing Shot, Rotating
    /// Hammer and Spider King's Draw. A taunt would have nothing to do with a number of fields.
    ///
    /// THE RULE FOR ALL THREE IS THE SAME: walk cell by cell and stop in front of the first
    /// obstacle. Jumping straight to the destination would put somebody inside a wall or past the
    /// edge of the map, and from there they cannot get out - the client and the server would
    /// disagree about where they are.
    ///
    /// Subtypes 41 "Run Away!" and 51 "Hide" are not written here: no skill carries them on its
    /// hit. Buffs carry them, and they act for as long as the buff lasts - running away in
    /// <see cref="MonsterAi" />, hiding through the buff service.
    /// </remarks>
    private async Task ApplySpecialActionsAsync(IReadOnlyList<BCardDto> bCards, IAliveEntity origin,
        IAliveEntity target, int resistance, bool isPvp)
    {
        for (var i = 0; i < bCards.Count; i++)
        {
            var bCard = bCards[i];
            var fields = Math.Max(0, (int)bCard.FirstData);
            switch (bCard.Effect())
            {
                // The target slides backwards along the line joining it to whoever struck.
                case BCardEffect.SpecialActionsPushBack when !Resists(resistance):
                    await SlideAsync(target, origin.PositionX, origin.PositionY, Math.Max(1, fields),
                        away: true, stopAt: 0, ForcedMoveKind.Push);
                    break;

                // The target is drawn in until it is `fields` away from the caster.
                case BCardEffect.SpecialActionsDrawEnemies when !Resists(resistance):
                    await SlideAsync(target, origin.PositionX, origin.PositionY, int.MaxValue,
                        away: false, stopAt: fields, ForcedMoveKind.Pull);
                    break;

                // Type 75: a chance (first) of moving `second` fields, the caster back from the
                // target or the target away from the caster; the second push only counts in PvP.
                case BCardEffect.JumpBackPushJumpBackChance or BCardEffect.JumpBackPushMoveBackChanceNegated
                    when random.RollsPercent(bCard.FirstData):
                    await SlideAsync(origin, target.PositionX, target.PositionY, Math.Max(1, (int)bCard.SecondData),
                        away: true, stopAt: 0, ForcedMoveKind.Push);
                    break;

                case BCardEffect.JumpBackPushPushBackChance or BCardEffect.JumpBackPushPushBackChanceNegated
                    when (isPvp || bCard.Effect() == BCardEffect.JumpBackPushPushBackChance)
                        && random.RollsPercent(bCard.FirstData) && !Resists(resistance):
                    await SlideAsync(target, origin.PositionX, origin.PositionY, Math.Max(1, (int)bCard.SecondData),
                        away: true, stopAt: 0, ForcedMoveKind.Push);
                    break;

                // The caster closes on the target and stops beside it.
                case BCardEffect.SpecialActionsCharge:
                    await SlideAsync(origin, target.PositionX, target.PositionY, Math.Max(1, fields),
                        away: false, stopAt: 1, ForcedMoveKind.Charge);
                    break;
            }
        }
    }

    // Type 30 subtype 1, "Draws enemy's attention to you". Nothing declares the negated subtype.
    private static bool DrawsAttention(IReadOnlyList<BCardDto> bCards)
    {
        for (var i = 0; i < bCards.Count; i++)
        {
            if (bCards[i].Effect() == BCardEffect.SpecialEffects2FocusEnemy)
            {
                return true;
            }
        }

        return false;
    }

    // Type 81 subtype 2: the target's chance of staying where it is.
    private bool Resists(int percent) => random.RollsPercent(percent);

    /// <summary>
    /// Walks <paramref name="entity" /> one cell at a time along the line to (towardsX, towardsY),
    /// for at most <paramref name="steps" /> cells, stopping before the first wall and never
    /// closing nearer than <paramref name="stopAt" /> cells.
    /// </summary>
    private static async Task SlideAsync(IAliveEntity entity, short towardsX, short towardsY,
        int steps, bool away, int stopAt, ForcedMoveKind kind)
    {
        var map = entity.MapInstance?.Map;
        if (map == null)
        {
            return;
        }

        // The step is the sign of the difference, so it runs diagonally when both coordinates
        // differ - the same way everything else in the game moves.
        var stepX = Math.Sign(entity.PositionX - towardsX);
        var stepY = Math.Sign(entity.PositionY - towardsY);
        if (!away)
        {
            stepX = -stepX;
            stepY = -stepY;
        }

        if (stepX == 0 && stepY == 0)
        {
            return;
        }

        var (x, y) = ForcedMovement.Destination(entity.PositionX, entity.PositionY, towardsX, towardsY, steps, stepX, stepY,
            stopAt, map.IsWalkable);

        if (x == entity.PositionX && y == entity.PositionY)
        {
            return;
        }

        // The client has to be told, or it goes on drawing the entity where it was and the two
        // sides stop agreeing about who is within reach of what.
        await entity.ForceMoveAsync(x, y, kind);
    }
}
