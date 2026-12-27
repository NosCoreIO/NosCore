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
using NosCore.GameObject.Services.TalentArenaService;
using NosCore.Networking;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Services.GroupService;

public sealed class GroupInviteService(IClock clock, IBlacklistCacheService blacklistCache, IIdService<Group> groupIdService,
        ISessionRegistry sessionRegistry, IGroupLootService groupLootService, ITalentArenaService talentArena,
        IArenaBoardService arenaBoard)
    : IGroupInviteService, ISingletonService
{
    public static readonly Duration InviteLifetime = Duration.FromSeconds(30);

    public static readonly Duration InviteCooldown = Duration.FromSeconds(5);

    public async Task<GroupInviteRefusal?> CanInviteAsync(PlayerComponentBundle inviter, PlayerComponentBundle invited)
    {
        if (inviter.Group.Type != GroupType.Group)
        {
            return new GroupInviteRefusal(Game18NConstString.CantPartyAsTeamMember);
        }

        if (invited.Group.Type != GroupType.Group)
        {
            return new GroupInviteRefusal(Game18NConstString.PlayerIsRaidMember);
        }

        if (inviter.Group.Count > 1 && inviter.Group == invited.Group)
        {
            return new GroupInviteRefusal(Game18NConstString.AlreadyInGroup);
        }

        if (inviter.Shop != null)
        {
            return new GroupInviteRefusal(Game18NConstString.CannotBeMemberWhileShop);
        }

        if (invited.Shop != null)
        {
            return new GroupInviteRefusal(Game18NConstString.CannotAcceptCharacterWhileShop);
        }

        if (ArenaRefusal(inviter) is { } arenaRefusal)
        {
            return new GroupInviteRefusal(arenaRefusal);
        }

        if (ArenaRefusal(invited) != null)
        {
            return new GroupInviteRefusal(Game18NConstString.CannotJoinParty);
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

        RegisterInvite(inviter, invited.CharacterId);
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

    public void RegisterInvite(PlayerComponentBundle inviter, long invitedId)
    {
        var now = clock.GetCurrentInstant();
        inviter.GroupRequestCharacterIds[invitedId] = now;
        inviter.LastGroupRequest = now;
    }

    private bool TakeInvite(PlayerComponentBundle inviter, long invitedId) =>
        inviter.GroupRequestCharacterIds.TryRemove(invitedId, out var invitedAt)
        && clock.GetCurrentInstant() - invitedAt <= InviteLifetime;

    public async Task<GroupAcceptResult> AcceptAsync(PlayerComponentBundle invited, PlayerComponentBundle inviter)
    {
        if (invited.Shop != null || inviter.Shop != null)
        {
            await invited.SendPacketAsync(I18NPackets.Infoi(invited.Shop != null
                ? Game18NConstString.CannotBeMemberWhileShop
                : Game18NConstString.CannotAcceptCharacterWhileShop));
            return new GroupAcceptResult(GroupAcceptOutcome.Ignored);
        }

        // Either of them can have registered since the invite.
        if ((ArenaRefusal(invited) ?? (ArenaRefusal(inviter) != null ? Game18NConstString.CannotJoinParty : null)) is { } arenaRefusal)
        {
            await invited.SendPacketAsync(I18NPackets.Infoi(arenaRefusal));
            return new GroupAcceptResult(GroupAcceptOutcome.Ignored);
        }

        // The inviter can stand on another map and may be the one who joins, so the handler gives its own map back
        // for the change: a map's work may not write another map's player.
        var result = await MapExecutor.StepAwayAsync(() => JoinAsync(invited, inviter));
        switch (result.Outcome)
        {
            case GroupAcceptOutcome.GroupFull:
                await invited.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.GroupIsFull));
                await inviter.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.GroupIsFull));
                return result;
            case GroupAcceptOutcome.Ignored:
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

        await invited.MapInstance.SendPacketAsync(group.GeneratePidx(invited));
        return result;
    }

    public async Task DeclineAsync(PlayerComponentBundle invited, PlayerComponentBundle inviter)
    {
        if (TakeInvite(inviter, invited.CharacterId))
        {
            await inviter.SendPacketAsync(inviter.GenerateSayi2(SayColorType.Yellow, Game18NConstString.GroupInviteRejected, 1, invited.Name ?? ""));
        }
    }

    private async Task<GroupAcceptResult> JoinAsync(PlayerComponentBundle invited, PlayerComponentBundle inviter)
    {
        // Accepts are taken one at a time across the server: the checks below read two groups and
        // the joins write them, so two accepts at once could both take the last place, or both
        // pull the same leader into a group of their own.
        using (await Group.MembershipLock.AcquireAsync())
        {
            if (!TakeInvite(inviter, invited.CharacterId))
            {
                return new GroupAcceptResult(GroupAcceptOutcome.Ignored);
            }

            // Either of them can have opened or joined a raid team, or be on the way out, since the invite.
            if (invited.Group.Type != GroupType.Group || inviter.Group.Type != GroupType.Group
                || IsLeaving(invited) || IsLeaving(inviter))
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

            // The one who invited holds the first place, and the first place leads.
            inviter.Group.GroupId = groupIdService.GetNextId();
            invited.JoinGroup(inviter.Group);
            invited.GroupRequestCharacterIds.Clear();
            return Registered(new GroupAcceptResult(GroupAcceptOutcome.Formed, invited), inviter.Group);
        }
    }

    private GroupAcceptResult Registered(GroupAcceptResult result, Group group)
    {
        groupIdService.Items[group.GroupId] = group;
        return result;
    }

    // The Arena of Talents puts its teams together itself, from players who registered alone.
    private Game18NConstString? ArenaRefusal(PlayerComponentBundle player) =>
        player.TalentArenaTeam != null ? Game18NConstString.NoGroupInBattle
        : talentArena.IsRegistered(player.CharacterId) ? Game18NConstString.CantPartyDuringQueue
        : null;

    private static bool IsLeaving(PlayerComponentBundle player) => player.HasLeft || player.IsDisconnecting;

    // In Glacernon an angel and a demon fight each other, so neither can bring the other into a party.
    private static bool AreEnemies(PlayerComponentBundle inviter, PlayerComponentBundle invited) =>
        (inviter.MapInstance is { IsAct4: true } || invited.MapInstance is { IsAct4: true })
        && inviter.Faction != FactionType.Neutral && invited.Faction != FactionType.Neutral
        && inviter.Faction != invited.Faction;
}
