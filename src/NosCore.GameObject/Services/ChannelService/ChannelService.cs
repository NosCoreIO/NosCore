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
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ChannelService
{
    public class ChannelService(IAuthHub authHttpClient, IChannelHub channelHttpClient, ISaveService saveService,
            IOptions<WorldConfiguration> worldConfiguration, Channel channel, ILogger<ChannelService> logger,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage)
        : IChannelService
    {
        public async Task MoveChannelAsync(ClientSession clientSession, int channelNumber)
        {
            var worlds = (await channelHttpClient.GetCommunicationChannels())
                .Where(c => c.Type == ServerType.WorldServer && c.ServerId == worldConfiguration.Value.ServerId).ToList();
            if (worlds.FirstOrDefault(c => worlds.NumberOf(c) == channelNumber) is not { } server)
            {
                return;
            }

            await MoveAsync(clientSession, server, ItModeType.ShipToAct4);
        }

        public async Task<ChannelInfo?> GetChannelHostingAsync(bool act4Map)
        {
            if (act4Map == worldConfiguration.Value.Act4Channel)
            {
                return null;
            }

            var worlds = (await channelHttpClient.GetCommunicationChannels())
                .Where(c => c.Type == ServerType.WorldServer && !c.IsMaintenance && c.ServerId == worldConfiguration.Value.ServerId);
            return act4Map
                ? worlds.FirstOrDefault(c => c.IsAct4)
                : worlds.Where(c => !c.IsAct4).OrderBy(c => c.Id).FirstOrDefault();
        }

        public async Task<bool> TryMoveToHostAsync(ClientSession clientSession, MapInstance map, short mapX, short mapY)
        {
            if (!map.Kind.IsOpenWorld
                || (await GetChannelHostingAsync(map.IsAct4) ?? await ThisChannelWhenLeavingAct4Async(clientSession, map))
                    is not { } host)
            {
                return false;
            }

            return await MoveToMapAsync(clientSession, host, map.IsAct4 ? ItModeType.ToAct4 : ItModeType.ToPortAlveus,
                map.Map.MapId, mapX, mapY);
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
            MoveAsync(clientSession, server, mode, (mapId, mapX, mapY));

        // The destination loads the player from the database, so without a stored save the player
        // would arrive as they were before and stays on this channel instead.
        private async Task<bool> MoveAsync(ClientSession clientSession, ChannelInfo server, ItModeType mode,
            (short MapId, short MapX, short MapY)? destination = null)
        {
            if (await HoldPacketsAsync(clientSession) is not { } packets)
            {
                return false;
            }

            using (packets)
            {
                // A move or a disconnect that held the lock first has already taken the session away.
                if (clientSession.IsClosing)
                {
                    return true;
                }

                // A reward being paid out right now belongs in the save the destination loads.
                var moved = false;
                try
                {
                    moved = await MapExecutor.StepAwayAsync(() => clientSession.Departure.StartAsync(SessionPacketLock.DisconnectTimeout))
                        && await SaveAndHandOverAsync(clientSession, server, mode, destination);
                    return moved;
                }
                finally
                {
                    if (!moved)
                    {
                        clientSession.Departure.Stay();
                    }
                }
            }
        }

        private async Task<bool> SaveAndHandOverAsync(ClientSession clientSession, ChannelInfo server, ItModeType mode,
            (short MapId, short MapX, short MapY)? destination)
        {
            // Taken before anything is committed: the destination only meets the player once this
            // channel has let them go.
            if (!await authHttpClient.ReserveChannelChangeAsync(clientSession.Account.Name, server.Id,
                    clientSession.SessionId, clientSession.Auth.MfaValidated, clientSession.Account.Authority >= AuthorityType.Moderator))
            {
                return false;
            }

            var character = clientSession.Character;
            var previous = (character.MapId, character.MapX, character.MapY);
            // Written only once the packets are held, so none of the player's sees it before the save.
            if (destination is { } to)
            {
                character.MapId = to.MapId;
                character.MapX = to.MapX;
                character.MapY = to.MapY;
            }

            if (!await saveService.SaveAsync(clientSession))
            {
                if (destination is { } written)
                {
                    Restore(character, written, previous);
                }

                await authHttpClient.CancelChannelChangeAsync(clientSession.Account.Name);
                return false;
            }

            try
            {
                await clientSession.HandOverAsync();
                await clientSession.SendPacketAsync(new MzPacket(server.DisplayHost ?? server.Host)
                {
                    Port = server.DisplayPort ?? server.Port,
                    CharacterSlot = clientSession.Character.Slot
                });

                await clientSession.SendPacketAsync(new ItPacket
                {
                    Mode = mode
                });
            }
            finally
            {
                await clientSession.DisconnectAsync();
            }

            return true;
        }

        // A field another path has written since holds the newer value, and is kept.
        private static void Restore(PlayerComponentBundle character, (short MapId, short MapX, short MapY) written,
            (short MapId, short MapX, short MapY) previous)
        {
            if (character.MapId == written.MapId)
            {
                character.MapId = previous.MapId;
            }

            if (character.MapX == written.MapX)
            {
                character.MapX = previous.MapX;
            }

            if (character.MapY == written.MapY)
            {
                character.MapY = previous.MapY;
            }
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
