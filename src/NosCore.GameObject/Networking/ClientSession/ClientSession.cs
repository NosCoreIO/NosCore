//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Arch.Core;
using NosCore.Core.Observability;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.PacketHandlerService;
using NosCore.Networking;
using NosCore.Networking.Encoding;
using NosCore.Packets.Attributes;
using NosCore.Data.CommandPackets;
using NosCore.Packets.Interfaces;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.Diagnostics.CodeAnalysis;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Networking.ClientSession
{
    public class ClientSession(
        ILogger<ClientSession> logger,
        IPacketHandlerRegistry packetHandlerRegistry,
        ILogLanguageLocalizer<NosCore.Networking.Resource.LogLanguageKey> networkingLogLanguage,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage,
        IPubSubHub pubSubHub,
        IEncoder encoder,
        IPacketHandlingStrategy packetHandlingStrategy,
        IEnumerable<ISessionDisconnectHandler> disconnectHandlers,
        ISessionRegistry sessionRegistry,
        IAuthHub authHub,
        PacketLimiter packetLimiter)
        : NetworkClient(logger, networkingLogLanguage, encoder), IPacketSender
    {
        private readonly ILogger<ClientSession> _logger = logger;

        private readonly TaskCompletionSource _disconnected = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private bool _isFlooding;

        public SessionPacketLock PacketLock { get; } = new();

        public SessionDeparture Departure { get; } = new();

        public SessionPlayer Player { get; } = new();

        public SessionAuth Auth { get; } = new(pubSubHub, authHub, logger, logLanguage);

        public SessionKeepAlive KeepAlive { get; } = new();

        public EntryPointSequence EntryPoint { get; } = new();

        // Completes once every disconnect step has run and the entity is gone.
        public Task Disconnected => _disconnected.Task;

        public bool HasPlayerEntity => Player.IsAlive;

        public ref PlayerComponentBundle Character => ref Player.Bundle;

        public bool TryGetCharacter(out PlayerComponentBundle character) => Player.TryGet(out character);

        // Known from the choice on, while the server still reads the character.
        public Data.WebApi.Character? ChosenCharacter { get; set; }

        public Data.WebApi.Character? PlayedCharacter => TryGetCharacter(out var player)
            ? new Data.WebApi.Character
            {
                Id = player.CharacterId,
                Name = player.Name,
                FriendRequestBlocked = player.FriendRequestBlocked || player.RejectsFriendRequests,
                WhisperBlocked = player.WhisperBlocked
            }
            : ChosenCharacter;

        public SessionLife Life { get; } = new();

        public SessionNews News { get; } = new();

        public bool AwaitsCode => Life.State == SessionState.AwaitingCode;

        public bool IsOnCharacterScreen => Life.State == SessionState.ChoosingCharacter;

        public bool IsInGame => Life.State is SessionState.ReceivingLists or SessionState.InGame;

        public bool IsClosing => Life.State is SessionState.Closing or SessionState.HandedOver;

        public bool IsHandedOver => Life.State == SessionState.HandedOver;

        [AllowNull]
        public AccountDto Account
        {
            get => Auth.Account;
            set => Auth.Account = value;
        }

        public bool HasAccount => Auth.HasAccount;

        // A session's channel is registered before its first packet is handled.
        public IChannel ConnectedChannel => Channel ?? throw new InvalidOperationException("Channel not registered");

        public IPacketHandler? GetHandler(Type packetType)
        {
            return packetHandlerRegistry.GetHandler(packetType);
        }

        public PacketHeaderAttribute? GetPacketAttribute(Type packetType)
        {
            return packetHandlerRegistry.GetPacketAttribute(packetType);
        }

        public IReadOnlyList<RefusedWhileAttribute> GetRefusals(Type packetType)
        {
            return packetHandlerRegistry.GetRefusals(packetType);
        }

        // The password was right and the second factor is still to come: the session holds nothing yet.
        public void AwaitCode(AccountDto accountDto)
        {
            Account = accountDto;
            Life.TryFire(SessionTrigger.AskForCode);
        }

        public bool InitializeAccount(AccountDto accountDto)
        {
            Account = accountDto;
            if (Channel != null && !sessionRegistry.Register(new SessionInfo
                {
                    ChannelId = Channel.Id,
                    SessionId = SessionId,
                    Sender = this,
                    AccountName = accountDto.Name,
                    Disconnect = DisconnectAsync
                }))
            {
                Account = null;
                return false;
            }

            IsAuthenticated = true;
            Life.TryFire(SessionTrigger.SignIn);
            if (Channel?.RemoteAddress is { } remoteAddress)
            {
                Auth.RegisterIp(remoteAddress);
            }

            return true;
        }

        public new Task DisconnectAsync()
        {
            RequestInProgress.Settle();
            return base.DisconnectAsync();
        }

        public new Task SendPacketAsync(IPacket? packet) => SendPacketsAsync([packet]);

        public new Task SendPacketsAsync(IEnumerable<IPacket?> packets)
        {
            var sent = packets as IReadOnlyCollection<IPacket?> ?? packets.ToList();
            RequestInProgress.Sent(this, sent);
            return News.TryHold(this, sent) ? Task.CompletedTask : base.SendPacketsAsync(sent);
        }

        public void ReportUnanswered(IPacket request)
        {
            NosCoreMetrics.PacketsUnanswered.Add(1, new KeyValuePair<string, object?>("packet.header", request.Header));
            _logger.LogInformation(logLanguage[LogLanguageKey.REQUEST_UNANSWERED], request.Header);
        }

        // The player's map and lists are on screen: they hear what was sent to them while they loaded.
        public Task ArriveAsync() => News.ReleaseAsync(this, base.SendPacketsAsync);

        public void SetPlayerEntity(Entity entity, MapWorld world)
        {
            var bundle = Player.Set(entity, world);
            HasSelectedCharacter = true;

            if (Channel != null)
            {
                sessionRegistry.UpdateCharacter(Channel.Id, bundle.CharacterId, bundle.MapInstance?.MapInstanceId ?? Guid.Empty);
            }
        }

        public void ClearPlayerEntity()
        {
            Player.Clear();
            ChosenCharacter = null;
            HasSelectedCharacter = false;
        }

        // Leaves the map through its executor, so the map's own work never sees the entity
        // half gone.
        public async Task ClearPlayerEntityAsync()
        {
            var map = HasPlayerEntity ? Character.MapInstance : null;
            if (map != null)
            {
                try
                {
                    await map.Executor.RunAsync(() =>
                    {
                        ClearPlayerEntity();
                        return Task.CompletedTask;
                    });
                    return;
                }
                catch (ObjectDisposedException)
                {
                }
            }

            ClearPlayerEntity();
        }

        public async Task HandlePacketAsync(NosPackageInfo package)
        {
            // Frames already read when the connection was closed still arrive here.
            if (_isFlooding)
            {
                return;
            }

            try
            {
                if (!packetLimiter.TryAccept(SessionKey, package.Packets.Count()))
                {
                    _isFlooding = true;
                    NosCoreMetrics.PacketsRefused.Add(1, new KeyValuePair<string, object?>("reason", "flood"));
                    _logger.LogWarning(logLanguage[LogLanguageKey.PACKET_LIMIT_REACHED], SessionId, Channel?.RemoteAddress);
                    await DisconnectAsync();
                    return;
                }

                await HandlePacketsAsync(package.Packets, true);
            }
            catch (Exception ex)
            {
                NosCoreMetrics.RecordFailure(FailureBoundary.Packet);
                _logger.LogError(ex, logLanguage[LogLanguageKey.PACKET_HANDLING_ERROR]);
                await DisconnectAsync();
            }
        }

        // A hand-over saves while the player is still connected. The socket closing later finishes the same departure.
        internal Task PrepareHandOverAsync() =>
            RunDisconnectStepsAsync(disconnectHandlers.Where(h => h.BeforeHandOver));

        private async Task RunDisconnectStepsAsync(IEnumerable<ISessionDisconnectHandler> steps)
        {
            foreach (var handler in steps.OrderBy(h => h.Order).ThenBy(h => h.GetType().FullName, StringComparer.Ordinal))
            {
                // One step that fails must not cost the ones after it, the save among them.
                try
                {
                    await handler.HandleDisconnectAsync(this);
                }
                catch (Exception ex)
                {
                    NosCoreMetrics.RecordFailure(FailureBoundary.Disconnect);
                    _logger.LogError(ex, logLanguage[LogLanguageKey.DISCONNECT_STEP_FAILED], handler.GetType().Name, SessionId);
                }
            }
        }

        public async Task OnDisconnectedAsync()
        {
            SessionPacketLock.Scope? packetLock = null;
            try
            {
                using var timeout = new CancellationTokenSource(SessionPacketLock.DisconnectTimeout);
                packetLock = await PacketLock.AcquireAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                _logger.LogWarning(logLanguage[LogLanguageKey.PACKET_IN_FLIGHT_ON_DISCONNECT], SessionId);
            }

            Life.TryFire(SessionTrigger.Close);
            try
            {
                if (!HasSelectedCharacter)
                {
                    return;
                }

                if (!await Departure.StartAsync(SessionPacketLock.DisconnectTimeout))
                {
                    _logger.LogWarning(logLanguage[LogLanguageKey.REWARD_IN_FLIGHT_ON_DISCONNECT], SessionId);
                }

                var character = Character;
                if (character.IsDisconnecting)
                {
                    return;
                }

                character.IsDisconnecting = true;

                var handOver = Departure.WaitForHandOverAsync();
                var remaining = disconnectHandlers;
                if (!handOver.IsCompleted)
                {
                    // After the packet timeout the group and the time-space must not wait on the destination.
                    await RunDisconnectStepsAsync(disconnectHandlers.Where(h => h.Order < 0 && !h.BeforeHandOver));
                    remaining = disconnectHandlers.Where(h => h.Order >= 0 || h.BeforeHandOver);
                }

                var saved = await handOver;
                await RunDisconnectStepsAsync(remaining.Where(h => !saved || !h.BeforeHandOver));
            }
            finally
            {
                // A player entity left in its world would be found later as a bundle with no
                // character behind it.
                await ClearPlayerEntityAsync();
                if (Channel != null)
                {
                    sessionRegistry.Unregister(Channel.Id);
                }
                await Auth.ReleaseAsync();

                packetLock?.Dispose();
                _disconnected.TrySetResult();
                _logger.LogInformation(logLanguage[LogLanguageKey.CLIENT_DISCONNECTED], SessionId);
            }
        }

        // The destination channel claims the account as soon as the client reaches it, so the
        // claim has to be gone before the client is told where to go.
        public Task HandOverAsync()
        {
            Life.TryFire(SessionTrigger.HandOver);
            return Auth.ReleaseAsync();
        }

        public Task HandlePacketsAsync(IEnumerable<IPacket> packetConcatenated, bool isFromNetwork = false)
        {
            return Task.WhenAll(packetConcatenated.Select(packet =>
                packetHandlingStrategy.HandlePacketAsync(packet, this, isFromNetwork)));
        }
    }
}
