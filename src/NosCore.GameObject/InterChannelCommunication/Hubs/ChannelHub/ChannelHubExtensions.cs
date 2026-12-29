//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Core;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;

public static class ChannelHubExtensions
{
    public static readonly TimeSpan PingInterval = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan LongestRetryDelay = TimeSpan.FromSeconds(4);

    // A channel may start before the master and outlive it. Whenever the master cannot be reached
    // it keeps trying, and whenever the master does not know it, after a restart or a stall, it
    // registers again, with the id and maintenance state it last had, and hands over what it holds.
    public static async Task BindUntilConnectedAsync(this IChannelHub channelHub, Channel channel, Func<Task> onRegistered,
        ILogger logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, CancellationToken stoppingToken)
    {
        var failures = 0;
        var maintenance = channel.StartInMaintenance;
        long? registeredId = null;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await channelHub.Bind(AsLastSeen(channel, maintenance, registeredId));
                logger.LogDebug(logLanguage[LogLanguageKey.REGISTRED_ON_MASTER]);
                var recovery = onRegistered();
                try
                {
                    // Restoring the players can take longer than the master's channel timeout.
                    while (!recovery.IsFaulted && !recovery.IsCanceled && await channelHub.Ping() is { IsRegistered: true } reply)
                    {
                        if (recovery.IsCompletedSuccessfully)
                        {
                            failures = 0;
                        }

                        maintenance = reply.IsMaintenance;
                        registeredId = reply.Id;
                        logger.LogTrace(logLanguage[LogLanguageKey.MASTER_SERVER_PING]);
                        await Task.Delay(PingInterval, stoppingToken);
                    }
                }
                finally
                {
                    // A second bind clears the channel's claims. Finish the first attempt before starting another.
                    await recovery;
                }

                logger.LogWarning(logLanguage[LogLanguageKey.MASTER_SERVER_FORGOT_SERVER]);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception)
            {
                var delay = RetryDelay(++failures);
                logger.LogError(logLanguage[LogLanguageKey.MASTER_SERVER_RETRY], delay.TotalSeconds);
                await Task.Delay(delay, stoppingToken);
            }
        }
    }

    private static TimeSpan RetryDelay(int failures) =>
        TimeSpan.FromSeconds(Math.Min(Math.Pow(2, failures), LongestRetryDelay.TotalSeconds));

    private static Channel AsLastSeen(Channel data, bool maintenance, long? registeredId) => new()
    {
        ClientName = data.ClientName,
        ClientType = data.ClientType,
        Port = data.Port,
        ServerId = data.ServerId,
        ChannelId = data.ChannelId,
        DisplayHost = data.DisplayHost,
        DisplayPort = data.DisplayPort,
        StartInMaintenance = maintenance,
        Host = data.Host,
        ConnectedAccountLimit = data.ConnectedAccountLimit,
        IsAct4 = data.IsAct4,
        RegisteredId = registeredId,
    };
}
