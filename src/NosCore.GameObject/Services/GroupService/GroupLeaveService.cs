//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.GameObject.Ecs;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Core.Services.IdService;
using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Networking;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.GroupService;

public sealed class GroupLeaveService(IIdService<Group> groupIdService, ISessionRegistry sessionRegistry,
    ISessionGroupFactory sessionGroupFactory, ICoupleBuffService coupleBuffService) : IGroupLeaveService, ISingletonService
{
    public async Task LeaveAsync(PlayerComponentBundle character)
    {
        // The members can stand on other maps, which a map's work may not write to, so a packet handler gives
        // its own map back for the change.
        if (await MapExecutor.StepAwayAsync(() => TakeOutAsync(character)) is not { } departure)
        {
            return;
        }

        var (group, remaining, wasLeader, disbanded) = departure;
        var stillHere = new List<PlayerComponentBundle>();
        foreach (var memberId in remaining)
        {
            // Asked by id: a member leaving the world at the same moment has no entity left.
            if (sessionRegistry.TryGetCharacter(s => s.VisualId == memberId, out var member))
            {
                stillHere.Add(member);
            }
        }

        foreach (var member in stillHere)
        {
            await member.SendPacketAsync(member.GeneratePinit());
            // Only the one left behind is told the party is over; the one leaving is not.
            if (disbanded)
            {
                await member.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.PartyDisbanded));
                await member.MapInstance.SendPacketAsync(member.Group.GeneratePidx(member));
            }
            else if (wasLeader && member.VisualId == remaining[0])
            {
                await member.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.YouAreNowGroupLeader));
            }
        }

        if (group.Type == GroupType.Group || disbanded)
        {
            await character.SendPacketAsync(character.GeneratePinit());
            await character.MapInstance.SendPacketAsync(character.Group.GeneratePidx(character));
        }

        await coupleBuffService.RefreshAsync(stillHere.Append(character));
    }

    // Under the membership lock, so members leaving or joining at the same moment each see what the others did.
    private async Task<Departure?> TakeOutAsync(PlayerComponentBundle character)
    {
        using (await Group.MembershipLock.AcquireAsync())
        {
            var group = character.Group;
            if (group.Count <= 1)
            {
                return null;
            }

            var wasLeader = group.IsGroupLeader(character.CharacterId);
            character.LeaveGroup(sessionGroupFactory);
            var remaining = group.MemberIdsInJoiningOrder.ToList();
            if (remaining is not [var lastId])
            {
                return new Departure(group, remaining, wasLeader, false);
            }

            if (sessionRegistry.TryGetCharacter(s => s.VisualId == lastId, out var last))
            {
                last.LeaveGroup(sessionGroupFactory);
            }

            groupIdService.Items.TryRemove(group.GroupId, out _);
            return new Departure(group, remaining, wasLeader, true);
        }
    }

    private sealed record Departure(Group Group, IReadOnlyList<long> Remaining, bool WasLeader, bool Disbanded);
}
