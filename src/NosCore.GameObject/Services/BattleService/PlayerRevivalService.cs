//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NosCore.Core.Observability;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.Networking;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using NodaTime;
using NosCore.GameObject.Ecs.Components;

namespace NosCore.GameObject.Services.BattleService;

public sealed class PlayerRevivalService(
    IRespawnService respawnService,
    IMapChangeService mapChangeService,
    IMateRevivalService mateRevivalService,
    ILowLevelBuffService lowLevelBuffService,
    ISessionRegistry sessionRegistry,
    IClock clock,
    TimeProvider time,
    ILogger<PlayerRevivalService> logger,
    ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IPlayerRevivalService
{
    public static readonly TimeSpan AnswerTimeout = TimeSpan.FromSeconds(30);

    public async Task ReviveHereAsync(ClientSession session, int percent)
    {
        var character = session.Character;
        RestoreLife(character, percent);
        await BroadcastReviveAsync(session, character.PositionX, character.PositionY, inPlace: true);
    }

    public async Task ReviveAtSavePointAsync(ClientSession session)
    {
        var character = session.Character;
        var respawnMapTypeId = respawnService.ResolveRevivalMapTypeId(character);
        var (mapId, x, y) = respawnService.GetRespawnLocation(character, respawnMapTypeId);

        RestoreLife(character, 100);
        await mapChangeService.ChangeMapAsync(session, mapId, x, y);
        await BroadcastReviveAsync(session, x, y, inPlace: false);
    }

    public void ReviveAtSavePointUnlessAnswered(PlayerComponentBundle player)
    {
        var mapInstanceId = player.MapInstance?.MapInstanceId;
        var askedAt = clock.GetCurrentInstant();
        player.ReviveAskedAt = askedAt;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(AnswerTimeout, time);
                if (player.ReviveAskedAt != askedAt || player.IsAlive || player.MapInstance?.MapInstanceId != mapInstanceId
                    || sessionRegistry.GetSessionByCharacterId(player.CharacterId) is not { } session)
                {
                    return;
                }

                player.ReviveAskedAt = default;
                await ReviveAtSavePointAsync(session);
            }
            catch (Exception e)
            {
                logger.LogError(e, logLanguage[LogLanguageKey.REVIVE_TIMEOUT_FAILED], player.CharacterId);
                NosCoreMetrics.Failures.Add(1, new KeyValuePair<string, object?>("boundary", "revive_timeout"));
            }
        });
    }

    private static void RestoreLife(PlayerComponentBundle character, int percent)
    {
        character.Mp = Math.Max(1, character.MaxMp * percent / 100);
        character.Update((ref HealthComponent health) =>
        {
            health.Hp = Math.Max(1, health.MaxHp * percent / 100);
            health.IsAlive = true;
        });
    }

    private async Task BroadcastReviveAsync(ClientSession session, short x, short y, bool inPlace)
    {
        var character = session.Character;
        var mapInstance = character.MapInstance;
        if (mapInstance == null) return;

        // A map change has already brought the team along.
        if (inPlace)
        {
            await mateRevivalService.RejoinOwnerAsync(character, x, y);
        }

        await character.TeleportAsync(x, y);

        await mapInstance.SendPacketAsync(new RevivePacket
        {
            VisualType = VisualType.Player,
            VisualId = character.VisualId,
            Data = 0,
        });

        await session.SendPacketAsync(character.GeneratePinit());
        await session.SendPacketAsync(character.GenerateStat());
        await lowLevelBuffService.RefreshAsync(character);
    }
}
