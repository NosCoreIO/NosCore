//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.Observability;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Interfaces;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.BroadcastService
{
    public class SessionRegistry(ILogger<SessionRegistry> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : ISessionRegistry
    {
        private readonly ConcurrentDictionary<string, SessionInfo> _sessionsByChannelId = new();
        private readonly ConcurrentDictionary<long, string> _channelIdByCharacterId = new();
        private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<string, SessionInfo>> _sessionsByMapInstanceId = new();
        private readonly HashSet<string> _admitted = new();
        private readonly Lock _mapIndex = new();
        private bool _isStopping;

        // Enumerating the dictionary itself takes no lock; its Values property copies every entry under all of them.
        private IEnumerable<SessionInfo> AllSessions => _sessionsByChannelId.Select(pair => pair.Value);

        // Whoever has chosen a character: nobody else has a game to show news in.
        private IEnumerable<SessionInfo> Playing => AllSessions.Where(s => s.Sender is not ClientSession { HasSelectedCharacter: false });

        // An entrant is admitted before its account is claimed and registered, so it holds its place in
        // the count from admission on; otherwise entrants that overlap could all pass a nearly full check.
        public bool TryAdmit(string channelId, int limit)
        {
            lock (_mapIndex)
            {
                if (!_admitted.Contains(channelId) && _sessionsByChannelId.Count + _admitted.Count >= limit)
                {
                    return false;
                }

                _admitted.Add(channelId);
                return true;
            }
        }

        public bool Register(SessionInfo sessionInfo)
        {
            lock (_mapIndex)
            {
                _admitted.Remove(sessionInfo.ChannelId);
                if (_isStopping)
                {
                    return false;
                }

                if (_sessionsByChannelId.TryAdd(sessionInfo.ChannelId, sessionInfo))
                {
                    NosCoreMetrics.SessionsOnline.Add(1);
                }
                else
                {
                    if (_sessionsByChannelId.TryGetValue(sessionInfo.ChannelId, out var replaced))
                    {
                        Unindex(replaced);
                    }

                    _sessionsByChannelId[sessionInfo.ChannelId] = sessionInfo;
                }

                Index(sessionInfo);
                return true;
            }
        }

        // Under the same lock as Register: whoever is not in the list returned here was refused.
        public IReadOnlyCollection<SessionInfo> StopRegistering()
        {
            lock (_mapIndex)
            {
                _isStopping = true;
                return AllSessions.ToList();
            }
        }

        private void Index(SessionInfo session)
        {
            if (session.MapInstanceId is { } mapInstanceId)
            {
                _sessionsByMapInstanceId.GetOrAdd(mapInstanceId, static _ => new())[session.ChannelId] = session;
            }
        }

        private void Unindex(SessionInfo session)
        {
            if (session.MapInstanceId is not { } mapInstanceId
                || !_sessionsByMapInstanceId.TryGetValue(mapInstanceId, out var onMap))
            {
                return;
            }

            onMap.TryRemove(new KeyValuePair<string, SessionInfo>(session.ChannelId, session));
            if (onMap.IsEmpty)
            {
                _sessionsByMapInstanceId.TryRemove(new KeyValuePair<Guid, ConcurrentDictionary<string, SessionInfo>>(mapInstanceId, onMap));
            }
        }

        private IEnumerable<SessionInfo> OnMap(Guid mapInstanceId) =>
            _sessionsByMapInstanceId.TryGetValue(mapInstanceId, out var onMap)
                ? onMap.Select(pair => pair.Value).Where(s => s.MapInstanceId == mapInstanceId)
                : [];

        public void Unregister(string channelId)
        {
            SessionInfo? session;
            lock (_mapIndex)
            {
                _admitted.Remove(channelId);
                if (!_sessionsByChannelId.TryRemove(channelId, out session))
                {
                    return;
                }

                Unindex(session);
            }

            NosCoreMetrics.SessionsOnline.Add(-1);
            if (session.CharacterId is { } characterId)
            {
                // Left alone when a newer session of the character holds the entry.
                _channelIdByCharacterId.TryRemove(new KeyValuePair<long, string>(characterId, channelId));
            }
        }

        public void UpdateCharacter(string channelId, long characterId, Guid? mapInstanceId)
        {
            lock (_mapIndex)
            {
                if (_sessionsByChannelId.TryGetValue(channelId, out var session))
                {
                    if (session.CharacterId.HasValue && session.CharacterId.Value != characterId)
                    {
                        _channelIdByCharacterId.TryRemove(new KeyValuePair<long, string>(session.CharacterId.Value, channelId));
                    }

                    Unindex(session);
                    session.CharacterId = characterId;
                    session.MapInstanceId = mapInstanceId;
                    Index(session);
                    _channelIdByCharacterId[characterId] = channelId;
                }
            }
        }

        public IPacketSender? GetSenderByChannelId(string channelId)
        {
            return _sessionsByChannelId.TryGetValue(channelId, out var session) ? session.Sender : null;
        }

        public IPacketSender? GetSenderByCharacterId(long characterId)
        {
            if (_channelIdByCharacterId.TryGetValue(characterId, out var channelId))
            {
                return GetSenderByChannelId(channelId);
            }
            return null;
        }

        public ClientSession? GetSessionByCharacterId(long characterId)
        {
            if (_channelIdByCharacterId.TryGetValue(characterId, out var channelId) &&
                _sessionsByChannelId.TryGetValue(channelId, out var session))
            {
                return session.Sender as ClientSession;
            }
            return null;
        }

        public ClientSession? GetClientSessionOnMap(Guid mapInstanceId, long characterId) =>
            _channelIdByCharacterId.TryGetValue(characterId, out var channelId)
            && _sessionsByMapInstanceId.TryGetValue(mapInstanceId, out var onMap)
            && onMap.TryGetValue(channelId, out var session)
            && session.MapInstanceId == mapInstanceId
            && session.Sender is ClientSession { HasPlayerEntity: true } client
                ? client
                : null;

        public ClientSession? GetSession(Func<ClientSession, bool> predicate)
        {
            return AllSessions
                .Select(s => s.Sender as ClientSession)
                .Where(s => s?.HasSelectedCharacter == true)
                .FirstOrDefault(s => s != null && Matches(s, s, predicate));
        }

        public IEnumerable<ClientSession> GetSessions(Func<ClientSession, bool>? predicate = null)
        {
            var sessions = AllSessions
                .Select(s => s.Sender as ClientSession)
                .Where(s => s?.HasSelectedCharacter == true)
                .Cast<ClientSession>();

            return predicate == null ? sessions : sessions.Where(s => Matches(s, s, predicate));
        }

        // A player can leave between being found here and what the caller reads of them; that is no match, not an error.
        private static bool Matches<T>(ClientSession session, T subject, Func<T, bool> predicate)
        {
            try
            {
                return predicate(subject);
            }
            catch (InvalidOperationException) when (!session.HasPlayerEntity)
            {
                return false;
            }
        }

        public IEnumerable<SessionInfo> GetSessionsByMapInstance(Guid mapInstanceId)
        {
            return OnMap(mapInstanceId);
        }

        public IEnumerable<ClientSession> GetClientSessionsByMapInstance(Guid mapInstanceId)
        {
            if (!_sessionsByMapInstanceId.TryGetValue(mapInstanceId, out var onMap))
            {
                yield break;
            }

            foreach (var (_, session) in onMap)
            {
                if (session.MapInstanceId == mapInstanceId && session.Sender is ClientSession { HasPlayerEntity: true } client)
                {
                    yield return client;
                }
            }
        }

        public PlayerComponentBundle GetCharacter(Func<PlayerComponentBundle, bool> predicate)
        {
            if (TryGetCharacter(predicate, out var character))
            {
                return character;
            }
            throw new InvalidOperationException("Character not found");
        }

        public bool TryGetCharacter(Func<PlayerComponentBundle, bool> predicate, out PlayerComponentBundle character)
        {
            foreach (var (_, session) in _sessionsByChannelId)
            {
                if (session.Sender is ClientSession clientSession && clientSession.TryGetCharacter(out var found)
                    && Matches(clientSession, found, predicate))
                {
                    character = found;
                    return true;
                }
            }
            character = default;
            return false;
        }

        public IEnumerable<PlayerComponentBundle> GetCharacters(Func<PlayerComponentBundle, bool>? predicate = null)
        {
            foreach (var session in AllSessions)
            {
                if (session.Sender is ClientSession clientSession && clientSession.TryGetCharacter(out var character)
                    && (predicate == null || Matches(clientSession, character, predicate)))
                {
                    yield return character;
                }
            }
        }

        public IEnumerable<SessionInfo> GetSessionsByGroup(long groupId)
        {
            return AllSessions.Where(s => s.GroupId == groupId);
        }

        public IEnumerable<SessionInfo> GetAllSessions()
        {
            return AllSessions;
        }

        public Task BroadcastPacketAsync(IPacket packet) => BroadcastAsync(Playing, packet);

        public Task BroadcastPacketAsync(IPacket packet, string excludeChannelId) =>
            BroadcastAsync(Playing.Where(s => s.ChannelId != excludeChannelId), packet);

        private Task BroadcastAsync(IEnumerable<SessionInfo> sessions, IPacket packet) =>
            Task.WhenAll(sessions.Select(async s =>
            {
                try
                {
                    await s.Sender.SendPacketAsync(packet);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, logLanguage[LogLanguageKey.BROADCAST_FAILED], s.ChannelId);
                    NosCoreMetrics.RecordFailure(FailureBoundary.Broadcast);
                }
            }));

        public async Task DisconnectByCharacterIdAsync(long characterId)
        {
            if (_channelIdByCharacterId.TryGetValue(characterId, out var channelId) &&
                _sessionsByChannelId.TryGetValue(channelId, out var session))
            {
                await session.Disconnect();
            }
        }

        public List<Subscriber> GetConnectedAccounts()
        {
            return AllSessions.Select(s =>
            {
                var clientSession = s.Sender as ClientSession;
                return new Subscriber
                {
                    Name = s.AccountName,
                    ConnectedCharacter = clientSession?.HasSelectedCharacter == true
                        ? new Data.WebApi.Character
                        {
                            Name = clientSession.Character.Name,
                            Id = clientSession.Character.CharacterId,
                            FriendRequestBlocked = clientSession.Character.FriendRequestBlocked,
                            WhisperBlocked = clientSession.Character.WhisperBlocked
                        }
                        : null
                };
            }).ToList();
        }
    }
}
