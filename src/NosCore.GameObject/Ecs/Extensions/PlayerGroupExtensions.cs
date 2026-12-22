//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Shared.Enumerations;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Group;
using NosCore.Networking.SessionGroup;

namespace NosCore.GameObject.Ecs.Extensions;

public static class PlayerGroupExtensions
{
    public static void JoinGroup(this PlayerComponentBundle characterEntity, Group group)
    {
        characterEntity.Group = group;
        group.JoinGroup(characterEntity);
    }

    public static async Task LeaveGroupAsync(this PlayerComponentBundle characterEntity,
        ISessionGroupFactory sessionGroupFactory, ISessionRegistry sessionRegistry)
    {
        characterEntity.Group.LeaveGroup(characterEntity);

        var leaving = characterEntity.VisualId;
        foreach (var memberId in characterEntity.Group.Keys
                     .Where(s => s.Item1 == VisualType.Player && s.Item2 != leaving).Select(s => s.Item2).ToList())
        {
            // Asked by id: a member leaving the world at the same moment has no entity left.
            if (!sessionRegistry.TryGetCharacter(s => s.VisualId == memberId, out var groupMember))
            {
                continue;
            }

            await groupMember.SendPacketAsync(groupMember.GeneratePinit());
        }

        // The leaver can stand on another map than the one whose work disbands the group, which that work may
        // not write to, so a packet handler gives its own map back for the change.
        await MapExecutor.StepAwayAsync(() =>
        {
            characterEntity.Group = new Group(GroupType.Group, sessionGroupFactory);
            characterEntity.Group.JoinGroup(characterEntity);
            return Task.CompletedTask;
        });
    }
}
