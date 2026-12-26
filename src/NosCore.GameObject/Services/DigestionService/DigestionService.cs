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
using Microsoft.Extensions.Options;
using NodaTime;
using NosCore.Core.Configuration;
using NosCore.Core.Observability;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.SpecialistCardService;
using NosCore.Networking;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Shared.Enumerations;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.DigestionService;

public sealed class DigestionService(
    ISessionRegistry sessionRegistry,
    IClock clock,
    IBuffService buffService,
    IOptions<WorldConfiguration> worldConfiguration,
    ILogger<DigestionService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IDigestionService, ISingletonService
{
    public const int FoodCap = 600;
    public const int EatEffect = 6000;
    public static readonly Duration TickInterval = Duration.FromSeconds(2);

    public async Task TickAsync(MapInstance mapInstance)
    {
        foreach (var session in sessionRegistry.GetClientSessionsByMapInstance(mapInstance.MapInstanceId))
        {
            try
            {
                if (session.HasPlayerEntity)
                {
                    await TickPlayerAsync(session.Character);
                }
            }
            catch (Exception ex)
            {
                NosCoreMetrics.RecordFailure(FailureBoundary.MapEntity);
                logger.LogWarning(ex, logLanguage[LogLanguageKey.DIGESTION_SESSION_TICK_FAILED], session.SessionId);
            }
        }
    }

    public async Task TickPlayerAsync(PlayerComponentBundle player)
    {
        var state = player.Digestion;
        (int Hp, int Mp, int Sp) food;
        (int Hp, int Mp) snack;

        await state.Lock.WaitAsync();
        try
        {
            if (!player.IsAlive)
            {
                state.Food.Clear();
                return;
            }

            if (!player.IsSitting)
            {
                state.Food.Clear();
            }

            var now = clock.GetCurrentInstant();
            if (now - state.LastTick < TickInterval)
            {
                return;
            }

            // Stepping by the interval keeps a two second rhythm whatever the length of a map tick; after a
            // stall it restarts from now so the missed ticks do not land all at once.
            state.LastTick = now - state.LastTick < TickInterval * 2 ? state.LastTick + TickInterval : now;
            if (state.Food.IsEmpty && state.Snack.IsEmpty)
            {
                return;
            }

            food = state.Food.Tick(FoodCap);
            snack = state.Snack.Tick();
        }
        finally
        {
            state.Lock.Release();
        }

        if (food.Sp > 0 && player.SpPoint < worldConfiguration.Value.MaxSpPoints)
        {
            player.AddSpPoints(food.Sp, worldConfiguration);
            await player.SendPacketAsync(player.GenerateSpPoint(worldConfiguration));
        }

        // The team shares in a snack.
        var healedMates = await player.HealAsync(buffService, food.Hp + snack.Hp, food.Mp + snack.Mp, snack.Hp);
        await player.SendPacketsAsync(healedMates.Select(m => m.GeneratePst()));
    }
}
