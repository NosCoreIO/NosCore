//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.WebApi;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Services.CharacterService;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.SubscriberCacheService;

// For packets a player can repeat at will. A subscriber found in the kept list is answered
// from it; one that is missing may have logged in since, so the hub is asked before it counts
// as absent. Anything that must see a logout the moment it happens asks the hub directly.
// A session that left is hidden only until the master has had time to drop it. One sent to
// another channel keeps its session id there, so it is looked up again instead of hidden.
public sealed class SubscriberCacheService(IPubSubHub pubSubHub, IClock clock)
    : ISubscriberCacheService, ISingletonService
{
    public static readonly Duration CacheDuration = Duration.FromSeconds(3);

    public static readonly Duration DepartureDuration = Duration.FromSeconds(10);

    private CachedSubscribers? _cached;

    private readonly ConcurrentDictionary<long, Instant> _departed = new();

    public Task<Subscriber?> FindAsync(Func<Subscriber, bool> matches) =>
        FindAsync(present => present.FirstOrDefault(matches));

    public Task<Subscriber?> FindNamedAsync(string characterName, RegionType reader) =>
        FindAsync(present => present.FindNamed(s => s.ConnectedCharacter?.Name, characterName, reader));

    private async Task<Subscriber?> FindAsync(Func<IEnumerable<Subscriber>, Subscriber?> pick)
    {
        var now = clock.GetCurrentInstant();
        var cached = _cached;
        if (cached != null && cached.ExpiresAt > now && pick(cached.Subscribers.Where(s => IsPresent(s, now))) is { } known)
        {
            return known;
        }

        var subscribers = await pubSubHub.GetSubscribersAsync();
        foreach (var id in _departed.Where(d => d.Value <= now || subscribers.All(s => s.Id != d.Key)).Select(d => d.Key))
        {
            _departed.TryRemove(id, out _);
        }

        _cached = new CachedSubscribers(subscribers, now + CacheDuration);
        return pick(subscribers.Where(s => IsPresent(s, now)));
    }

    public void Forget(long subscriberId) => _departed[subscriberId] = clock.GetCurrentInstant() + DepartureDuration;

    public void Refresh() => _cached = null;

    private bool IsPresent(Subscriber subscriber, Instant now) =>
        !_departed.TryGetValue(subscriber.Id, out var hiddenUntil) || hiddenUntil <= now;

    private sealed record CachedSubscribers(IReadOnlyList<Subscriber> Subscribers, Instant ExpiresAt);
}
