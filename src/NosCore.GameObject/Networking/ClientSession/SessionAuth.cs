//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Core.Observability;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication;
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
        ILogLanguageLocalizer<LogLanguageKey> logLanguage, IClock clock)
    {
        private AccountDto? _account;
        private long? _subscribedSessionId;
        internal Guid Registration { get; } = Guid.NewGuid();
        private string? _remoteAddress;
        private Task? _release;
        private volatile bool _characterMayBeVisible;
        private Func<Task>? _pendingDeparture;
        private int _reclaims;

        [AllowNull]
        public AccountDto Account
        {
            get => _account ?? throw new InvalidOperationException("Account not initialized");
            set => _account = value;
        }

        public bool HasAccount => _account != null;

        internal bool HasClaim => _subscribedSessionId != null && Volatile.Read(ref _release) == null;

        public bool MfaValidated { get; set; }

        public int FailedMfaAttempts { get; set; }

        public async Task<bool> ClaimAsync(long sessionId, AccountDto account)
        {
            var claimed = await pubSubHub.SubscribeAsync(new Subscriber
            {
                Id = sessionId,
                Registration = Registration,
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
            _ = authHub.RegisterSessionIpAsync(Account.Name, Registration, remoteAddress);
        }

        // A master restart can fall between the claim and the world registering this session.
        // The channel then missed it when it reclaimed its players.
        public async Task<bool> PublishCharacterAsync(Subscriber subscriber, IChannelHub channelHub, TimeProvider time)
        {
            if (!HasClaim)
            {
                return false;
            }

            bool published;
            try
            {
                published = await SendSubscriptionAsync(subscriber, reclaim: false);
            }
            catch (MasterUnavailableException ex) when (ex.InnerException == null)
            {
                // A missed heartbeat stopped the request locally. A timeout after sending it still propagates.
                published = false;
            }

            if (!published && !await ReclaimAfterBindingAsync(subscriber, channelHub, time))
            {
                return false;
            }

            // Once the return window closes, even an ordinary subscription can create the missing claim.
            await FinishClaimAsync(subscriber, restoreAddress: true);
            return true;
        }

        private async Task<bool> ReclaimAfterBindingAsync(Subscriber subscriber, IChannelHub channelHub, TimeProvider time)
        {
            // The new master may answer while the channel still waits on the old heartbeat.
            // Allow that call to time out, a retry and one ping to observe the new binding.
            var rebindWait = MasterBus.Timeout + ChannelHubExtensions.LongestRetryDelay + ChannelHubExtensions.PingInterval;
            var started = time.GetTimestamp();
            while (HasClaim)
            {
                if (await channelHub.IsRegisteredAsync())
                {
                    return HasClaim && await SendSubscriptionAsync(subscriber, reclaim: true);
                }

                if (time.GetElapsedTime(started) >= rebindWait)
                {
                    break;
                }

                await Task.Delay(ChannelHubExtensions.PingInterval, time);
            }

            return false;
        }

        // Claims the account again, with the address the mall checks, on a master that no longer
        // knows them. False when the account went to another session meanwhile.
        public async Task<bool> ReclaimAsync(Subscriber subscriber)
        {
            Interlocked.Increment(ref _reclaims);
            try
            {
                if (!HasClaim)
                {
                    return true;
                }

                if (!await SendSubscriptionAsync(subscriber, reclaim: true))
                {
                    return false;
                }

                await FinishClaimAsync(subscriber, restoreAddress: true, binding: true);
                return true;
            }
            finally
            {
                if (Interlocked.Decrement(ref _reclaims) == 0)
                {
                    await ReportPendingDepartureAsync();
                }
            }
        }

        private async Task<bool> SendSubscriptionAsync(Subscriber subscriber, bool reclaim)
        {
            subscriber.Registration = Registration;
            try
            {
                return reclaim
                    ? await pubSubHub.ReclaimAsync(subscriber)
                    : await pubSubHub.SubscribeAsync(subscriber);
            }
            catch (MasterUnavailableException ex) when (ex.InnerException is TimeoutException)
            {
                // A lost reply can still leave the character in the master's catch-up list.
                await FinishClaimAsync(subscriber, restoreAddress: false);
                throw;
            }
        }

        private async Task FinishClaimAsync(Subscriber subscriber, bool restoreAddress, bool binding = false)
        {
            var completed = false;
            try
            {
                if (restoreAddress && HasClaim && _remoteAddress is { } remoteAddress)
                {
                    await authHub.RegisterSessionIpAsync(Account.Name, Registration, remoteAddress);
                }

                completed = true;
            }
            finally
            {
                if (subscriber.ConnectedCharacter != null)
                {
                    _characterMayBeVisible = true;
                }

                await ReleaseIfLeavingAsync(subscriber, binding && completed);
            }
        }

        // A channel-wide reclaim already in flight can publish the same choice again after the first unsubscribe.
        internal async Task AbandonSelectionAsync(Func<Task> reportDeparture)
        {
            // A catch-up must no longer see the player online when friends hear of the departure.
            await ReleaseAsync();
            Interlocked.Exchange(ref _pendingDeparture, reportDeparture);
            if (Volatile.Read(ref _reclaims) == 0)
            {
                await ReportPendingDepartureAsync();
            }
        }

        private Task ReportPendingDepartureAsync() =>
            _characterMayBeVisible && Interlocked.Exchange(ref _pendingDeparture, null) is { } report
                ? report()
                : Task.CompletedTask;

        // A release that ran while the master answered may have taken back less than this claimed.
        private async Task ReleaseIfLeavingAsync(Subscriber subscriber, bool retryBinding)
        {
            if (Volatile.Read(ref _release) is { } release)
            {
                await release;
                await UnregisterAddressAsync();
                await UnsubscribeAsync(subscriber.Id, retryBinding);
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
                await UnregisterAddressAsync();
                if (_subscribedSessionId is { } id)
                {
                    _subscribedSessionId = null;
                    await UnsubscribeAsync(id, retryBinding: false);
                }
            }
            finally
            {
                done.TrySetResult();
            }
        }

        private async Task UnregisterAddressAsync()
        {
            if (_account is { } account)
            {
                try { await authHub.UnregisterSessionIpAsync(account.Name, Registration); }
                catch (Exception ex)
                {
                    CountFailure();
                    logger.LogWarning(ex, logLanguage[LogLanguageKey.SESSION_IP_UNREGISTER_FAILED], account.Name);
                    await ReportReleaseAsync(account.Name, null);
                }
            }
        }

        // A failed cleanup while binding must reach the channel loop so its next bind clears the stale claim.
        private async Task UnsubscribeAsync(long sessionId, bool retryBinding)
        {
            try
            {
                await pubSubHub.UnsubscribeAsync(sessionId, Registration);
            }
            catch (Exception ex) when (!retryBinding)
            {
                CountFailure();
                logger.LogWarning(ex, logLanguage[LogLanguageKey.ACCOUNT_CLAIM_RELEASE_FAILED], sessionId);
                if (_account is { } account)
                {
                    await ReportReleaseAsync(account.Name, sessionId);
                }
            }
        }

        private async Task ReportReleaseAsync(string accountName, long? sessionId)
        {
            try
            {
                await authHub.SessionEndedAsync(accountName, Registration, sessionId, Occurrence.Now(clock));
            }
            catch (Exception ex)
            {
                CountFailure();
                logger.LogWarning(ex, logLanguage[LogLanguageKey.DISCONNECT_STEP_FAILED], nameof(IAuthHub.SessionEndedAsync), sessionId);
            }
        }

        private static void CountFailure() => NosCoreMetrics.RecordFailure(FailureBoundary.Disconnect);
    }
}
