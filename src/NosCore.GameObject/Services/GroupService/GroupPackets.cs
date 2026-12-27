//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.Parcel;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.GroupService;

public static class GroupPackets
{
    // The recipient's own partner and pet that are out come first, then the members of the group.
    public static PinitPacket GeneratePinit(this PlayerComponentBundle character)
    {
        var entries = character.Mates.Values
            .Where(s => s.IsTeamMember)
            .OrderBy(s => s.MateType)
            .ThenBy(s => s.MateTransportId)
            .Select(s => (PinitSubPacket?)s.GenerateSubPinit())
            .ToList();
        entries.AddRange(character.Group?.GenerateMemberList() ?? []);

        return new PinitPacket { GroupSize = entries.Count, PinitSubPackets = entries };
    }

    // A player's own bars are in the stat window, never on their own party panel.
    public static IEnumerable<PstPacket> GenerateMemberBars(this PlayerComponentBundle player) =>
        player.Group?.GeneratePst().Where(bar => bar.VisualId != player.VisualId) ?? [];

    // The list empties every bar of the panel, so the bars always follow it.
    public static async Task SendPartyPanelAsync(this PlayerComponentBundle player)
    {
        await player.SendPacketAsync(player.GeneratePinit());
        await player.SendPacketsAsync(player.GenerateMemberBars());
        await player.SendPacketsAsync(player.Mates.Values.Where(m => m.IsTeamMember).Select(m => m.GeneratePst()));
    }

    // The group panel lists each member's level and champion level, so every member is sent the panel again.
    public static async Task RefreshGroupPanelsAsync(this PlayerComponentBundle player)
    {
        if (player.Group is not { Count: > 1 } group)
        {
            return;
        }

        await group.MembersInJoiningOrder.ForEachPlayerAsync(member => member.SendPartyPanelAsync());
    }
}
