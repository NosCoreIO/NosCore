//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.GameObject.Services.GroupService;
using NosCore.Data.Enumerations.Group;
using NosCore.Networking.SessionGroup;

namespace NosCore.GameObject.Ecs.Extensions;

public static class PlayerGroupExtensions
{
    public static void JoinGroup(this PlayerComponentBundle characterEntity, Group group)
    {
        characterEntity.Group = group;
        characterEntity.ResetGroupInvitations();
        group.JoinGroup(characterEntity);
    }

    // Every solo group has the same group id, even after joining and leaving a party.
    public static void ResetGroupInvitations(this PlayerComponentBundle player)
    {
        player.GroupMembershipId = Guid.NewGuid();
        player.GroupRequestCharacterIds.Clear();
    }

    // Leaves them in a group of their own. Called under the group membership lock.
    public static void LeaveGroup(this PlayerComponentBundle characterEntity, ISessionGroupFactory sessionGroupFactory)
    {
        characterEntity.Group.LeaveGroup(characterEntity);
        characterEntity.JoinGroup(new Group(GroupType.Group, sessionGroupFactory));
    }
}
