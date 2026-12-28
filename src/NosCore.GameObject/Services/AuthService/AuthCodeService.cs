//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NodaTime;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.AuthService
{
    public class AuthCodeService(IClock clock) : IAuthCodeService, ISingletonService
    {
        public static readonly Duration AuthCodeLifetime = Duration.FromMinutes(2);

        // The client puts no timer on its channel list, so this has to outlast a player who
        // leaves the list open for a while.
        public static readonly Duration ReadyForAuthLifetime = Duration.FromMinutes(10);

        public static readonly Duration ChannelChangeLifetime = Duration.FromSeconds(15);

        private readonly ConcurrentDictionary<string, Expiring<string>> _authCodes = new();
        private readonly ConcurrentDictionary<string, Expiring<ReadyEntry>> _readyForAuth = new();
        private readonly ConcurrentDictionary<string, Expiring<ChannelChangeEntry>> _channelChanges = new();
        // Outlives the redeem, so a player still on the way from the redeem to their subscription keeps the place.
        private readonly ConcurrentDictionary<string, Expiring<long>> _channelPlaces = new();
        private readonly object _reserving = new();
        // Counted here so that the web API and every server share them. Passwords count per address as
        // well, so that guessing from elsewhere cannot lock a player out.
        private readonly GuessLimit _passwordGuesses = new(clock);
        private readonly GuessLimit _mfaGuesses = new(clock);
        private readonly Dictionary<string, long> _lastMfaSlices = new();
        // Each entry names the world session that registered it, so a channel's late release cannot wipe the IP
        // the next channel has registered since.
        private readonly ConcurrentDictionary<string, (Guid Registration, string IpAddress)> _sessionIps = new();

        public void StoreAuthCode(string authCode, string accountName)
        {
            RemoveExpired(_authCodes);
            _authCodes[authCode] = new Expiring<string>(accountName, clock.GetCurrentInstant() + AuthCodeLifetime);
        }

        public string? ConsumeAuthCode(string authCode)
        {
            return _authCodes.TryRemove(authCode, out var entry) && !IsExpired(entry.ExpiresAt) ? entry.Value : null;
        }

        // Only the login server marks an account ready, once it has accepted it for that session.
        public void MarkReadyForAuth(string accountName, long sessionId, bool mfaValidated)
        {
            RemoveExpired(_readyForAuth);
            _readyForAuth[accountName] = new Expiring<ReadyEntry>(new ReadyEntry(sessionId, mfaValidated),
                clock.GetCurrentInstant() + ReadyForAuthLifetime);
        }

        public WorldEntryGrant? ConsumeReadyForAuth(string accountName, long sessionId)
        {
            if (!_readyForAuth.TryGetValue(accountName, out var entry) || entry.Value.SessionId != sessionId)
            {
                return null;
            }

            return _readyForAuth.TryRemove(new KeyValuePair<string, Expiring<ReadyEntry>>(accountName, entry))
                && !IsExpired(entry.ExpiresAt)
                    ? new WorldEntryGrant(entry.Value.MfaValidated)
                    : null;
        }

        // The client reconnects with the session number the login server gave it, which no one else
        // knows, so only that client can pick the hand-over up.
        public bool TryReserveChannelChange(string accountName, long channelId, int sessionId, bool mfaValidated,
            IEnumerable<string> connectedAccounts, int limit, Guid reservationId)
        {
            if (reservationId == Guid.Empty)
            {
                return false;
            }

            lock (_reserving)
            {
                RemoveExpired(_channelChanges);
                RemoveExpired(_channelPlaces);
                var occupants = _channelPlaces.Where(p => p.Value.Value == channelId).Select(p => p.Key)
                    .Union(connectedAccounts)
                    .Count(name => name != accountName);
                if (occupants >= limit)
                {
                    return false;
                }

                var expiresAt = clock.GetCurrentInstant() + ChannelChangeLifetime;
                _channelPlaces[accountName] = new Expiring<long>(channelId, expiresAt);
                _channelChanges[accountName] = new Expiring<ChannelChangeEntry>(
                    new ChannelChangeEntry(channelId, sessionId, mfaValidated, reservationId), expiresAt);
                return true;
            }
        }

        public bool TryCancelChannelChange(string accountName, Guid reservationId)
        {
            lock (_reserving)
            {
                // A retry has its own reservation. If the destination already took this one,
                // the player still needs the place until the destination reports them online.
                if (!_channelChanges.TryGetValue(accountName, out var entry) || entry.Value.ReservationId != reservationId
                    || !_channelChanges.TryRemove(new KeyValuePair<string, Expiring<ChannelChangeEntry>>(accountName, entry)))
                {
                    return false;
                }

                _channelPlaces.TryRemove(accountName, out _);
                return true;
            }
        }

        public WorldEntryGrant? ConsumeChannelChange(string accountName, long channelId, int sessionId)
        {
            if (!_channelChanges.TryGetValue(accountName, out var entry) || entry.Value.ChannelId != channelId
                || entry.Value.SessionId != sessionId)
            {
                return null;
            }

            return _channelChanges.TryRemove(new KeyValuePair<string, Expiring<ChannelChangeEntry>>(accountName, entry))
                && !IsExpired(entry.ExpiresAt)
                    ? new WorldEntryGrant(entry.Value.MfaValidated)
                    : null;
        }

        public bool TryPasswordGuess(string accountName, string address) => _passwordGuesses.TryGuess(GuessKey(accountName, address));

        public void ClearPasswordGuesses(string accountName, string address) => _passwordGuesses.Clear(GuessKey(accountName, address));

        private static string GuessKey(string accountName, string address) => $"{accountName}@{address}";

        // A code is taken once: a time slice no later than the last one used is refused.
        public bool RedeemMfaCode(string accountName, long? timeSlice)
        {
            lock (_lastMfaSlices)
            {
                var fresh = timeSlice is { } slice
                    && (!_lastMfaSlices.TryGetValue(accountName, out var last) || slice > last);
                if (!_mfaGuesses.Answer(accountName, fresh))
                {
                    return false;
                }

                _lastMfaSlices[accountName] = timeSlice ?? 0;
                return true;
            }
        }

        public void RegisterSessionIp(string accountName, Guid registration, string ipAddress)
        {
            _sessionIps[accountName] = (registration, ipAddress);
        }

        public void UnregisterSessionIp(string accountName, Guid registration)
        {
            if (_sessionIps.TryGetValue(accountName, out var entry) && entry.Registration == registration)
            {
                _sessionIps.TryRemove(new KeyValuePair<string, (Guid, string)>(accountName, entry));
            }
        }

        public string? GetSessionIp(string accountName)
        {
            return _sessionIps.TryGetValue(accountName, out var entry) ? entry.IpAddress : null;
        }

        private bool IsExpired(Instant expiresAt) => clock.GetCurrentInstant() >= expiresAt;

        private void RemoveExpired<T>(ConcurrentDictionary<string, Expiring<T>> entries)
        {
            foreach (var entry in entries)
            {
                if (IsExpired(entry.Value.ExpiresAt))
                {
                    entries.TryRemove(entry);
                }
            }
        }

        private sealed record Expiring<T>(T Value, Instant ExpiresAt);

        private sealed record ReadyEntry(long SessionId, bool MfaValidated);

        private sealed record ChannelChangeEntry(long ChannelId, int SessionId, bool MfaValidated, Guid ReservationId);
    }
}
