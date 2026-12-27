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
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.AuthService
{
    public class AuthCodeService(IClock clock) : IAuthCodeService, ISingletonService
    {
        public static readonly Duration AuthCodeLifetime = Duration.FromMinutes(2);

        // The client puts no timer on its channel list, so this has to outlast a player who
        // leaves the list open for a while.
        public static readonly Duration ReadyForAuthLifetime = Duration.FromMinutes(10);

        public static readonly Duration ChannelChangeLifetime = Duration.FromSeconds(15);
        // A slow save can outlast the reconnect window. A lost cancellation must still give the place back.
        private static readonly Duration PreparationLimit = Duration.FromMinutes(2);

        private readonly ConcurrentDictionary<string, Expiring<string>> _authCodes = new();
        private readonly ConcurrentDictionary<string, Expiring<ReadyEntry>> _readyForAuth = new();
        private readonly Dictionary<string, ChannelChangeEntry> _channelChanges = new();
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
            IEnumerable<string> connectedAccounts, int limit, Func<bool>? stillPreparing = null)
        {
            lock (_reserving)
            {
                foreach (var (account, change) in _channelChanges)
                {
                    if (IsExpired(change))
                    {
                        _channelChanges.Remove(account);
                    }
                }

                var occupants = _channelChanges.Where(p => p.Value.ChannelId == channelId).Select(p => p.Key)
                    .Union(connectedAccounts)
                    .Count(name => name != accountName);
                if (occupants >= limit)
                {
                    return false;
                }

                var now = clock.GetCurrentInstant();
                _channelChanges[accountName] = new ChannelChangeEntry(channelId, sessionId, mfaValidated,
                    now + ChannelChangeLifetime, now + PreparationLimit, stillPreparing);
                return true;
            }
        }

        private bool IsExpired(ChannelChangeEntry entry) => IsExpired(entry.ExpiresAt)
            && (IsExpired(entry.PrepareUntil) || entry.StillPreparing?.Invoke() != true);

        // A reservation whose reply never reached the old channel must not turn a logout into a move.
        public bool ConfirmChannelChange(string accountName, long channelId, int sessionId)
        {
            lock (_reserving)
            {
                if (!_channelChanges.TryGetValue(accountName, out var entry) || entry.ChannelId != channelId
                    || entry.SessionId != sessionId || entry.StillPreparing?.Invoke() != true || IsExpired(entry.PrepareUntil))
                {
                    return false;
                }

                // The old channel still has to commit and release the account. If it drops instead,
                // the client can only arrive within the ordinary reconnect window.
                var now = clock.GetCurrentInstant();
                _channelChanges[accountName] = entry with
                {
                    ReleaseSignal = entry.ReleaseSignal ?? new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously),
                    ExpiresAt = now + ChannelChangeLifetime, PrepareUntil = now + PreparationLimit
                };
                return true;
            }
        }

        // A lost confirmation reply can roll back the save. Only the old channel knows whether it committed.
        public bool ReleaseChannelChange(string accountName, long sessionId, bool handOver)
        {
            lock (_reserving)
            {
                if (!_channelChanges.TryGetValue(accountName, out var entry) || entry.SessionId != sessionId
                    || entry.StillPreparing?.Invoke() != true)
                {
                    return false;
                }

                entry.ReleaseSignal?.TrySetResult();
                if (!handOver || entry.ReleaseSignal == null || IsExpired(entry))
                {
                    _channelChanges.Remove(accountName);
                    return false;
                }

                _channelChanges[accountName] = entry with { StillPreparing = null, ExpiresAt = clock.GetCurrentInstant() + ChannelChangeLifetime };
                return true;
            }
        }

        public void CancelChannelChange(string accountName, int sessionId)
        {
            lock (_reserving)
            {
                if (_channelChanges.TryGetValue(accountName, out var entry) && entry.SessionId == sessionId)
                {
                    entry.ReleaseSignal?.TrySetResult();
                    _channelChanges.Remove(accountName);
                }
            }
        }

        public async Task<WorldEntryGrant?> ConsumeChannelChangeAsync(string accountName, long channelId, int sessionId)
        {
            TaskCompletionSource release;
            lock (_reserving)
            {
                if (!_channelChanges.TryGetValue(accountName, out var entry) || entry.ChannelId != channelId
                    || entry.SessionId != sessionId)
                {
                    return null;
                }

                if (entry.StillPreparing == null)
                {
                    return Redeem(accountName, entry);
                }

                if (entry.ReleaseSignal == null || IsExpired(entry.PrepareUntil))
                {
                    return null;
                }

                if (!entry.StillPreparing())
                {
                    return Redeem(accountName, entry);
                }

                release = entry.ReleaseSignal;
            }

            // A timed-out unsubscribe can reach the master just after the client.
            // Wait outside the lock and only accept the same confirmed reservation.
            await Task.WhenAny(release.Task, Task.Delay(TimeSpan.FromSeconds(2)));

            lock (_reserving)
            {
                return _channelChanges.TryGetValue(accountName, out var entry) && entry.ReleaseSignal == release
                    && entry.StillPreparing?.Invoke() != true ? Redeem(accountName, entry) : null;
            }
        }

        private WorldEntryGrant? Redeem(string accountName, ChannelChangeEntry entry)
        {
            if (entry.Redeemed || IsExpired(entry.ExpiresAt))
            {
                return null;
            }

            // Keep the place until the destination subscribes.
            _channelChanges[accountName] = entry with { StillPreparing = null, Redeemed = true };
            return new WorldEntryGrant(entry.MfaValidated);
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

        private sealed record ChannelChangeEntry(long ChannelId, int SessionId, bool MfaValidated, Instant ExpiresAt,
            Instant PrepareUntil, Func<bool>? StillPreparing, TaskCompletionSource? ReleaseSignal = null, bool Redeemed = false);
    }
}
