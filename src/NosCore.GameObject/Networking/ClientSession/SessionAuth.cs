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
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Services.MapInstanceGenerationService;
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
        // Departure stops new claims. The release starts once the claims a handover
        // must wait for have finished. Only a regular logout can race their cleanup.
        private Task? _departure;
        private Task? _release;
        private readonly Lock _claimLock = new();
        private Task _claims = Task.CompletedTask;

        [AllowNull]
        public AccountDto Account
        {
            get => _account ?? throw new InvalidOperationException("Account not initialized");
            set => _account = value;
        }

        public bool HasAccount => _account != null;

        internal bool ChannelChangeRefused { get; private set; }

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

        // Claims the account again, with the address the mall checks, on a master that no longer
        // knows them. False when the account went to another session meanwhile.
        public async Task<bool> ReclaimAsync(Subscriber subscriber)
        {
            if (_subscribedSessionId == null || Volatile.Read(ref _release) != null)
            {
                return true;
            }

            var settled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_claimLock)
            {
                if (_departure != null)
                {
                    return true;
                }

                _claims = _claims.IsCompleted ? settled.Task : Task.WhenAll(_claims, settled.Task);
            }

            try
            {
                return await ReclaimFromMasterAsync(subscriber);
            }
            finally
            {
                settled.TrySetResult();
            }
        }

        private async Task<bool> ReclaimFromMasterAsync(Subscriber subscriber)
        {
            if (!await pubSubHub.ReclaimAsync(subscriber))
            {
                return false;
            }

            if (_remoteAddress is { } remoteAddress)
            {
                await authHub.RegisterSessionIpAsync(Account.Name, _ipRegistration, remoteAddress);
            }

            // A release that ran while the master answered may have taken back less than this claimed.
            if (Volatile.Read(ref _release) is { } release)
            {
                await release;
                await authHub.UnregisterSessionIpAsync(Account.Name, _ipRegistration);
                await pubSubHub.UnsubscribeAsync(subscriber.Id);
            }

            return true;
        }

        // Runs once; a caller arriving while it runs waits for the same release.
        public Task ReleaseAsync(bool handOver = false)
        {
            TaskCompletionSource pending;
            lock (_claimLock)
            {
                if (_departure != null)
                {
                    return _departure;
                }

                pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _departure = pending.Task;
            }

            return ReleaseOnceAsync(pending, handOver);
        }

        private async Task ReleaseOnceAsync(TaskCompletionSource done, bool handOver)
        {
            try
            {
                // The client tries the destination only once. A late reclaim must not put
                // the old channel back in charge after we have sent the redirect.
                if (handOver)
                {
                    await MapExecutor.StepAwayAsync(() => _claims);
                }

                Volatile.Write(ref _release, done.Task);

                if (_account is { } account)
                {
                    try { await authHub.UnregisterSessionIpAsync(account.Name, _ipRegistration); }
                    catch (Exception ex) { CountFailure(); logger.LogWarning(ex, logLanguage[LogLanguageKey.SESSION_IP_UNREGISTER_FAILED], account.Name); }
                }
                if (_subscribedSessionId is { } subscribedSessionId)
                {
                    _subscribedSessionId = null;
                    try
                    {
                        var released = await pubSubHub.UnsubscribeAsync(subscribedSessionId, handOver ? Account.Name : null);
                        ChannelChangeRefused = handOver && !released;
                    }
                    catch (Exception ex)
                    {
                        // A timeout can mean the release reached the master but its reply never came back.
                        ChannelChangeRefused = handOver && ex is not MasterUnavailableException { InnerException: TimeoutException };
                        CountFailure();
                        logger.LogWarning(ex, logLanguage[LogLanguageKey.ACCOUNT_CLAIM_RELEASE_FAILED], subscribedSessionId);
                    }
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
