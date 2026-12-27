//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using System;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Core.Services.IdService;
using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.BlackListService;
using NosCore.GameObject.Services.ArenaService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.EngagementService;
using NosCore.Networking;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Services.GroupService;

public sealed class GroupInviteService(IClock clock, IBlacklistCacheService blacklistCache, IIdService<Group> groupIdService,
        ISessionRegistry sessionRegistry, IGroupLootService groupLootService, IEngagementService engagements,
        IArenaBoardService arenaBoard)
    : IGroupInviteService, ISingletonService
{
    public static readonly Duration InviteCooldown = Duration.FromSeconds(5);

    public async Task<GroupInviteRefusal?> CanInviteAsync(PlayerComponentBundle inviter, PlayerComponentBundle invited)
    {
        if (inviter.Group is { Type: GroupType.Group, Count: > 1 } && inviter.Group == invited.Group)
        {
            return new GroupInviteRefusal(Game18NConstString.AlreadyInGroup);
        }

        if (BusyRefusal(inviter, invited) is { } busy)
        {
            return new GroupInviteRefusal(busy);
        }

        if (inviter.Group.IsGroupFull)
        {
            return new GroupInviteRefusal(Game18NConstString.YourGroupIsFull);
        }

        if (invited.Group.IsGroupFull)
        {
            return new GroupInviteRefusal(Game18NConstString.GroupIsFull);
        }

        if (invited.Group.Count > 1 && inviter.Group.Count > 1)
        {
            return new GroupInviteRefusal(Game18NConstString.AlreadyInAnotherGroup);
        }

        if (await blacklistCache.IsBlacklistedEitherWayAsync(inviter.VisualId, invited.VisualId))
        {
            return new GroupInviteRefusal(Game18NConstString.AlreadyBlacklisted);
        }

        if (AreEnemies(inviter, invited))
        {
            return new GroupInviteRefusal(Game18NConstString.NoPartyWithOtherFaction);
        }

        if (invited.GroupRequestBlocked)
        {
            return new GroupInviteRefusal(Game18NConstString.TargetGroupBlocked);
        }

        if (inviter.LastGroupRequest is { } last)
        {
            var remaining = last + InviteCooldown - clock.GetCurrentInstant();
            if (remaining > Duration.Zero)
            {
                return new GroupInviteRefusal(Game18NConstString.CannotSendInvite, (long)Math.Ceiling(remaining.TotalSeconds));
            }
        }

        return null;
    }

    // Sends the refusal, or records the invite and puts the question to the invited player.
    public async Task InviteAsync(PlayerComponentBundle inviter, PlayerComponentBundle invited)
    {
        if (invited.CharacterId == inviter.CharacterId)
        {
            return;
        }

        var invitation = new GroupInvitation(inviter, invited);
        if (await CanInviteAsync(inviter, invited) is { } refusal)
        {
            if (refusal.Message == Game18NConstString.TargetGroupBlocked)
            {
                await inviter.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, refusal.Message));
            }
            else if (refusal.WaitSeconds > 0)
            {
                await inviter.SendPacketAsync(I18NPackets.Infoi(refusal.Message, 4, refusal.WaitSeconds));
            }
            else
            {
                await inviter.SendPacketAsync(I18NPackets.Infoi(refusal.Message));
            }

            return;
        }

        using (await Group.MembershipLock.AcquireAsync())
        {
            if (!invitation.StillAppliesTo(inviter, invited) || BlockedEitherWay(inviter, invited))
            {
                return;
            }

            RegisterInvite(inviter, invited, invitation);
        }

        await inviter.SendPacketAsync(I18NPackets.Infoi2(Game18NConstString.YouInvitedToGroup, 1, invited.Name ?? ""));
        await invited.SendPacketAsync(new Dlgi2Packet
        {
            Question = Game18NConstString.GroupInvite,
            ArgumentType = 1,
            Game18NArguments = { inviter.Name },
            YesPacket = new PjoinPacket
            {
                CharacterId = inviter.CharacterId,
                RequestType = GroupRequestType.Accepted
            },
            NoPacket = new PjoinPacket
            {
                CharacterId = inviter.CharacterId,
                RequestType = GroupRequestType.Declined
            }
        });
    }

    public void RegisterInvite(PlayerComponentBundle inviter, PlayerComponentBundle invited) =>
        RegisterInvite(inviter, invited, new GroupInvitation(inviter, invited));

    private void RegisterInvite(PlayerComponentBundle inviter, PlayerComponentBundle invited, GroupInvitation invitation)
    {
        if (inviter.GroupRequestCharacterIds.TryGetValue(invited.CharacterId, out var previous))
        {
            invitation.OpenQuestions += previous.OpenQuestions;
        }

        inviter.GroupRequestCharacterIds[invited.CharacterId] = invitation;
        inviter.LastGroupRequest = clock.GetCurrentInstant();
    }

    // Both answers consume the question under the same lock as registering a replacement.
    private static bool TakeAnswer(PlayerComponentBundle inviter, PlayerComponentBundle invited, GroupInvitation invitation, bool accepting)
    {
        if (!inviter.GroupRequestCharacterIds.TryGetValue(invited.CharacterId, out var current) || current != invitation)
        {
            return false;
        }

        var firstAnswer = !invitation.Answered;
        invitation.Answered = true;
        if (--invitation.OpenQuestions == 0)
        {
            inviter.GroupRequestCharacterIds.TryRemove(invited.CharacterId, out _);
        }

        return (!accepting || firstAnswer && invitation.StillAppliesTo(inviter, invited)) && !BlockedEitherWay(inviter, invited);
    }

    private static bool BlockedEitherWay(PlayerComponentBundle inviter, PlayerComponentBundle invited) =>
        inviter.Blacklist?.Any(s => s.CharacterId == invited.CharacterId) == true
        || invited.Blacklist?.Any(s => s.CharacterId == inviter.CharacterId) == true;

    public async Task<GroupAcceptResult> AcceptAsync(PlayerComponentBundle invited, PlayerComponentBundle inviter)
    {
        // Either of them can have started something since the invite.
        if (BusyRefusal(invited, inviter) is { } busy)
        {
            await invited.SendPacketAsync(I18NPackets.Infoi(busy));
            return new GroupAcceptResult(GroupAcceptOutcome.Ignored);
        }

        if (!inviter.GroupRequestCharacterIds.TryGetValue(invited.CharacterId, out var invitation))
        {
            await invited.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.YouCanNoLongerAccept));
            return new GroupAcceptResult(GroupAcceptOutcome.Ignored);
        }

        // The inviter can stand on another map and may be the one who joins, so the handler gives its own map back
        // for the change: a map's work may not write another map's player.
        var result = await MapExecutor.StepAwayAsync(() => JoinAsync(invited, inviter, invitation));
        switch (result.Outcome)
        {
            case GroupAcceptOutcome.GroupFull:
                await invited.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.GroupIsFull));
                await inviter.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.GroupIsFull));
                return result;
            case GroupAcceptOutcome.Ignored:
                await invited.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.YouCanNoLongerAccept));
                return result;
        }

        if (result.Joiner is { } joiner)
        {
            await groupLootService.WelcomeAsync(joiner, result.Outcome == GroupAcceptOutcome.Formed, inviter);
        }

        var group = invited.Group;
        await group.MemberIdsInJoiningOrder.Select(sessionRegistry.GetSessionByCharacterId).OfType<ClientSession>()
            .ForEachPlayerAsync((_, member) => member.SendPartyPanelAsync());
        await arenaBoard.RefreshAsync(group.MembersInJoiningOrder);

        // The members can stand on different maps, and whoever is near one of them sees them grouped.
        foreach (var map in group.MembersInJoiningOrder.Where(member => !member.HasLeft).Select(member => member.MapInstance).Distinct().ToList())
        {
            await map.SendPacketAsync(group.GeneratePidx(invited));
        }

        return result;
    }

    public async Task DeclineAsync(PlayerComponentBundle invited, PlayerComponentBundle inviter)
    {
        if (!inviter.GroupRequestCharacterIds.TryGetValue(invited.CharacterId, out var invitation))
        {
            RequestInProgress.Settle();
            return;
        }

        using (await Group.MembershipLock.AcquireAsync())
        {
            if (!TakeAnswer(inviter, invited, invitation, accepting: false))
            {
                RequestInProgress.Settle();
                return;
            }
        }

        await inviter.SendPacketAsync(inviter.GenerateSayi2(SayColorType.Yellow, Game18NConstString.GroupInviteRejected, 1, invited.Name ?? ""));
    }

    private async Task<GroupAcceptResult> JoinAsync(PlayerComponentBundle invited, PlayerComponentBundle inviter, GroupInvitation invitation)
    {
        // A list still loading can need the hub. Never wait for it under the membership lock.
        var blocked = (inviter.Blacklist == null || invited.Blacklist == null)
            && await blacklistCache.IsBlacklistedEitherWayAsync(inviter.CharacterId, invited.CharacterId);

        // Accepts are taken one at a time across the server: the checks below read two groups and
        // the joins write them, so two accepts at once could both take the last place, or both
        // pull the same leader into a group of their own.
        using (await Group.MembershipLock.AcquireAsync())
        {
            if (!TakeAnswer(inviter, invited, invitation, accepting: true) || blocked)
            {
                return new GroupAcceptResult(GroupAcceptOutcome.Ignored);
            }

            // Asked again under the lock: either can have started something, or be on the way out.
            if (BusyRefusal(invited, inviter) != null || IsLeaving(invited) || IsLeaving(inviter))
            {
                return new GroupAcceptResult(GroupAcceptOutcome.Ignored);
            }

            if (invited.Group.Count > 1 && inviter.Group.Count > 1 || AreEnemies(invited, inviter))
            {
                return new GroupAcceptResult(GroupAcceptOutcome.Ignored);
            }

            if (invited.Group.IsGroupFull || inviter.Group.IsGroupFull)
            {
                return new GroupAcceptResult(GroupAcceptOutcome.GroupFull);
            }

            if (invited.Group.Count > 1)
            {
                inviter.JoinGroup(invited.Group);
                return Registered(new GroupAcceptResult(GroupAcceptOutcome.Joined, inviter), invited.Group);
            }

            if (inviter.Group.Count > 1)
            {
                invited.JoinGroup(inviter.Group);
                return Registered(new GroupAcceptResult(GroupAcceptOutcome.Joined, invited), inviter.Group);
            }

            // The inviter keeps the same group, so others invited while solo can still join it.
            inviter.Group.GroupId = groupIdService.GetNextId();
            invited.JoinGroup(inviter.Group);
            return Registered(new GroupAcceptResult(GroupAcceptOutcome.Formed, invited), inviter.Group);
        }
    }

    private GroupAcceptResult Registered(GroupAcceptResult result, Group group)
    {
        groupIdService.Items[group.GroupId] = group;
        return result;
    }

    // The line is for the one who acts, whichever of the two is busy.
    private Game18NConstString? BusyRefusal(PlayerComponentBundle acting, PlayerComponentBundle other) =>
        (engagements.RefusalFor(acting, Undertaking.FormParty) ?? engagements.RefusalFor(other, Undertaking.BeTakenIntoParty)) is { } refusal
            ? refusal.Line ?? Game18NConstString.CannotJoinParty
            : null;

    private static bool IsLeaving(PlayerComponentBundle player) => player.HasLeft || player.IsDisconnecting;

    // In Glacernon an angel and a demon fight each other, so neither can bring the other into a party.
    private static bool AreEnemies(PlayerComponentBundle inviter, PlayerComponentBundle invited) =>
        (inviter.MapInstance is { IsAct4: true } || invited.MapInstance is { IsAct4: true })
        && inviter.Faction != FactionType.Neutral && invited.Faction != FactionType.Neutral
        && inviter.Faction != invited.Faction;
}
