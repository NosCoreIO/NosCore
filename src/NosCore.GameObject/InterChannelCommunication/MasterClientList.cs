//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Core;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.InterChannelCommunication;

public class MasterClientList
{
    public readonly ConcurrentDictionary<string, ChannelInfo> Channels = new();
    public readonly ConcurrentDictionary<string, ConcurrentDictionary<long, Subscriber>> ConnectedAccounts = new();
    public readonly ConcurrentDictionary<string, Instant> LastSeen = new();

    // Kept after a channel is dropped, so a channel that restarts gets its number back.
    public readonly ConcurrentDictionary<string, long> ChannelIds = new();

    // When a channel that brought no id was numbered here; a channel coming back may still claim that number.
    public readonly ConcurrentDictionary<string, Instant> NumberedFresh = new();

    // A refresh, a release and a channel rebind each change the subscriber and its claim together.
    internal readonly Lock AccountChanges = new();
    internal static readonly Duration ReclaimWindow = Duration.FromTimeSpan(MasterBus.Timeout);
    private readonly Dictionary<AccountClaim, Instant> _released = new();
    private readonly Dictionary<string, (long SessionId, long CharacterId, Guid Registration)> _returning = new();
    private readonly Dictionary<string, (long CharacterId, Guid Registration)> _transfers = new();
    private readonly Dictionary<(string Name, Guid Registration), Instant> _withdrawnAddresses = new();

    internal bool WasReleased(AccountClaim claim) => _released.ContainsKey(claim);

    // An explicit sign-out can beat both the release and a reclaim already on its way.
    // Keep ownership until release, but do not let an old request publish this sign-in again.
    internal void StopReclaims(AccountClaim claim, Instant now) => _released[claim] = LastPossibleReclaim(now);

    // Allow one request timeout of clock drift and one for the request itself.
    private static Instant LastPossibleReclaim(Instant now) => now + ReclaimWindow + ReclaimWindow;

    internal void RegisterAddress(string accountName, Guid registration, string address)
    {
        lock (AccountChanges)
        {
            if (AccountClaims.TryGetValue(accountName, out var claim) && claim.Registration == registration
                && !_withdrawnAddresses.ContainsKey((accountName, registration)))
            {
                SessionIps.AddOrUpdate(claim, address);
            }
        }
    }

    internal void WithdrawAddress(string accountName, Guid registration, Instant now)
    {
        lock (AccountChanges)
        {
            // A rebind may have cleared the claim while its address is still on the way.
            // Only the channel's unsubscribe or heartbeat can release the player.
            _withdrawnAddresses[(accountName, registration)] = LastPossibleReclaim(now);
            if (AccountClaims.TryGetValue(accountName, out var claim) && claim.Registration == registration)
            {
                SessionIps.Remove(claim);
            }
        }
    }

    internal void ForgetExpiredReleases(Instant now)
    {
        lock (AccountChanges)
        {
            foreach (var (account, source) in _returning)
            {
                if (ReturningPlayer(account, source.SessionId, now) == null)
                {
                    _returning.Remove(account);
                }
            }

            foreach (var (account, transfer) in _transfers)
            {
                if (CurrentTransfer(transfer) is not { } pending || pending.CheckAt <= now)
                {
                    _transfers.Remove(account);
                }
            }

            foreach (var (claim, until) in _released)
            {
                if (now > until)
                {
                    _released.Remove(claim);
                }
            }

            foreach (var (signIn, until) in _withdrawnAddresses)
            {
                if (now > until && (!AccountClaims.TryGetValue(signIn.Name, out var current)
                    || current.Registration != signIn.Registration))
                {
                    _withdrawnAddresses.Remove(signIn);
                }
            }
        }
    }

    // One world session per account name, across every channel.
    public readonly ConcurrentDictionary<string, AccountClaim> AccountClaims = new();

    // The address belongs to this claim only. A late write to a released claim cannot reach its successor.
    internal readonly ConditionalWeakTable<AccountClaim, string> SessionIps = new();

    // The ordinary channel each account last went to Glacernon from, by name: they come back to it.
    public readonly ConcurrentDictionary<string, long> LeftForGlacernon = new();

    // Characters on their way to a channel, by id. Nobody else tells their friends when they never arrive.
    public readonly ConcurrentDictionary<long, ExpectedCharacter> Expected = new();

    // A sign-out and a missed return can be reported in either order. The channel can also
    // bind again while the announcement is in flight.
    internal readonly Dictionary<long, Departure> Departures = new();

    internal sealed class Departure(Guid registration)
    {
        internal Guid Registration { get; } = registration;
        internal bool Sent { get; set; }
    }

    // Channels that outlived the previous master bind again within ChannelHub.ReturnWindow of this.
    public Instant? StartedAt { get; init; }

    public Duration ReturnTimeLeft(Instant now) =>
        StartedAt is { } startedAt ? Duration.Max(Duration.Zero, startedAt + ChannelHub.ReturnWindow - now) : Duration.Zero;

    // Reports kept while the master was down are read as soon as it starts, before the channels that have
    // to show the news, and the players they hold, are known again.
    public Task ChannelsHaveReturnedAsync(IClock clock) => Task.Delay(ReturnTimeLeft(clock.GetCurrentInstant()).ToTimeSpan());

    public bool IsOnline(long characterId, AccountClaim? leaving = null) =>
        ConnectedAccounts.Any(channel => channel.Value.Any(s => s.Value.ConnectedCharacter?.Id == characterId
            && new AccountClaim(channel.Key, s.Key, s.Value.Registration) != leaving));

