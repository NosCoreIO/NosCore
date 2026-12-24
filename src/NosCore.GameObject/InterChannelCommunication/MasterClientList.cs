//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Core;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using System.Collections.Concurrent;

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

    // One world session per account name, across every channel.
    public readonly ConcurrentDictionary<string, AccountClaim> AccountClaims = new();

    // Channels that outlived the previous master bind again within ChannelHub.ReturnWindow of this.
    public Instant? StartedAt { get; init; }

    public Duration ReturnTimeLeft(Instant now) =>
        StartedAt is { } startedAt ? Duration.Max(Duration.Zero, startedAt + ChannelHub.ReturnWindow - now) : Duration.Zero;

    public int ConnectionCounter { get; set; }
    public ConcurrentDictionary<string, long> ReadyForAuth { get; } = new();

    public ConcurrentDictionary<string, string> AuthCodes { get; } = new();
}

public record AccountClaim(string ChannelKey, long SessionId);
