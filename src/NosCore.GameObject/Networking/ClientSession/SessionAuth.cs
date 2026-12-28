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
        ILogLanguageLocalizer<LogLanguageKey> logLanguage)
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
                published = await SendSubscriptionAsync(subscriber, reclaim: false) == true;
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

            await FinishClaimAsync(subscriber);
            return true;
        }

        private async Task<bool> ReclaimAfterBindingAsync(Subscriber subscriber, IChannelHub channelHub, TimeProvider time)
        {
            // The new master may answer while the channel still waits on the old heartbeat.
            // Allow that call to time out, a retry and one ping to observe the new binding.
            var rebindWait = MasterBus.Timeout + ChannelHubExtensions.LongestRetryDelay + ChannelHubExtensions.PingInterval;
            var started = time.GetTimestamp();
            var expired = false;
            while (HasClaim)
            {
                var remaining = rebindWait - time.GetElapsedTime(started);
                if (remaining <= TimeSpan.Zero)
                {
                    break;
                }

                bool registered;
                try
                {
                    registered = await channelHub.IsRegisteredAsync().WaitAsync(remaining, time);
                }
                catch (MasterUnavailableException)
                {
                    // A probe that lost its reply can be repeated. A subscription may already have taken effect.
                    registered = false;
                }
                catch (TimeoutException)
                {
                    break;
                }

                if (registered)
                {
                    try
                    {
                        while (HasClaim)
                        {
                            var accepted = await SendSubscriptionAsync(subscriber, reclaim: true);
                            if (accepted != null || expired)
                            {
                                return accepted == true;
                            }

                            // A later probe must not grant a second retry for an expired timestamp.
                            expired = true;
                        }

                        return false;
                    }
                    catch (MasterUnavailableException ex) when (ex.InnerException == null)
                    {
                        // A heartbeat failed after the probe. The reclaim never left this world.
                    }
                }

                if (time.GetElapsedTime(started) + ChannelHubExtensions.PingInterval >= rebindWait)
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

                // Only an explicit timestamp rejection can be tried again. A lost reply may already have taken effect.
                var accepted = await SendSubscriptionAsync(subscriber, reclaim: true);
                if (accepted == null && HasClaim)
                {
                    accepted = await SendSubscriptionAsync(subscriber, reclaim: true);
                }

                if (accepted != true)
                {
                    // A channel change can have released the claim while we waited. It still has to send the destination.
                    return !HasClaim;
                }

                await FinishClaimAsync(subscriber, binding: true);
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

        private async Task<bool?> SendSubscriptionAsync(Subscriber subscriber, bool reclaim)
        {
            subscriber.Registration = Registration;
            try
            {
                return reclaim
                    ? await pubSubHub.ReclaimAsync(subscriber, _remoteAddress)
                    : await pubSubHub.SubscribeAsync(subscriber, _remoteAddress);
            }
            catch (MasterUnavailableException ex) when (ex.InnerException is TimeoutException)
            {
                // A lost reply can still leave the character in the master's catch-up list.
                await FinishClaimAsync(subscriber);
                throw;
            }
        }

        private async Task FinishClaimAsync(Subscriber subscriber, bool binding = false)
        {
            if (subscriber.ConnectedCharacter != null)
            {
                _characterMayBeVisible = true;
            }

            // A release that ran while the master answered may have taken back less than this claimed.
            if (Volatile.Read(ref _release) is { } release)
            {
                await release;
                await UnregisterAddressAsync();
                await UnsubscribeAsync(subscriber.Id, binding);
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
            }
        }

        private static void CountFailure() => NosCoreMetrics.RecordFailure(FailureBoundary.Disconnect);
    }
}