    // Session numbers can be reused before a late release arrives.
    public bool Release(string channelKey, long id, Guid registration, Instant now)
    {
        lock (AccountChanges)
        {
            // A timed-out reclaim can arrive after this release, even when there is nothing to remove yet.
            var claim = new AccountClaim(channelKey, id, registration);
            StopReclaims(claim, now);
            if (!ConnectedAccounts.TryGetValue(channelKey, out var accounts)
                || !accounts.TryGetValue(id, out var subscriber) || subscriber.Registration != registration
                || !accounts.TryRemove(new KeyValuePair<long, Subscriber>(id, subscriber)))
            {
                return false;
            }

            if (subscriber.ConnectedCharacter is { } character && !Expected.ContainsKey(character.Id)
                && Departures.TryGetValue(character.Id, out var departure) && departure.Registration == registration)
            {
                Departures.Remove(character.Id);
            }

            if (subscriber.Name != null)
            {
                AccountClaims.TryRemove(new KeyValuePair<string, AccountClaim>(subscriber.Name, claim));
            }

            return true;
        }
    }

    // Two characters on the same account can have unfinished trips. Only the player held by
    // the channel when it bound again can reserve another destination before it reports back.
    internal void ExpectReturn(Subscriber subscriber, Instant now)
    {
        if (subscriber.ConnectedCharacter is not { } character)
        {
            return;
        }

        if (subscriber.Name != null)
        {
            _returning[subscriber.Name] = (subscriber.Id, character.Id, subscriber.Registration);
        }

        var returnBy = now + ChannelHub.ReturnWindow;
        Expected[character.Id] = Expected.TryGetValue(character.Id, out var pending) && pending.InTransit
            && pending.IsSource(subscriber) && pending.Until > now
                ? pending with { ReturnBy = returnBy }
                : new ExpectedCharacter(character, returnBy, SourceRegistration: subscriber.Registration);
    }

    internal void PlayerReturned(Subscriber player)
    {
        if (player.ConnectedCharacter is not { } character || player.Name == null)
        {
            return;
        }

        _returning.Remove(player.Name);
        Departures.Remove(character.Id);
        if (!Expected.TryGetValue(character.Id, out var expected))
        {
            return;
        }

        // The source can report the same sign-in again while handing the player over.
        if (!expected.IsSource(player))
        {
            Expected.TryRemove(new KeyValuePair<long, ExpectedCharacter>(character.Id, expected));
        }
        else if (expected.ReturnBy != null)
        {
            Expected[character.Id] = expected with { ReturnBy = null };
        }
    }

    internal ExpectedCharacter? ReturningPlayer(string accountName, long sessionId, Instant now) =>
        _returning.TryGetValue(accountName, out var source) && source.SessionId == sessionId
        && Expected.TryGetValue(source.CharacterId, out var pending)
        && pending.SourceRegistration == source.Registration && pending.CheckAt > now ? pending : null;

    internal void ExpectTransfer(string accountName, Character? character, Instant until, long destinationId,
        Guid registration, ExpectedCharacter? returning)
    {
        _transfers.Remove(accountName);
        if (character != null)
        {
            _transfers[accountName] = (character.Id, registration);
            Expected[character.Id] = new ExpectedCharacter(character, until, destinationId, registration)
            {
                ReturnBy = returning?.ReturnBy ?? returning?.Until
            };
        }
    }

    private ExpectedCharacter? CurrentTransfer((long CharacterId, Guid Registration) source) =>
        Expected.TryGetValue(source.CharacterId, out var pending) && pending.InTransit
        && pending.SourceRegistration == source.Registration ? pending : null;

    internal void CancelTransfer(string accountName)
    {
        if (_transfers.Remove(accountName, out var source) && CurrentTransfer(source) is { } transfer)
        {
            Expected[source.CharacterId] = transfer with { Cancelled = true };
        }
    }

    private readonly Lock _catchUp = new();
    private (Instant Due, bool FriendsOnly)? _pendingCatchUp;

    // Players are back with this master after it, or their channel, was away. What was announced meanwhile reached
    // only some channels, so everyone is brought up to date once the others had time to come back too.
    public void PlayersReturned(Instant now)
    {
        lock (_catchUp)
        {
            _pendingCatchUp = (now + ChannelHub.ReturnWindow, false);
        }
    }

    // A channel may report sign-outs on every heartbeat. They can share a pending refresh,
    // but must not keep putting it off for players who have already returned.
    internal void SignOutsReported(Instant now)
    {
        lock (_catchUp)
        {
            _pendingCatchUp ??= (now + ChannelHub.ReturnWindow, true);
        }
    }

    public bool TryStartCatchUp(Instant now, out bool friendsOnly)
    {
        lock (_catchUp)
        {
            if (_pendingCatchUp is not { } pending || now < pending.Due)
            {
                friendsOnly = false;
                return false;
            }

            _pendingCatchUp = null;
            friendsOnly = pending.FriendsOnly;
            return true;
        }
    }

    public int ConnectionCounter { get; set; }
}

public record AccountClaim(string ChannelKey, long SessionId, Guid Registration = default);

public record ExpectedCharacter(Character Character, Instant Until, long? DestinationId = null, Guid SourceRegistration = default)
{
    // A transfer and a returning channel have independent deadlines. Show the player in transit
    // only until the place expires. Wait for either route back before announcing a departure.
    internal Instant? ReturnBy { get; init; }
    internal Instant CheckAt => ReturnBy is { } due && (Cancelled || due > Until) ? due : Until;
    internal bool Cancelled { get; init; }
    internal bool InTransit => DestinationId != null && !Cancelled;

    // A report from the source is not an arrival. A fresh login anywhere supersedes the old journey.
    internal bool IsSource(Subscriber player) => DestinationId != null && player.Registration == SourceRegistration;
}
