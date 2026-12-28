//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Core;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.Shared.I18N;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Wolverine.Attributes;

namespace NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub
{
    public class ChannelHub(ILogger<ChannelHub> logger, MasterClientList masterClientList,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage, IClock clock)
        : IChannelHub
    {
        public Task Bind(Channel data) => throw new InvalidOperationException("The master server is not a channel");

        public Task<PingChannelReply> Ping() => throw new InvalidOperationException("The master server is not a channel");

        public Task<bool> IsRegisteredAsync() => throw new InvalidOperationException("The master server is not a channel");

        public Task<bool> IsInMaintenanceAsync() => throw new InvalidOperationException("The master server is not a channel");

        public Task<bool> IsInMaintenanceAsync(string channelKey) =>
            Task.FromResult(masterClientList.Channels.TryGetValue(channelKey, out var channel) && channel.IsMaintenance);

        public Task<List<ChannelInfo>> GetCommunicationChannels()
        {
            return Task.FromResult(masterClientList.Channels.Values.ToList());
        }

        public Task SetMaintenance(bool isGlobal, bool value)
        {
            if (!isGlobal)
            {
                throw new InvalidOperationException("The master server is not a channel");
            }

            foreach (var channel in masterClientList.Channels)
            {
                channel.Value.IsMaintenance = value;
            }

            return Task.CompletedTask;
        }

        public Task Bind(string channelKey, Channel data)
        {
            var id = IdFor(channelKey, data.RegisteredId);
            logger.LogDebug(logLanguage[LogLanguageKey.AUTHENTICATED_SUCCESS],
                id.ToString(CultureInfo.CurrentCulture),
                data.ClientName);
            // A channel binding again, after it restarted or this master lost sight of it, claims the
            // accounts it still holds afresh; whatever it held before is gone with it.
            ReleaseAccountsOf(channelKey);
            masterClientList.ConnectedAccounts[channelKey] = new ConcurrentDictionary<long, Subscriber>();
            var serv = new ChannelInfo
            {
                Name = data.ClientName,
                Host = data.Host,
                Port = data.Port,
                DisplayPort = (ushort?)data.DisplayPort,
                DisplayHost = data.DisplayHost,
                IsMaintenance = data.StartInMaintenance,
                Id = id,
                ConnectedAccountLimit = data.ConnectedAccountLimit,
                Type = data.ClientType,
                IsAct4 = data.IsAct4,
                ServerId = data.ServerId,
            };
            masterClientList.Channels.AddOrUpdate(channelKey, serv, (_, _) => serv);
            masterClientList.LastSeen[channelKey] = clock.GetCurrentInstant();
            return Task.CompletedTask;
        }

        // How long after a master starts a channel that outlived it can take to bind again: its longest
        // wait between tries, and a ping either side.
        public static readonly Duration ReturnWindow =
            Duration.FromTimeSpan(ChannelHubExtensions.LongestRetryDelay + 2 * ChannelHubExtensions.PingInterval);

        // The channel list numbers worlds in id order, so a channel keeps the id it had: the one
        // this master gave it before it restarted, else the one it brings from an earlier master.
        private long IdFor(string channelKey, long? registeredId)
        {
            lock (masterClientList.ChannelIds)
            {
                if (!masterClientList.ChannelIds.TryGetValue(channelKey, out var id))
                {
                    if (registeredId is { } kept && TryTakeBack(kept))
                    {
                        id = kept;
                    }
                    else
                    {
                        id = masterClientList.ConnectionCounter + 1;
                        masterClientList.NumberedFresh[channelKey] = clock.GetCurrentInstant();
                    }

                    masterClientList.ChannelIds[channelKey] = id;
                }

                masterClientList.ConnectionCounter = (int)Math.Max(masterClientList.ConnectionCounter, id);
                return id;
            }
        }

        // A new world that binds while the others are still finding a master that restarted takes the
        // lowest free number, which may be one of theirs. The one coming back gets it, and the new world,
        // which nobody has known by that number for long, moves past every number in use.
        private bool TryTakeBack(long id)
        {
            if (masterClientList.ChannelIds.FirstOrDefault(c => c.Value == id) is not { Key: { } holder })
            {
                return true;
            }

            if (!masterClientList.NumberedFresh.TryGetValue(holder, out var numberedAt)
                || clock.GetCurrentInstant() - numberedAt > ReturnWindow)
            {
                return false;
            }

            var moved = Math.Max(masterClientList.ConnectionCounter, id) + 1;
            masterClientList.ChannelIds[holder] = moved;
            masterClientList.ConnectionCounter = (int)moved;
            if (masterClientList.Channels.TryGetValue(holder, out var channel))
            {
                channel.Id = moved;
            }

            if (masterClientList.ConnectedAccounts.TryGetValue(holder, out var subscribers))
            {
                foreach (var subscriber in subscribers.Values)
                {
                    subscriber.ChannelId = moved;
                }
            }

            return true;
        }

        public Task SetMaintenance(string channelKey, bool isGlobal, bool value)
        {
            if (isGlobal)
            {
                return SetMaintenance(true, value);
            }

            if (masterClientList.Channels.TryGetValue(channelKey, out var channel))
            {
                channel.IsMaintenance = value;
            }

            return Task.CompletedTask;
        }

        public PingChannelReply PingChannel(string channelKey, ReleasedSession[]? releases = null)
        {
            if (!masterClientList.Channels.TryGetValue(channelKey, out var channel))
            {
                return new PingChannelReply(false, false, null);
            }

            masterClientList.LastSeen[channelKey] = clock.GetCurrentInstant();
            if (releases is { Length: > 0 })
            {
                foreach (var session in releases)
                {
                    masterClientList.Release(channelKey, session.Id, session.Registration, clock.GetCurrentInstant());
                }

                // Friends may have refreshed before the first unsubscribe arrived, even if it has since succeeded.
                masterClientList.SignOutsReported(clock.GetCurrentInstant());
            }

            return new PingChannelReply(true, channel.IsMaintenance, channel.Id);
        }

        public void RemoveChannel(string channelKey)
        {
            masterClientList.LastSeen.TryRemove(channelKey, out _);
            if (!masterClientList.Channels.TryRemove(channelKey, out var channel))
            {
                return;
            }

            logger.LogDebug(logLanguage[LogLanguageKey.CONNECTION_LOST],
                channel.Id.ToString(CultureInfo.CurrentCulture),
                channel.Name);
            ReleaseAccountsOf(channelKey);
        }

        private void ReleaseAccountsOf(string channelKey)
        {
            lock (masterClientList.AccountChanges)
            {
                if (masterClientList.ConnectedAccounts.TryRemove(channelKey, out var accounts))
                {
                    // A channel that is still up claims its players again; the others are gone.
                    var now = clock.GetCurrentInstant();
                    var until = now + ReturnWindow;
                    foreach (var subscriber in accounts.Values)
                    {
                        if (subscriber.ConnectedCharacter is { } character)
                        {
                            // A player already travelling to another channel still has that journey to finish.
                            var returning = new ExpectedCharacter(character, until, subscriber.Name,
                                SourceRegistration: subscriber.Registration);
                            masterClientList.Expected.AddOrUpdate(character.Id, returning, (_, pending) =>
                                pending.DestinationId != null && pending.Until > now ? pending : returning);
                        }
                    }
                }

                foreach (var claim in masterClientList.AccountClaims)
                {
                    if (claim.Value.ChannelKey == channelKey)
                    {
                        masterClientList.AccountClaims.TryRemove(claim);
                    }
                }
            }
        }

        [WolverineLogging(telemetryEnabled: false, successLogLevel: LogLevel.None, executionLogLevel: LogLevel.None)]
        public static PingChannelReply Handle(PingChannelRequest request, ChannelHub hub) =>
            hub.PingChannel(request.ChannelKey, request.Releases);
    }
}
