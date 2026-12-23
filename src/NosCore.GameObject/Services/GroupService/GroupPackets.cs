//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.ServerPackets.Groups;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.GroupService;

public static class GroupPackets
{
    // Alone, nobody is listed; in a group the players come first. Either way
    // the recipient's own pets that are out follow.
    public static PinitPacket GeneratePinit(this PlayerComponentBundle character)
    {
        var group = character.Group;
        var entries = group is { Count: > 1 }
            ? group.GeneratePinit().PinitSubPackets ?? new List<PinitSubPacket?>()
            : new List<PinitSubPacket?>();
        entries.AddRange(character.Mates.Values
            .Where(s => s.IsTeamMember)
            .Select(s => (PinitSubPacket?)s.GenerateSubPinit()));

        return new PinitPacket { GroupSize = entries.Count, PinitSubPackets = entries };
    }

    // The list empties every bar of the panel, so the bars always follow it.
    public static async Task SendPartyPanelAsync(this PlayerComponentBundle player)
    {
        await player.SendPacketAsync(player.GeneratePinit());
        if (player.Group is { Count: > 1 } group)
        {
            await player.SendPacketsAsync(group.GeneratePst().Where(bar => bar.VisualId != player.VisualId));
        }

        await player.SendPacketsAsync(player.Mates.Values.Where(m => m.IsTeamMember).Select(m => m.GeneratePst()));
    }

    // The group panel lists each member's level and champion level, so every member is sent the panel again.
    public static async Task RefreshGroupPanelsAsync(this PlayerComponentBundle player)
    {
        if (player.Group is not { Count: > 1 } group)
        {
            return;
        }

        foreach (var member in group.MembersInJoiningOrder.Where(m => m.World.IsAlive(m.Entity)).ToList())
        {
            await member.SendPartyPanelAsync();
        }
    }
}
