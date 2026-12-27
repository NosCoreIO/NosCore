//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Networking;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.BlackListService;

public static class BlacklistCacheServiceExtensions
{
    public static async Task<bool> HasBlacklistedAsync(this IBlacklistCacheService blacklistCache, long characterId,
        long otherCharacterId) =>
        (await blacklistCache.GetBlacklistedAsync(characterId)).Any(s => s.CharacterId == otherCharacterId);

    public static async Task<bool> IsBlacklistedEitherWayAsync(this IBlacklistCacheService blacklistCache, long characterId,
        long otherCharacterId) =>
        await blacklistCache.HasBlacklistedAsync(characterId, otherCharacterId)
        || await blacklistCache.HasBlacklistedAsync(otherCharacterId, characterId);

    public static async Task<HashSet<string>> GetChannelsBlockingAsync(this IBlacklistCacheService blacklistCache,
        ISessionRegistry sessionRegistry, Guid mapInstanceId, long speakerId)
    {
        var listeners = new List<(IChannel Channel, long CharacterId)>();
        await sessionRegistry.GetClientSessionsByMapInstance(mapInstanceId).ForEachPlayerAsync((session, player) =>
        {
            if (session.Channel is { } channel && player.CharacterId != speakerId)
            {
                listeners.Add((channel, player.CharacterId));
            }

            return Task.CompletedTask;
        });

        var blacklists = await Task.WhenAll(listeners.Select(l => blacklistCache.GetBlacklistedAsync(l.CharacterId)));
        return listeners
            .Where((_, i) => blacklists[i].Any(b => b.CharacterId == speakerId))
            .Select(l => l.Channel.Id)
            .ToHashSet();
    }
}
