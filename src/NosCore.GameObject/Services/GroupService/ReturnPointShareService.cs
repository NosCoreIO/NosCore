//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Services.GroupService;

public sealed class ReturnPointShareService(IRespawnService respawnService, ISessionRegistry sessionRegistry)
    : IReturnPointShareService, ISingletonService
{
    public bool HasReturnPoint(PlayerComponentBundle sharer) =>
        sharer.MapInstance?.Map is { } map && respawnService.GetReturnPoint(sharer, map.MapId) != null;

    public IReadOnlyList<PlayerComponentBundle> Offer(PlayerComponentBundle sharer)
    {
        var members = new List<PlayerComponentBundle>();
        foreach (var member in sharer.Group.Values.Where(s => s.Item2.VisualId != sharer.CharacterId))
        {
            if (!sessionRegistry.TryGetCharacter(v => v.VisualId == member.Item2.VisualId, out var session))
            {
                continue;
            }

            sharer.ReturnPointShareCharacterIds.TryAdd(session.VisualId, session.VisualId);
            members.Add(session);
        }

        return members;
    }

    public bool TakeOffer(PlayerComponentBundle sharer, long memberId) =>
        sharer.ReturnPointShareCharacterIds.TryRemove(memberId, out _);

    public bool Accept(PlayerComponentBundle member, PlayerComponentBundle sharer)
    {
        if (sharer.MapInstance?.Map is not { } sharerMap
            || respawnService.GetReturnPoint(sharer, sharerMap.MapId) is not { } shared)
        {
            return false;
        }

        respawnService.SetReturnPoint(member, shared.MapId, shared.X, shared.Y);
        return true;
    }
}
