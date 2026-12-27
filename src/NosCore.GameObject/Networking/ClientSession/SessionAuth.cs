//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Core.Observability;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.Shared.I18N;
using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Networking.ClientSession
{
    // The account a session logged in with, its second-factor state and its claims on the
    // other servers.
    public sealed class SessionAuth(
        IPubSubHub pubSubHub,
        IAuthHub authHub,
        ILogger logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    {
        private AccountDto? _account;
        private long? _subscribedSessionId;
        private readonly Guid _ipRegistration = Guid.NewGuid();
        private string? _remoteAddress;
        private Task? _release;

        [AllowNull]
        public AccountDto Account
        {
            get => _account ?? throw new InvalidOperationException("Account not initialized");
            set => _account = value;
        }

        public bool HasAccount => _account != null;

        private bool HasClaim => _subscribedSessionId != null && Volatile.Read(ref _release) == null;

        public bool MfaValidated { get; set; }

        public int FailedMfaAttempts { get; set; }

        public async Task<bool> ClaimAsync(long sessionId, AccountDto account)
        {
            var claimed = await pubSubHub.SubscribeAsync(new Subscriber
            {
                Id = sessionId,
                Name = account.Name,
                Language = account.Language,
            });
            if (claimed)
            {
                _subscribedSessionId = sessionId;
            }

            return claimed;
        }

        public void RegisterIp(string remoteAddress)
        {
            _remoteAddress = remoteAddress;
            _ = authHub.RegisterSessionIpAsync(Account.Name, _ipRegistration, remoteAddress);
        }

        // A master restart can fall between the claim and the world registering this session.
        // The channel then missed it when it reclaimed its players.
        public async Task<bool> PublishCharacterAsync(Subscriber subscriber)
        {
            if (!HasClaim)
            {
                return false;
            }

            if (!await pubSubHub.SubscribeAsync(subscriber))
            {
                return await ReclaimAsync(subscriber) && HasClaim;
            }

            await ReleaseIfLeavingAsync(subscriber);
            return HasClaim;
        }

        // Claims the account again, with the address the mall checks, on a master that no longer
        // knows them. False when the account went to another session meanwhile.
        public async Task<bool> ReclaimAsync(Subscriber subscriber)
        {
            if (!HasClaim)
            {
                return true;
            }

            if (!await pubSubHub.ReclaimAsync(subscriber))
            {
                return false;
            }

            if (_remoteAddress is { } remoteAddress)
            {
                await authHub.RegisterSessionIpAsync(Account.Name, _ipRegistration, remoteAddress);
            }

            await ReleaseIfLeavingAsync(subscriber);
            return true;
        }

        // A release that ran while the master answered may have taken back less than this claimed.
        private async Task ReleaseIfLeavingAsync(Subscriber subscriber)
        {
            if (Volatile.Read(ref _release) is { } release)
            {
                await release;
                await authHub.UnregisterSessionIpAsync(Account.Name, _ipRegistration);
                await pubSubHub.UnsubscribeAsync(subscriber.Id);
            }
        }

        // Runs once; a caller arriving while it runs waits for the same release.
        public Task ReleaseAsync()
        {
            var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            return Interlocked.CompareExchange(ref _release, pending.Task, null) ?? ReleaseOnceAsync(pending);
        }

        private async Task ReleaseOnceAsync(TaskCompletionSource done)
        {
            try
            {
                if (_account is { } account)
                {
                    try { await authHub.UnregisterSessionIpAsync(account.Name, _ipRegistration); }
                    catch (Exception ex) { CountFailure(); logger.LogWarning(ex, logLanguage[LogLanguageKey.SESSION_IP_UNREGISTER_FAILED], account.Name); }
                }
                if (_subscribedSessionId is { } subscribedSessionId)
                {
                    _subscribedSessionId = null;
                    try { await pubSubHub.UnsubscribeAsync(subscribedSessionId); }
                    catch (Exception ex) { CountFailure(); logger.LogWarning(ex, logLanguage[LogLanguageKey.ACCOUNT_CLAIM_RELEASE_FAILED], subscribedSessionId); }
                }
            }
            finally
            {
                done.TrySetResult();
            }
        }

        private static void CountFailure() => NosCoreMetrics.RecordFailure(FailureBoundary.Disconnect);
    }
}
