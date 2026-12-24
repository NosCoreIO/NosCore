//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Services.GroupService;

public sealed class ReturnPointShareService(IRespawnService respawnService, ISessionRegistry sessionRegistry)
    : IReturnPointShareService, ISingletonService
{
    public async Task ShareAsync(PlayerComponentBundle sharer)
    {
        if (sharer.Group.Count == 1)
        {
            return;
        }

        if (!HasReturnPoint(sharer))
        {
            await sharer.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CantSharePoint));
            return;
        }

        await sharer.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.RequestedSharePointOfReturn));
        await Task.WhenAll(Offer(sharer).Select(member => member.SendPacketAsync(new Dlgi2Packet
        {
            Question = Game18NConstString.ConfirmSetPointOfReturn,
            ArgumentType = 1,
            Game18NArguments = { sharer.Name ?? "" },
            YesPacket = new PjoinPacket
            {
                CharacterId = sharer.CharacterId,
                RequestType = GroupRequestType.AcceptedShare
            },
            NoPacket = new PjoinPacket
            {
                CharacterId = sharer.CharacterId,
                RequestType = GroupRequestType.DeclinedShare
            }
        })));
    }

    public async Task AcceptAsync(PlayerComponentBundle member, PlayerComponentBundle sharer)
    {
        if (!TakeOffer(sharer, member.CharacterId) || !sharer.Group.IsMember(member.CharacterId))
        {
            return;
        }

        if (sharer.MapInstance?.Map is not { } sharerMap
            || respawnService.GetReturnPoint(sharer, sharerMap.MapId) is not { } shared)
        {
            await member.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CantSharePoint));
            return;
        }

        respawnService.SetReturnPoint(member, shared.MapId, shared.X, shared.Y);
        await member.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ChangedSamePointOfReturn));
        await sharer.SendPacketAsync(I18NPackets.Msgi2(MessageType.Default, Game18NConstString.SomeoneChangedPointOfReturn,
            1, member.Name ?? ""));
    }

    public async Task DeclineAsync(PlayerComponentBundle member, PlayerComponentBundle sharer)
    {
        if (!TakeOffer(sharer, member.CharacterId))
        {
            return;
        }

        await member.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.RefusedSharePointOfReturn));
        await sharer.SendPacketAsync(I18NPackets.Msgi2(MessageType.Default, Game18NConstString.SomeoneRefusedToSharePointOfReturn,
            1, member.Name ?? ""));
    }

    private bool HasReturnPoint(PlayerComponentBundle sharer) =>
        sharer.MapInstance?.Map is { } map && respawnService.GetReturnPoint(sharer, map.MapId) != null;

    // Records an offer to every other member online and returns them.
    private List<PlayerComponentBundle> Offer(PlayerComponentBundle sharer)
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

    private static bool TakeOffer(PlayerComponentBundle sharer, long memberId) =>
        sharer.ReturnPointShareCharacterIds.TryRemove(memberId, out _);
}
