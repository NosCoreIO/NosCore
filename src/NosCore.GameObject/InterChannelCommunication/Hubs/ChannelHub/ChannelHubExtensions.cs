//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Core;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using Polly;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;

public static class ChannelHubExtensions
{
    // A channel may start before the master server is up, so it keeps trying with a growing delay.
    // Once bound it pings every second, and the process exits when the master forgets it.
    public static Task BindUntilConnectedAsync(this IChannelHub channelHub, Channel channel, ILogger logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage) =>
        Policy
            .Handle<Exception>()
            .WaitAndRetryForeverAsync(retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)),
                (_, __, timeSpan) =>
                    logger.LogError(
                        logLanguage[LogLanguageKey.MASTER_SERVER_RETRY],
                        timeSpan.TotalSeconds)
            ).ExecuteAsync(() => BindAndPingAsync(channelHub, channel, logger, logLanguage));

    private static async Task BindAndPingAsync(IChannelHub channelHub, Channel channel, ILogger logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    {
        await channelHub.Bind(WithoutCredentials(channel));
        logger.LogDebug(logLanguage[LogLanguageKey.REGISTRED_ON_MASTER]);

        await Policy
            .HandleResult<bool>(ping => ping)
            .WaitAndRetryForeverAsync(retryAttempt => TimeSpan.FromSeconds(1),
                (_, __, timeSpan) =>
                    logger.LogTrace(
                        logLanguage[LogLanguageKey.MASTER_SERVER_PING])
            ).ExecuteAsync(channelHub.Ping);
        logger.LogError(
            logLanguage[LogLanguageKey.MASTER_SERVER_PING_FAILED]);
        Environment.Exit(0);
    }

    private static Channel WithoutCredentials(Channel data) => new()
    {
        ClientName = data.ClientName,
        ClientType = data.ClientType,
        Port = data.Port,
        ServerId = data.ServerId,
        ChannelId = data.ChannelId,
        DisplayHost = data.DisplayHost,
        DisplayPort = data.DisplayPort,
        StartInMaintenance = data.StartInMaintenance,
        Host = data.Host,
        ConnectedAccountLimit = data.ConnectedAccountLimit,
        IsAct4 = data.IsAct4,
    };
}
