//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Core.Observability;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.MateService
{
    public sealed record MateStrike(IAliveEntity Target, int CastTime, AttackKind Kind, short SkillVNum, Func<Task<bool>> Strike);

    public interface IMateStrikeService
    {
        // False when the attacker is already winding up or an instant strike was refused.
        Task<bool> StrikeAsync(INonPlayableEntity attacker, MateStrike strike);
    }

    public sealed class MateStrikeService(IClock clock, IBuffService buffService, ILogger<MateStrikeService> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IMateStrikeService, ISingletonService
    {
        public async Task<bool> StrikeAsync(INonPlayableEntity attacker, MateStrike strike)
        {
            if (attacker.CastingUntil > clock.GetCurrentInstant() || attacker.MapInstance is not { } map)
            {
                return false;
            }

            if (CastTimes.Milliseconds(attacker, strike.CastTime, strike.Kind, buffService) == 0)
            {
                return await strike.Strike();
            }

            attacker.CastingUntil = Instant.MaxValue;
            // The owner's own packets must not wait for the wind-up, so it runs outside the one that gave the order.
            using (ExecutionContext.SuppressFlow())
            {
                _ = Task.Run(() => WindUpAsync(attacker, map, strike));
            }

            return true;
        }

        private async Task WindUpAsync(INonPlayableEntity attacker, MapInstanceGenerationService.MapInstance map, MateStrike strike)
        {
            try
            {
                await map.Executor.RunHandlerAsync(async () =>
                {
                    try
                    {
                        if (map.EcsWorld.IsAlive(attacker.Entity) && map.EcsWorld.IsAlive(strike.Target.Entity))
                        {
                            await strike.Strike();
                        }
                    }
                    finally
                    {
                        if (map.EcsWorld.IsAlive(attacker.Entity) && ReferenceEquals(attacker.MapInstance, map))
                        {
                            attacker.CastingUntil = Instant.MinValue;
                        }
                    }
                });
            }
            catch (ObjectDisposedException) when (map.Executor.IsClosed)
            {
            }
            catch (Exception ex)
            {
                logger.LogError(ex, logLanguage[LogLanguageKey.MONSTER_CAST_FAILED], strike.SkillVNum, attacker.VisualId);
                NosCoreMetrics.RecordFailure(FailureBoundary.MapEntity);
            }
        }
    }
}
