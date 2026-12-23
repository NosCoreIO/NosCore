//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NosCore.Core.Observability;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.BattleService;

// What an attack took from one of its targets.
public readonly record struct SummonedBlow(IAliveEntity Target, int Damage);

public interface ISummonedStrikeService
{
    // Each dragon blessing the attacker bears may add a share of the damage a blow dealt.
    Task StrikeWithDragonsAsync(IAliveEntity attacker, IAliveEntity target, SkillInfo skill, HitOutcome outcome);

    // The attacker's synchronisation card may call up a hero, who strikes everyone the skill left standing.
    Task CallHeroAsync(IAliveEntity attacker, SkillInfo skill, IReadOnlyList<SummonedBlow> blows);
}

public sealed class SummonedStrikeService(IBattleStatsProvider statsProvider, IRandomProvider random, ICardCatalog cardCatalog,
    ISummonService summons, IHitQueue hitQueue, ISessionRegistry sessionRegistry, IGameEventDispatcher gameEvents, TimeProvider time,
    ILogger<SummonedStrikeService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    : ISummonedStrikeService, ISingletonService
{
    private const short DragonEffect = 7922;
    private const short HeroAnimation = 11;
    private const short OtherTargetsEffect = 1047;
    private const int NoCell = -1;
    private static readonly TimeSpan HeroStrikeDelay = TimeSpan.FromMilliseconds(450);

    public async Task StrikeWithDragonsAsync(IAliveEntity attacker, IAliveEntity target, SkillInfo skill, HitOutcome outcome)
    {
        if (skill.FixedDamage != null || outcome.Status != HitStatus.Landed || outcome.Killed)
        {
            return;
        }

        foreach (var dragon in statsProvider.GetStats(attacker).DragonStrikes ?? [])
        {
            var damage = (int)((long)outcome.Damage * dragon.Percent / 100);
            if (damage > 0 && random.Next(0, 100) < dragon.Chance)
            {
                await StrikeAsync(attacker, attacker, target, skill, damage, null, DragonEffect);
            }
        }
    }

    public async Task CallHeroAsync(IAliveEntity attacker, SkillInfo skill, IReadOnlyList<SummonedBlow> blows)
    {
        if (blows.Count == 0 || skill.CastId == 0 || attacker.MapInstance is not { } map
            || statsProvider.GetStats(attacker).HeroStrike is not { } strike || random.Next(0, 100) >= strike.Chance
            || cardCatalog.GetCard(strike.CardId)?.SummonedHeroVNum is not { } vnum
            || await summons.CallHeroAsync(attacker, vnum) is not { } hero)
        {
            return;
        }

        // The blow lands on its own later, so it must not pass for a part of the work this map is doing now.
        using (ExecutionContext.SuppressFlow())
        {
            _ = StrikeLaterAsync(map, hero, attacker, skill, blows, strike.Percent);
        }
    }

    private async Task StrikeLaterAsync(MapInstance map, MonsterComponentBundle hero, IAliveEntity attacker, SkillInfo skill,
        IReadOnlyList<SummonedBlow> blows, int percent)
    {
        var (attackerId, heroId) = (attacker.VisualId, hero.VisualId);
        await Task.Delay(HeroStrikeDelay, time);
        try
        {
            await map.Executor.RunAsync(async () =>
            {
                if (!BuffVitals.IsOn(hero, map) || !hero.IsAlive || !BuffVitals.IsOn(attacker, map))
                {
                    return;
                }

                var effect = hero.NpcMonster.BasicSkill;
                foreach (var blow in blows.Where(blow => blow.Damage >= 100 && BuffVitals.IsOn(blow.Target, map)
                    && Hostility.CanAttack(attacker, blow.Target)))
                {
                    await StrikeAsync(attacker, hero, blow.Target, skill, blow.Damage / 100 * percent, HeroAnimation, effect);
                    effect = OtherTargetsEffect;
                }
            });
        }
        catch (ObjectDisposedException) when (map.Executor.IsClosed)
        {
        }
        catch (Exception ex)
        {
            logger.LogError(ex, logLanguage[LogLanguageKey.HIT_PROCESSING_FAILED], attackerId, heroId);
            NosCoreMetrics.RecordFailure(FailureBoundary.Hit);
        }
    }

    // The damage counts as the attacker's own, whoever is drawn dealing it.
    private async Task StrikeAsync(IAliveEntity attacker, IAliveEntity drawn, IAliveEntity target, SkillInfo skill, int damage,
        short? animation, short effect)
    {
        var outcome = await hitQueue.EnqueueAsync(new HitRequest(
            Origin: attacker,
            Target: target,
            Skill: skill with { FixedDamage = damage, SparesTarget = true, BCards = [], ChargeBCards = null },
            IsPrimaryTarget: false,
            Completion: new TaskCompletionSource<HitOutcome>(TaskCreationOptions.RunContinuationsAsynchronously),
            Cancellation: CancellationToken.None));
        if (outcome.Status == HitStatus.Cancelled || target.MapInstance is not { } map)
        {
            return;
        }

        await HitPackets.SendTargetStatAsync(target, sessionRegistry);
        await map.SendPacketAsync(new SuPacket
        {
            VisualType = drawn.VisualType,
            VisualId = drawn.VisualId,
            TargetVisualType = target.VisualType,
            TargetId = target.VisualId,
            SkillVnum = null,
            AttackAnimation = animation,
            SkillEffect = effect,
            PositionX = NoCell,
            PositionY = NoCell,
            TargetIsAlive = target.IsAlive,
            HpPercentage = target.MaxHp > 0 ? (byte)(target.Hp * 100L / target.MaxHp) : (byte)0,
            Damage = (uint)outcome.Damage,
            HitMode = outcome.HitMode,
            SkillTypeMinusOne = 1,
        });
        await HitPackets.BroadcastTargetInfoAsync(target);
        await gameEvents.RaiseAsync(new EntityDamagedEvent(attacker, target, outcome.Damage, outcome.Killed, outcome.HpLeft, outcome.HpBefore));
    }
}
