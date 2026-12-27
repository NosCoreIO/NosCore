//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Components;
using NosCore.Data.Enumerations.Battle;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Core.Concurrency;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.ExtraVitalsService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.RuneService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets.Enumerations;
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
    IOnHitBuffService onHitBuffService,
    IDamageLeechService damageLeechService,
    IDamageReflectionService damageReflectionService,
    IManaShieldService manaShieldService,
    IMagicArmourService magicArmourService,
    IDamageAbsorptionService damageAbsorptionService,
    IDamageTransferService damageTransferService,
    IExtraVitalsService extraVitals,
    ILimitedUseChanceService limitedUseChance,
    IAggroService aggroService,
    IRandomProvider random,
    IRaidDamageService raidDamage,
    IRunePowerService runePowers,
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
        // A blow that left its caster earlier, such as a delayed cast, lands only if the caster is
        // still alive and on the target's map, and is no monster of an instance that has ended since.
        if (!map.EcsWorld.IsAlive(request.Target.Entity) || !request.Origin.IsAlive
            || !ReferenceEquals(request.Origin.MapInstance, map)
            || (map.MonstersStandStill && request.Origin is MonsterComponentBundle)
            || (map.OnlyPlayersAct && request.Origin is not PlayerComponentBundle))
        {
            Cancel(request);
            return Task.CompletedTask;
        }

        return TryApplyHit(request);
    }

    private static void Cancel(HitRequest request) =>
        request.Completion.TrySetResult(new HitOutcome(HitStatus.Cancelled, 0, SuPacketHitMode.SuccessAttack, false));

    // async because the effects a blow carries are awaited below: they have to follow the
    // blow, not race it.
    private async Task TryApplyHit(HitRequest request)
    {
        try
        {
            if (request.Cancellation.IsCancellationRequested || !request.Target.IsAlive)
            {
                Cancel(request);
                return;
            }

            if (buffService.HasEffect(request.Origin, BCardEffect.NoDefeatAndNoDamageNeverCauseDamage)
                || buffService.HasEffect(request.Target, BCardEffect.NoDefeatAndNoDamageNeverReceiveDamage))
            {
                request.Completion.TrySetResult(new HitOutcome(HitStatus.Missed, 0, SuPacketHitMode.Miss, false));
                return;
            }

            var blow = await RollAsync(request);
            RememberFirstStrike(request, blow);
            if ((blow.Damage.HitMode == SuPacketHitMode.Miss && !blow.Blocked) || (blow.Damage.Damage <= 0 && !blow.DebuffOnly))
            {
                if (blow.Damage.HitMode == SuPacketHitMode.Miss)
                {
                    await damageLeechService.DodgedAsync(request.Target);
                    await onHitBuffService.DodgedAsync(request.Origin, request.Target, request.Skill.BCards);
                }

                request.Completion.TrySetResult(new HitOutcome(HitStatus.Missed, 0, blow.Damage.HitMode, false));
                return;
            }

            var landing = await LandAsync(request, blow);
            await FollowUpAsync(request, blow, landing);
            request.Completion.TrySetResult(new HitOutcome(HitStatus.Landed, landing.Damage, blow.Damage.HitMode,
                landing.Killed, landing.OnyxDamage, landing.NewHp, landing.HpBefore, landing.Killed && landing.NewHp > 0));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, logLanguage[LogLanguageKey.HIT_APPLY_FAILED], request.Target.Entity);
            request.Completion.TrySetException(ex);
        }
    }

    // A miss counts as the first strike, and so does a skill without damage, but only on the target it was aimed at.
    private static void RememberFirstStrike(HitRequest request, Blow blow)
    {
        var target = request.Target;
        if ((!blow.DebuffOnly || request.IsPrimaryTarget) && target.FirstHitCharacterId == null
            && target.MapInstance?.EcsWorld.TryGetComponent<PlayerComponent>(request.Origin.CreditedHandle()) is { } striker)
        {
            target.FirstHitCharacterId = striker.CharacterId;
        }
    }

    // What the blow is worth before the target's own protections: the roll, or the skill's fixed
    // or debuff-only value, and everything that scales it.
    private async Task<Blow> RollAsync(HitRequest request)
    {
        var target = request.Target;
        var isPvp = Hostility.IsPvp(request.Origin, target);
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

        if (request.Origin is MonsterComponentBundle && !request.Origin.FightsForPlayers() && request.Skill.FixedDamage == null && damage.Damage > 0
            && target.MapInstance.MonsterDamagePercent is not 100 and var kept)
        {
            damage = damage with { Damage = Math.Max(1, damage.Damage * kept / 100) };
        }

        if (damage.HitMode == SuPacketHitMode.CriticalAttack)
        {
            limitedUseChance.CountCriticalHit(request.Origin);
            limitedUseChance.CountCriticalHitTaken(target);
        }
        if (request.IsPrimaryTarget && !debuffOnly)
        {
            await buffService.CountAttackMadeAsync(request.Origin, damage.HitMode != SuPacketHitMode.Miss);
        }

        if (rolled && damage.HitMode != SuPacketHitMode.Miss)
        {
            damage = damage with { Damage = await EnemyMark.SpendAsync(buffService, request.Origin, target, damage.Damage) };
        }

        if (isPvp && !debuffOnly && request.Skill.FixedDamage == null)
        {
            damage = damage with { Damage = DamageModifiers.PvpDamage(damage.Damage, BattleStatsProvider.ForSkill(attackerStats, request.Skill), defenderStats) };
        }

        if (!debuffOnly && damage.HitMode != SuPacketHitMode.Miss && MaxHpShare(request.Skill.BCards) is > 0 and var share)
        {
            damage = damage with { Damage = Math.Max(1, target.MaxHp / 100 * share), OnyxDragon = false };
        }

        if (!debuffOnly && damage.HitMode != SuPacketHitMode.Miss && defenderStats.MaxHpPercentPerHit > 0)
        {
            damage = damage with { Damage = Math.Max(1, target.MaxHp / 100 * defenderStats.MaxHpPercentPerHit), OnyxDragon = false };
        }

        if (!debuffOnly && damage.HitMode != SuPacketHitMode.Miss && defenderStats.HitsToKill > 0)
        {
            damage = damage with { Damage = Math.Max(1, target.MaxHp / defenderStats.HitsToKill), OnyxDragon = false };
        }

        if (damage.HitMode == SuPacketHitMode.CriticalAttack
            && limitedUseChance.SpendCriticalDamageCap(target, damage.Damage) is { } cap)
        {
            damage = damage with { Damage = cap };
        }

        if (attackerStats.DamageCap is { } mostDealt && damage.Damage > mostDealt)
        {
            damage = damage with { Damage = mostDealt };
        }

        var critical = damage.HitMode == SuPacketHitMode.CriticalAttack;

        // The client draws a blow that KeepsHp or AbsorbsBlows blocks as a miss; the line still carries what it would have dealt.
        var blocked = (defenderStats.KeepsHp || defenderStats.HpLocked || defenderStats.AbsorbsBlows) && !debuffOnly && damage.HitMode != SuPacketHitMode.Miss && damage.Damage > 0;
        if (blocked)
        {
            damage = damage with { HitMode = defenderStats.KeepsHp || defenderStats.AbsorbsBlows ? SuPacketHitMode.Miss : damage.HitMode, OnyxDragon = false };
        }

        var powers = debuffOnly || damage.HitMode == SuPacketHitMode.Miss ? RunePowerHit.None : runePowers.Roll(request.Origin);
        if (defenderStats is { HitsToKill: <= 0, MaxHpPercentPerHit: <= 0 })
        {
            damage = damage with { Damage = damage.Damage + powers.Damage };
        }

        return new Blow(damage, BattleStatsProvider.ForSkill(attackerStats, request.Skill), defenderStats, debuffOnly, isPvp, blocked, critical, powers.Cards);
    }

    // Takes the blow off the target's HP through its shields and settles whether it died.
    private async Task<Landing> LandAsync(HitRequest request, Blow blow)
    {
        var target = request.Target;
        var damage = blow.Damage;
        var hpBefore = target.Hp;
        if (blow.Blocked)
        {
            return new Landing(damage.Damage, 0, hpBefore, hpBefore, 0, false, false);
        }

        if (!blow.DebuffOnly)
        {
            damage = damage with { Damage = damage.Damage - await damageTransferService.TransferAsync(request.Origin, target, damage.Damage) };
        }

        var absorbed = blow.DebuffOnly ? null : damageAbsorptionService.Absorb(target, damage.Damage);
        if (absorbed != null)
        {
            damage = damage with { Damage = Math.Max(0, absorbed.Value), OnyxDragon = false };
        }

        var onyxDamage = damage.OnyxDragon ? damage.Damage / 2 : 0;
        var hpDamage = absorbed ?? await manaShieldService.AbsorbAsync(target,
            blow.DebuffOnly ? damage.Damage : await magicArmourService.AbsorbAsync(target, damage.Damage));
        var spared = blow.DebuffOnly ? 0 : await extraVitals.CoverHpAsync(target, Math.Max(0, hpDamage) + onyxDamage);

        // Damage proportional to HP rather than to the stats, on top of the blow.
        var hpLoss = blow.Defender.HitsToKill > 0 ? 0 : StrikeHpLoss(request.Origin, target, request.Skill.BCards);
        var newHp = target.Hp - hpDamage - onyxDamage + spared - hpLoss;
        if (hpDamage < 0)
        {
            newHp = Math.Min(newHp, Math.Max(target.Hp, target.MaxHp));
        }
        var overkill = 0;
        var heldAtOne = false;
        var killed = false;
        if (newHp <= 0 && (blow.Defender.CannotDie || blow.Attacker.CannotKill || request.Skill.SparesTarget))
        {
            heldAtOne = true;
            newHp = 1;
        }
        else if (newHp <= 0)
        {
            overkill = -newHp;
            newHp = 0;
            killed = true;
        }
        else
        {
            killed = FallsEarly(target, newHp);
        }

        target.Hp = newHp;
        if (killed)
        {
            // HealthComponent.IsAlive is independent of Hp in the ECS (the generated
            // setters only sync what's assigned), so we flip it explicitly here to keep
            // IAliveEntity.IsAlive honest for subsequent attackers and packet fields.
            Fall(target);
            if (blow.IsPvp)
            {
                await buffService.ApplyKillerHpCardsAsync(target, request.Origin);
            }

            await buffService.ClearAsync(target);
        }

        return new Landing(damage.Damage, onyxDamage, hpBefore, newHp, overkill, heldAtOne, killed);
    }

    // What follows a blow that landed: movement, credit, reactions and the skill's cards.
    private async Task FollowUpAsync(HitRequest request, Blow blow, Landing landing)
    {
        var target = request.Target;
        var killed = landing.Killed;

        // A push, a pull or a charge, if the skill declares one. Before the hit list
        // below rather than after it: the credit for the blow does not depend on where
        // anybody ended up, but a later reader will expect the position to be settled.
        if (!killed)
        {
            await SkillMovement.ApplyAsync(random, request.Skill.BCards, request.Origin, target,
                blow.Defender.ForcedMovementResistance, blow.IsPvp, request.IsPrimaryTarget);
            await SkillMovement.ApplyAsync(random, runePowers.GetKnockBacks(request.Origin), request.Origin, target,
                blow.Defender.ForcedMovementResistance, blow.IsPvp, movesCaster: false);

            if (request.Skill.ProvokesTargets || DrawsAttention(request.Skill.BCards))
            {
                aggroService.TurnOn(target, request.Origin);
            }
        }

        // Track contribution per attacker so reward distribution can weight by
        // damage dealt. Overkill damage is clipped so late arrivals don't get
        // credit for more than the target actually had.
        var struck = blow.Blocked ? 0 : landing.Damage + landing.OnyxDamage - landing.Overkill;
        if (struck > 0)
        {
            var creditedHandle = request.Origin.CreditedHandle();
            var credited = landing.HeldAtOne ? landing.Dealt : struck;
            if (credited > 0)
            {
                target.HitList[creditedHandle] = target.HitList.GetValueOrDefault(creditedHandle) + credited;
            }
        }

        var dealt = landing.Dealt;
        // Cards that answer a hit answer a blocked one too, by the damage it would have dealt.
        var received = blow.Blocked ? landing.Damage : dealt;
        raidDamage.Landed(request.Origin, target, dealt + landing.Overkill);
        if (!killed && dealt > 0 && !ReferenceEquals(request.Origin, target))
        {
            await buffService.CountDamageTakenAsync(target, dealt);
            await buffService.CountHitTakenAsync(target, dealt);
        }

        if (!killed)
        {
            if (landing.Damage > 0 && !ReferenceEquals(request.Origin, target))
            {
                await buffService.RevealStruckAsync(target);
            }

            await buffService.ShakeOffDebuffAsync(target);
            await damageReflectionService.ReflectAsync(target, request.Origin, received, blow.Critical);
        }

        // Players get no standing regen and mates no regen until 4s after being hit. Monster damage doesn't need
        // tracking; they don't regen.
        if (target is PlayerComponentBundle hurtCharacter)
        {
            regenerationService.NotifyDamaged(hurtCharacter);
        }
        else if (target is MateComponentBundle hurtMate)
        {
            regenerationService.NotifyDamaged(hurtMate);
        }

        if (!killed && request.Skill.BCards.Count > 0)
        {
            await buffService.InflictCardsAsync(target, request.Origin, request.Skill.BCards);
            await buffService.ChangeBarsBySkillAsync(target, request.Origin, [.. request.Skill.BCards.Where(TakesFromABar)], onCaster: false);
        }

        if (!killed && blow.PowerCards.Count > 0)
        {
            await buffService.InflictCardsAsync(target, request.Origin, blow.PowerCards);
        }

        if (blow.IsPvp && !killed && !blow.Blocked && blow.Attacker.PvpShell.MpDrain > 0 && !blow.Defender.PvpShell.ProtectedFromManaDrain
            && !buffService.KeepsMp(target))
        {
            target.Mp = Math.Max(0, target.Mp - blow.Attacker.PvpShell.MpDrain);
        }

        if (blow.Blocked && blow.Defender.AbsorbsBlows)
        {
            await onHitBuffService.AbsorbedAsync(target);
        }

        await onHitBuffService.TriggerAsync(request.Origin, target, killed, request.Skill.BCards,
            request.Skill.UsesSecondaryWeapon, (ElementType)request.Skill.Element);
        await damageLeechService.ApplyAsync(request.Origin, dealt);
        if (!killed)
        {
            await damageLeechService.ReceiveAsync(target, received);
            if (!blow.Blocked)
            {
                await damageLeechService.DrainAsync(request.Origin, target, request.Skill.BCards);
            }
        }
    }

    private readonly record struct Blow(DamageResult Damage, CombatStats Attacker, CombatStats Defender, bool DebuffOnly, bool IsPvp, bool Blocked, bool Critical,
        IReadOnlyList<BCardDto> PowerCards);

    private readonly record struct Landing(int Damage, int OnyxDamage, int HpBefore, int NewHp, int Overkill, bool HeldAtOne, bool Killed)
    {
        public int Dealt => Math.Max(0, HpBefore - NewHp);
    }

    private static bool TakesFromABar(BCardDto bCard) => BCardVitals.TryGet(bCard.Effect(), out var vital) && !vital.Gain;

    // Type 37 subtype 31, "Decreases the opponent's HP by %s%%": such a blow takes whole hundredths of the
    // target's maximum HP and nothing else, whatever the attack, the defence or a critical would make of it.
    private static int MaxHpShare(IReadOnlyList<BCardDto> bCards)
    {
        var percent = 0;
        for (var i = 0; i < bCards.Count; i++)
        {
            if (bCards[i].Effect() == BCardEffect.RecoveryAndDamagePercentDecreaseEnemyHp)
            {
                percent += bCards[i].FirstData;
            }
        }

        return percent;
    }

    // The raid bosses' strikes that also take a share of the maximum HP on top of the blow, by distance.
    private static int StrikeHpLoss(IAliveEntity origin, IAliveEntity target, IReadOnlyList<BCardDto> bCards)
    {
        var loss = 0;
        var distance = Math.Max(Math.Abs(origin.PositionX - target.PositionX), Math.Abs(origin.PositionY - target.PositionY));
        for (var i = 0; i < bCards.Count; i++)
        {
            var bCard = bCards[i];
            var percent = bCard.Effect() switch
            {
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

    private static bool FallsEarly(IAliveEntity target, int hp) =>
        target is MonsterComponentBundle monster && hp * 100L < (long)monster.FallsAtPercent * monster.MaxHp;

    private static void Fall(IAliveEntity entity)
    {
        switch (entity)
        {
            case PlayerComponentBundle p: p.Fall(); break;
            case MonsterComponentBundle m: m.IsAlive = false; break;
            case NpcComponentBundle n: n.IsAlive = false; break;
            case MateComponentBundle mate: mate.IsAlive = false; break;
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
}
