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

        // The channel list numbers worlds in id order, so a channel keeps the id it had: the one
        // this master gave it before it restarted, else the one it brings from an earlier master.
        private long IdFor(string channelKey, long? registeredId)
        {
            lock (masterClientList.ChannelIds)
            {
                if (!masterClientList.ChannelIds.TryGetValue(channelKey, out var id))
                {
                    id = registeredId is { } kept && masterClientList.ChannelIds.Values.All(taken => taken != kept)
                        ? kept
                        : masterClientList.ConnectionCounter + 1;
                    masterClientList.ChannelIds[channelKey] = id;
                }

                masterClientList.ConnectionCounter = (int)Math.Max(masterClientList.ConnectionCounter, id);
                return id;
            }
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

        public PingChannelReply PingChannel(string channelKey)
        {
            if (!masterClientList.Channels.TryGetValue(channelKey, out var channel))
            {
                return new PingChannelReply(false, false, null);
            }

            masterClientList.LastSeen[channelKey] = clock.GetCurrentInstant();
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
            masterClientList.ConnectedAccounts.TryRemove(channelKey, out _);
            foreach (var claim in masterClientList.AccountClaims)
            {
                if (claim.Value.ChannelKey == channelKey)
                {
                    masterClientList.AccountClaims.TryRemove(claim);
                }
            }
        }

        [WolverineLogging(telemetryEnabled: false, successLogLevel: LogLevel.None, executionLogLevel: LogLevel.None)]
        public static PingChannelReply Handle(PingChannelRequest request, ChannelHub hub) =>
            hub.PingChannel(request.ChannelKey);
    }
}
