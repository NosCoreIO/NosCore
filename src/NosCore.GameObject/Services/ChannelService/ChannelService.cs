//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NosCore.Core;
using NosCore.Core.Configuration;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.SaveService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Login;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ChannelService
{
    public class ChannelService(IAuthHub authHttpClient, IChannelHub channelHttpClient, ISaveService saveService,
            IOptions<WorldConfiguration> worldConfiguration, Channel channel, IMapInstanceRegistry maps, ILogger<ChannelService> logger,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage)
        : IChannelService
    {
        public async Task<bool> MoveChannelAsync(ClientSession clientSession, int channelNumber)
        {
            var worlds = (await channelHttpClient.GetCommunicationChannels())
                .Where(c => c.Type == ServerType.WorldServer && c.ServerId == worldConfiguration.Value.ServerId).ToList();
            if (worlds.FirstOrDefault(c => worlds.NumberOf(c) == channelNumber) is not { } server)
            {
                return false;
            }

            // The command keeps the saved map. An ordinary channel would send the player straight back.
            if (!server.IsAct4 && worlds.Any(c => c.IsAct4 && !c.IsMaintenance)
                && clientSession.TryGetCharacter(out var player) && maps.GetBaseMapById(player.MapId) is { IsAct4: true })
            {
                await clientSession.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.OnlyGlacernon1));
                return true;
            }

            if (!await MoveAsync(clientSession, [server], ItModeType.ShipToAct4) && !clientSession.IsClosing)
            {
                await clientSession.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.SorryThisIsCurrentlyUnavailable));
            }

            return true;
        }

        public async Task<ChannelInfo?> GetAct4ChannelAsync() => (await ChannelsHostingAsync(true)).FirstOrDefault();

        // Empty when this channel hosts such maps itself, and when the other kind of channel is not running.
        private async Task<IReadOnlyList<ChannelInfo>> ChannelsHostingAsync(bool act4Map) =>
            act4Map == worldConfiguration.Value.Act4Channel
                ? []
                : (await channelHttpClient.GetCommunicationChannels())
                    .Where(c => c.Type == ServerType.WorldServer && !c.IsMaintenance && c.ServerId == worldConfiguration.Value.ServerId
                        && c.IsAct4 == act4Map)
                    .OrderBy(c => c.Id)
                    .ToList();

        public async Task<bool> TryMoveToHostAsync(ClientSession clientSession, MapInstance map, short mapX, short mapY)
        {
            if (!map.Kind.IsOpenWorld)
            {
                return false;
            }

            var hosts = await ChannelsHostingAsync(map.IsAct4);
            if (hosts.Count == 0 && await ThisChannelWhenLeavingAct4Async(clientSession, map) is { } here)
            {
                hosts = [here];
            }

            return hosts.Count > 0 && await MoveAsync(clientSession, hosts, map.IsAct4 ? ItModeType.ToAct4 : ItModeType.ToPortAlveus,
                new HomeCell(map.Map.MapId, mapX, mapY));
        }

        // The client drops its Act 4 mode, faction bar and enemy marks included, only when it enters a
        // world, so leaving Glacernon reconnects the player even to the channel they are on.
        private async Task<ChannelInfo?> ThisChannelWhenLeavingAct4Async(ClientSession clientSession, MapInstance map)
        {
            if (map.IsAct4 || clientSession.Character.MapInstance is not { IsAct4: true })
            {
                return null;
            }

            return (await channelHttpClient.GetCommunicationChannels())
                .FirstOrDefault(c => c.Host == channel.Host && c.Port == channel.Port);
        }

        public Task<bool> MoveToMapAsync(ClientSession clientSession, ChannelInfo server, ItModeType mode,
            short mapId, short mapX, short mapY) =>
            MoveAsync(clientSession, [server], mode, new HomeCell(mapId, mapX, mapY));

        // The destination loads the player from the database, so without a stored save the player
        // would arrive as they were before and stays on this channel instead.
        private async Task<bool> MoveAsync(ClientSession clientSession, IReadOnlyList<ChannelInfo> servers, ItModeType mode,
            HomeCell? destination = null)
        {
            if (await HoldPacketsAsync(clientSession) is not { } packets)
            {
                return false;
            }

            using (packets)
            {
                // Only a completed move counts as landing for the ship that charged the fare.
                if (clientSession.IsClosing)
                {
                    return clientSession.IsHandedOver;
                }

                // A reward being paid out right now belongs in the save the destination loads.
                var moved = false;
                try
                {
                    moved = await MapExecutor.StepAwayAsync(() => clientSession.Departure.StartAsync(SessionPacketLock.DisconnectTimeout))
                        && await SaveAndHandOverAsync(clientSession, servers, mode, destination);
                    return moved;
                }
                finally
                {
                    if (!moved && !clientSession.IsClosing)
                    {
                        clientSession.Departure.Stay();
                    }
                }
            }
        }

        private async Task<bool> SaveAndHandOverAsync(ClientSession clientSession, IReadOnlyList<ChannelInfo> servers, ItModeType mode,
            HomeCell? destination)
        {
            // Taken before anything is committed: the destination only meets the player once this
            // channel has let them go.
            if (await ReserveAsync(clientSession, servers, mode) is not { } server)
            {
                return false;
            }

            var handOver = clientSession.Departure.BeginHandOver();
            var saved = false;
            try
            {
                if (handOver == null || clientSession.IsClosing)
                {
                    return false;
                }

                await MapExecutor.StepAwayAsync(clientSession.PrepareHandOverAsync);
                if (clientSession.IsClosing)
                {
                    return false;
                }

                clientSession.Character.HeadedTo = destination;
                try
                {
                    saved = await MapExecutor.StepAwayAsync(() => saveService.SaveForChannelChangeAsync(clientSession,
                        () => authHttpClient.ConfirmChannelChangeAsync(clientSession.Account.Name, server.Id, clientSession.SessionId)));
                }
                finally
                {
                    if (!saved && clientSession.HasPlayerEntity)
                    {
                        clientSession.Character.HeadedTo = null;
                    }
                }

                if (!saved)
                {
                    return false;
                }

                await clientSession.HandOverAsync();
                if (clientSession.Auth.ChannelChangeRefused)
                {
                    // The save committed. End this session without sending the client to a channel that cannot admit it.
                    logger.LogWarning(logLanguage[LogLanguageKey.ACCOUNT_CLAIM_RELEASE_FAILED], clientSession.SessionId);
                    return true;
                }

                await clientSession.SendPacketAsync(new MzPacket(server.DisplayHost ?? server.Host)
                {
                    Port = server.DisplayPort ?? server.Port,
                    CharacterSlot = clientSession.Character.Slot
                });

                await clientSession.SendPacketAsync(new ItPacket
                {
                    Mode = mode
                });
                return true;
            }
            finally
            {
                // The socket close can tear the character down as soon as it knows the outcome.
                handOver?.SetResult(saved);
                if (saved)
                {
                    await clientSession.DisconnectAsync();
                }
                else
                {
                    await authHttpClient.CancelChannelChangeAsync(clientSession.Account.Name, clientSession.SessionId);
                }
            }
        }

        private async Task<ChannelInfo?> ReserveAsync(ClientSession clientSession, IReadOnlyList<ChannelInfo> servers, ItModeType mode)
        {
            async Task<ChannelInfo?> OnAsync(bool ignoreLimit)
            {
                try
                {
                    var reserved = await authHttpClient.ReserveChannelChangeAsync(clientSession.Account.Name, servers.Select(c => c.Id).ToList(),
                        clientSession.SessionId, clientSession.Auth.MfaValidated, ignoreLimit);
                    return servers.FirstOrDefault(c => c.Id == reserved);
                }
                catch (MasterUnavailableException)
                {
                    // The master may already have set the place aside when its answer was lost.
                    await authHttpClient.CancelChannelChangeAsync(clientSession.Account.Name, clientSession.SessionId);
                    throw;
                }
            }

            var server = await OnAsync(clientSession.Account.Authority >= AuthorityType.Moderator);
            // Kept on the Act 4 channel, somebody back from Glacernon would have the ordinary maps there to themselves.
            return server == null && mode == ItModeType.ToPortAlveus ? await OnAsync(true) : server;
        }

        // Nothing written after the hand-over is saved, so a packet of the player's must not run
        // between the save and it. Map work must not wait on the packet lock, and a handler holding
        // it may be waiting on the work that moves the player, so the wait is bounded as on a
        // disconnect; null when it runs out, and the player then stays.
        private ValueTask<SessionPacketLock.Scope?> HoldPacketsAsync(ClientSession clientSession)
        {
            if (clientSession.PacketLock.IsHeld || MapExecutor.IsInsideAny)
            {
                return ValueTask.FromResult<SessionPacketLock.Scope?>(default(SessionPacketLock.Scope));
            }

            // Taken here rather than in the awaiting method, so the hold is recorded in the mover's flow.
            var timeout = new CancellationTokenSource(SessionPacketLock.DisconnectTimeout);
            return WaitForPacketsAsync(clientSession, clientSession.PacketLock.AcquireAsync(timeout.Token), timeout);
        }

        private async ValueTask<SessionPacketLock.Scope?> WaitForPacketsAsync(ClientSession clientSession,
            ValueTask<SessionPacketLock.Scope> acquiring, CancellationTokenSource timeout)
        {
            using (timeout)
            {
                try
                {
                    return await acquiring;
                }
                catch (OperationCanceledException)
                {
                    logger.LogWarning(logLanguage[LogLanguageKey.PACKET_IN_FLIGHT_ON_CHANNEL_CHANGE], clientSession.SessionId);
                    return null;
                }
            }
        }
    }
}
