//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Networking.SessionRef;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.ClientPackets.Movement;
using NosCore.Packets.Attributes;
using NosCore.Packets.ClientPackets.Infrastructure;
using NosCore.Packets.ClientPackets.UI;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using MsgiPacket = NosCore.Packets.ServerPackets.UI.MsgiPacket;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using NosCore.Core.Observability;
using NosCore.Data.Enumerations.Audit;
using NosCore.GameObject.Services.PlayerActionLogService;

namespace NosCore.GameObject.Networking.ClientSession;

public class WorldPacketHandlingStrategy(ILogger<WorldPacketHandlingStrategy> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, ISessionRefHolder sessionRefHolder,
        IPlayerActionLogService playerActionLog, ISerializer packetSerializer)
    : IPacketHandlingStrategy
{
    public async Task HandlePacketAsync(IPacket packet, ClientSession session, bool isFromNetwork)
    {
        if (isFromNetwork)
        {
            if (await HandleInitialConnectionAsync(packet, session))
            {
                return;
            }

            if (!await ValidateKeepAliveAsync(packet, session))
            {
                return;
            }
        }

        var processedPacket = await HandleEntryPointSequenceAsync(packet, session);
        if (processedPacket == null)
        {
            return;
        }

        var packetHeader = processedPacket.Header;
        if (string.IsNullOrWhiteSpace(packetHeader) && isFromNetwork)
        {
            logger.LogWarning(logLanguage[LogLanguageKey.CORRUPT_PACKET], processedPacket);
            Refused("corrupt");
            await session.DisconnectAsync();
            return;
        }

        var handler = session.GetHandler(processedPacket.GetType());
        if (handler == null)
        {
            logger.LogWarning(logLanguage[LogLanguageKey.HANDLER_NOT_FOUND], packetHeader);
            Refused("no_handler");
            await ShowCommandHelpAsync(processedPacket, session);
            return;
        }

        var attr = session.GetPacketAttribute(processedPacket.GetType());
        if (!ValidateScope(processedPacket, session, attr))
        {
            return;
        }

        if (!ValidateAuthority(session, attr))
        {
            Refused("authority");
            return;
        }

        if (!processedPacket.IsValid)
        {
            Refused("invalid");
            await ShowCommandHelpAsync(processedPacket, session);
            return;
        }

        var started = Stopwatch.GetTimestamp();
        if (await ExecuteHandlerAsync(handler, processedPacket, session, isFromNetwork, attr))
        {
            var header = new KeyValuePair<string, object?>("packet.header", packetHeader);
            NosCoreMetrics.PacketsHandled.Add(1, header);
            NosCoreMetrics.PacketDuration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds, header);
        }
    }

    private static async Task ShowCommandHelpAsync(IPacket packet, ClientSession session)
    {
        if (packet.Header?.StartsWith('$') == true && session.HasPlayerEntity
            && CommandCatalog.HelpFor(packet.Header, session.Account.Authority) is { } help)
        {
            await session.SendPacketAsync(session.Character.GenerateSay(help, SayColorType.Yellow));
        }
    }

    private static void Refused(string reason) =>
        NosCoreMetrics.PacketsRefused.Add(1, new KeyValuePair<string, object?>("reason", reason));

    private async Task<bool> ValidateKeepAliveAsync(IPacket packet, ClientSession session)
    {
        if (packet.KeepAliveId is not { } number)
        {
            logger.LogWarning(logLanguage[LogLanguageKey.MISSING_KEEPALIVE], session.SessionId);
            Refused("keepalive");
            await session.DisconnectAsync();
            return false;
        }

        if (session.KeepAlive.LastIdentity is { } last && number != NextKeepAlive(last))
        {
            logger.LogError(logLanguage[LogLanguageKey.CORRUPTED_KEEPALIVE], session.SessionId);
            Refused("keepalive");
            await session.DisconnectAsync();
            return false;
        }

        session.KeepAlive.LastIdentity = number;
        return true;
    }

    // The client never sends 65535: once its counter reaches it, the next packet goes out as 0.
    private static ushort NextKeepAlive(ushort last) => last >= ushort.MaxValue - 1 ? (ushort)0 : (ushort)(last + 1);

    private Task<bool> HandleInitialConnectionAsync(IPacket packet, ClientSession session)
    {
        if (session.EntryPoint.Expected.HasValue || session.KeepAlive.LastIdentity != null)
        {
            return Task.FromResult(false);
        }

        session.SessionId = sessionRefHolder[session.SessionKey].SessionId;
        logger.LogDebug(logLanguage[LogLanguageKey.CLIENT_ARRIVED], session.SessionId);
        session.EntryPoint.Begin(2);
        return Task.FromResult(true);
    }

    private Task<IPacket?> HandleEntryPointSequenceAsync(IPacket packet, ClientSession session)
    {
        if (!session.EntryPoint.Expected.HasValue)
        {
            return Task.FromResult<IPacket?>(packet);
        }

        session.EntryPoint.Add(packet);
        var dacIdentification = session.GetPacketAttribute(typeof(DacPacket))?.Identification;

        if (packet.Header != dacIdentification)
        {
            if (!session.EntryPoint.IsComplete)
            {
                session.KeepAlive.LastIdentity = packet.KeepAliveId;
                return Task.FromResult<IPacket?>(null);
            }

            var entryPointPacket = new EntryPointPacket
            {
                Header = "EntryPoint",
                KeepAliveId = packet.KeepAliveId,
                Name = session.EntryPoint.Received[0].Header ?? string.Empty,
                // A launcher client sends thisisgfmode in place of the password.
                Password = session.EntryPoint.Received[1].Header,
            };

            session.EntryPoint.End();
            return Task.FromResult<IPacket?>(entryPointPacket);
        }

        session.EntryPoint.End();
        return Task.FromResult<IPacket?>(packet);
    }

    private bool ValidateScope(IPacket packet, ClientSession session, PacketHeaderAttribute? attr)
    {
        if (attr == null)
        {
            return true;
        }

        var isMfa = session.AwaitsCode && packet is GuriPacket guri && guri.Type == GuriPacketType.TextInputReply && guri.Argument == 3 && guri.VisualId == 0;
        if (session.AwaitsCode && !isMfa)
        {
            logger.LogWarning(logLanguage[LogLanguageKey.PACKET_REFUSED_BEFORE_MFA], packet.Header);
            Refused("before_mfa");
            return false;
        }

        var hasNoCharacter = session.Life.State is SessionState.SigningIn or SessionState.AwaitingCode or SessionState.ChoosingCharacter;
        if (hasNoCharacter && (attr.Scopes & Scope.OnCharacterScreen) == 0 && !isMfa)
        {
            logger.LogWarning(logLanguage[LogLanguageKey.PACKET_USED_WITHOUT_CHARACTER], packet.Header);
            Refused("without_character");
            return false;
        }

        if (!hasNoCharacter && (attr.Scopes & Scope.InGame) == 0)
        {
            logger.LogWarning(logLanguage[LogLanguageKey.PACKET_USED_WHILE_IN_GAME], packet.Header);
            Refused("in_game");
            return false;
        }

        return true;
    }

    private bool ValidateAuthority(ClientSession session, PacketHeaderAttribute? attr)
    {
        if (session.IsAuthenticated && attr is CommandPacketHeaderAttribute commandHeader &&
            commandHeader.Authority > session.Account.Authority)
        {
            return false;
        }

        return true;
    }

    // Runs under the packet lock, so two packets of one batch cannot both pass on a state the
    // first one changes.
    private async Task<bool> ValidateSenderStateAsync(IPacket packet, ClientSession session, PacketHeaderAttribute? attr)
    {
        if (attr == null || !session.HasPlayerEntity)
        {
            return true;
        }

        var character = session.Character;
        if (!character.IsAlive && !(character.IsSealed && packet is WalkPacket) && (attr.Scopes & Scope.WhileDead) == 0 && attr is not CommandPacketHeaderAttribute)
        {
            logger.LogDebug(logLanguage[LogLanguageKey.PACKET_REFUSED_WHILE_DEAD], packet.Header);
            Refused("dead");
            return false;
        }

        if (character.InExchangeOrShop && (attr.Scopes & Scope.InTrade) == 0)
        {
            logger.LogWarning(logLanguage[LogLanguageKey.PLAYER_IN_SHOP], packet.Header);
            Refused("in_shop");
            return false;
        }

        var state = SenderStateOf(character);
        foreach (var refusal in session.GetRefusals(packet.GetType()))
        {
            if ((refusal.States & state) == 0)
            {
                continue;
            }

            logger.LogDebug(logLanguage[LogLanguageKey.PACKET_REFUSED_IN_STATE], packet.Header, refusal.States & state);
            Refused("sender_state");
            if (refusal.Message is { } message)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, message));
            }

            return false;
        }

        return true;
    }

    private static SenderState SenderStateOf(PlayerComponentBundle character)
    {
        var state = SenderState.None;
        if (character.IsAlive)
        {
            state |= SenderState.Alive;
        }

        if (character.IsVehicled)
        {
            state |= SenderState.Vehicled;
        }

        if (character.UseSp)
        {
            state |= SenderState.Transformed;
        }

        return state;
    }

    private async Task<bool> ExecuteHandlerAsync(IPacketHandler handler, IPacket packet, ClientSession session, bool isFromNetwork, PacketHeaderAttribute? attr)
    {
        if (isFromNetwork)
        {
            using (await session.PacketLock.AcquireAsync())
            {
                if (session.IsClosing)
                {
                    return false;
                }

                var wasInGame = session.Life.State == SessionState.InGame;
                try
                {
                    if (!await ExecuteOnMapAsync(handler, packet, session, attr))
                    {
                        return false;
                    }
                }
                // Signing in and entering the world cannot go on without the master, a player already in it can.
                catch (MasterUnavailableException ex) when (wasInGame && session.Life.State == SessionState.InGame)
                {
                    logger.LogWarning(ex, logLanguage[LogLanguageKey.PACKET_NEEDS_THE_MASTER], packet.Header);
                    Refused("master_unavailable");
                    await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.SorryThisIsCurrentlyUnavailable));
                    return false;
                }

                // Recorded under the lock, while the character that ran the command is still the session's.
                if (attr is CommandPacketHeaderAttribute && session.HasPlayerEntity)
                {
                    playerActionLog.Record(session.Character, new PlayerAction(PlayerActionType.CommandUsed)
                    {
                        Command = packetSerializer.Serialize(packet)
                    });
                }

                return true;
            }
        }

        return await ExecuteOnMapAsync(handler, packet, session, attr);
    }

    // The packet lock is taken first and the player's map second. A packet the server dispatches
    // itself comes from code that already holds the lock.
    private async Task<bool> ExecuteOnMapAsync(IPacketHandler handler, IPacket packet, ClientSession session, PacketHeaderAttribute? attr)
    {
        var map = session.HasPlayerEntity ? session.Character.MapInstance : null;
        if (map == null || MapExecutor.IsInsideAny)
        {
            return await ExecuteAsync(handler, packet, session, attr);
        }

        var started = false;
        var executed = false;
        try
        {
            await map.Executor.RunHandlerAsync(async () =>
            {
                started = true;
                executed = await ExecuteAsync(handler, packet, session, attr);
            });
        }
        catch (ObjectDisposedException) when (!started)
        {
            return await ExecuteAsync(handler, packet, session, attr);
        }

        return executed;
    }

    private async Task<bool> ExecuteAsync(IPacketHandler handler, IPacket packet, ClientSession session, PacketHeaderAttribute? attr)
    {
        if (!await ValidateSenderStateAsync(packet, session, attr))
        {
            await CancelCastAsync(packet, session);
            return false;
        }

        await handler.ExecuteAsync(packet, session);
        return true;
    }

    // The client holds its character still until a cast is answered, also a sealed one that may walk.
    private static Task CancelCastAsync(IPacket packet, ClientSession session)
    {
        long? castId = packet switch
        {
            UseSkillPacket cast => cast.CastId,
            UseAoeSkillPacket cast => cast.CastId,
            _ => null,
        };
        return castId is { } id
            ? session.SendPacketAsync(new CancelPacket { Type = CancelPacketType.CancelCast, TargetId = id })
            : Task.CompletedTask;
    }
}
