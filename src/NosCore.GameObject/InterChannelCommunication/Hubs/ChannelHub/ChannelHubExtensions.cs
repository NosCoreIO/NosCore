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
    private static readonly TimeSpan PingInterval = TimeSpan.FromSeconds(1);

    // A channel may start before the master server is up, so the first bind keeps trying with a growing
    // delay. Once bound, a ping is answered within a second or not at all, and the growing delay is
    // never used again: the master drops a channel it stops hearing from after fifteen seconds.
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
        await BindAsync(channelHub, channel, logger, logLanguage);
        while (true)
        {
            await Task.Delay(PingInterval);
            if (await MasterForgotTheChannelAsync(channelHub, logger, logLanguage))
            {
                await BindAgainAsync(channelHub, channel, logger, logLanguage);
            }
        }
    }

    private static async Task<bool> MasterForgotTheChannelAsync(IChannelHub channelHub, ILogger logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    {
        try
        {
            var registered = await channelHub.Ping();
            logger.LogTrace(logLanguage[LogLanguageKey.MASTER_SERVER_PING]);
            return !registered;
        }
        catch (Exception)
        {
            // No answer is not the same as "unknown channel": the next ping asks again.
            logger.LogWarning(logLanguage[LogLanguageKey.MASTER_SERVER_PING_FAILED]);
            return false;
        }
    }

    private static async Task BindAgainAsync(IChannelHub channelHub, Channel channel, ILogger logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    {
        try
        {
            await BindAsync(channelHub, channel, logger, logLanguage);
        }
        catch (Exception)
        {
            logger.LogError(logLanguage[LogLanguageKey.MASTER_SERVER_RETRY], PingInterval.TotalSeconds);
        }
    }

    private static async Task BindAsync(IChannelHub channelHub, Channel channel, ILogger logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    {
        await channelHub.Bind(WithoutCredentials(channel));
        logger.LogDebug(logLanguage[LogLanguageKey.REGISTRED_ON_MASTER]);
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
