//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Core.Observability;
using NosCore.GameObject.Ecs.Ticks;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.MapInstanceGenerationService
{
    public sealed class MapLifeLoop(MapInstance map, MapTickSchedule ticks, IClock clock, ILogger logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    {
        private readonly Lock _lifeLock = new();
        private CancellationTokenSource? _lifeCts;
        private Task? _lifeLoop;
        private bool _reportedAwake;

        // The traces show the monsters of a map acting on one shared step, most often 270 to 350 ms long.
        public static readonly TimeSpan TickLength = TimeSpan.FromMilliseconds(300);

        // One awaited loop per map replaces per-entity timers: entity AI
        // steps run sequentially inside the tick, so a slow tick delays the next one
        // instead of overlapping it, and a sleeping map costs one early-out per tick
        // instead of thousands of idle timers.
        public Task StartAsync()
        {
            lock (_lifeLock)
            {
                if (_lifeLoop == null)
                {
                    _lifeCts = new CancellationTokenSource();
                    var token = _lifeCts.Token;
                    // Armed here rather than in the loop, so the map is ticking once this returns.
                    var timer = new PeriodicTimer(TickLength, map.Time);

                    // The loop must not inherit the work that started it, such as a handler on the
                    // entry map, or its ticks would count as that map's work.
                    using (ExecutionContext.SuppressFlow())
                    {
                        _lifeLoop = Task.Run(() => RunLifeLoopAsync(timer, token));
                    }
                }
            }

            return Task.CompletedTask;
        }

        private async Task RunLifeLoopAsync(PeriodicTimer timer, CancellationToken token)
        {
            using var _ = timer;
            try
            {
                while (await timer.WaitForNextTickAsync(token))
                {
                    try
                    {
                        await map.Executor.RunAsync(TickAsync);
                    }
                    catch (ObjectDisposedException) when (map.Executor.IsClosed)
                    {
                        return;
                    }
                    catch (Exception e)
                    {
                        NosCoreMetrics.RecordFailure(FailureBoundary.MapTick);
                        logger.LogError(e, logLanguage[LogLanguageKey.MAP_LIFE_TICK_FAILED], map.Map.MapId);
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        // Every step of the tick is guarded on its own, so one faulty entity or service does
        // not cost the rest of the map its buffs, regeneration or respawns for that tick.
        private async Task TickAsync()
        {
            var mapId = new KeyValuePair<string, object?>("map.id", (int)map.Map.MapId);
            await RunTicksAsync(ticks.Always);
            if (map.IsSleeping)
            {
                if (_reportedAwake)
                {
                    _reportedAwake = false;
                    NosCoreMetrics.MapPlayers.Record(0, mapId);
                    NosCoreMetrics.MapMonsters.Record(0, mapId);
                }

                return;
            }

            var started = Stopwatch.GetTimestamp();
            await RunTicksAsync(ticks.Awake);
            _reportedAwake = true;
            NosCoreMetrics.MapTickDuration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds, mapId);
            NosCoreMetrics.MapPlayers.Record(map.Sessions.Count, mapId);
            NosCoreMetrics.MapMonsters.Record(map.MonsterCount, mapId);
        }

        private async Task RunTicksAsync(IReadOnlyList<IMapTick> ticks)
        {
            foreach (var tick in ticks)
            {
                try
                {
                    await tick.TickAsync(map, clock.GetCurrentInstant());
                }
                catch (Exception e)
                {
                    NosCoreMetrics.RecordFailure(FailureBoundary.MapTick);
                    logger.LogError(e, logLanguage[LogLanguageKey.MAP_LIFE_STEP_FAILED], tick.GetType().Name, map.Map.MapId);
                }
            }
        }

        // A tick already running walks the entities of the map's world, so it has to finish
        // before the world goes - unless the tick is what is disposing the map.
        public async Task StopAsync()
        {
            Task? lifeLoop;
            lock (_lifeLock)
            {
                _lifeCts?.Cancel();
                lifeLoop = _lifeLoop;
            }

            if (!map.Executor.IsCurrent && lifeLoop != null)
            {
                await lifeLoop;
            }

            lock (_lifeLock)
            {
                _lifeCts?.Dispose();
                _lifeCts = null;
                _lifeLoop = null;
            }
        }
    }
}
