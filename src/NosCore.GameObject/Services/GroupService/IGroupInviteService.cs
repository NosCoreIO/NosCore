//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.GroupService;

public readonly record struct GroupInviteRefusal(Game18NConstString Message, long WaitSeconds = 0);

// The client stacks identical questions. Each can send a refusal, but only the first answer can form a party.
public sealed class GroupInvitation(PlayerComponentBundle sender, PlayerComponentBundle recipient)
{
    private readonly Guid _senderMembership = sender.GroupMembershipId;
    private readonly Guid _recipientMembership = recipient.GroupMembershipId;
    private readonly long _recipientGroup = recipient.Group.GroupId;

    public int OpenQuestions { get; set; } = 1;
    public bool Answered { get; set; }

    public bool StillAppliesTo(PlayerComponentBundle inviter, PlayerComponentBundle invited) =>
        _senderMembership == inviter.GroupMembershipId && _recipientMembership == invited.GroupMembershipId
        && _recipientGroup == invited.Group.GroupId;
}

public enum GroupAcceptOutcome
{
    Ignored,
    GroupFull,
    Joined,
    Formed
}

// Joiner is whoever moved into the other's party: the invited player, or the inviter when the
// invited player already leads a party.
public readonly record struct GroupAcceptResult(GroupAcceptOutcome Outcome, PlayerComponentBundle? Joiner = null);

public interface IGroupInviteService
{
    Task<GroupInviteRefusal?> CanInviteAsync(PlayerComponentBundle inviter, PlayerComponentBundle invited);

    Task InviteAsync(PlayerComponentBundle inviter, PlayerComponentBundle invited);

    void RegisterInvite(PlayerComponentBundle inviter, PlayerComponentBundle invited);

    // Joins the two players and tells every member of the resulting party.
    Task<GroupAcceptResult> AcceptAsync(PlayerComponentBundle invited, PlayerComponentBundle inviter);

    // Tells the inviter only if the invitation was still pending.
    Task DeclineAsync(PlayerComponentBundle invited, PlayerComponentBundle inviter);
}
