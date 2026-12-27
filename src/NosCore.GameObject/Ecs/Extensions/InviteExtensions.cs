//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Packets.Enumerations;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Ecs.Extensions;

public enum InviteType
{
    Friend,
    Family,
    Miniland,
    TimeSpace
}

public static class InviteExtensions
{
    public static readonly Duration InviteCooldown = Duration.FromSeconds(5);

    // Records the invite when it is allowed; otherwise tells the player how long to wait.
    public static async Task<bool> TryStartInviteAsync(this PlayerComponentBundle player, InviteType type,
        long targetId, IClock clock)
    {
        var now = clock.GetCurrentInstant();
        var key = (type, targetId);
        if (player.LastInvites.TryGetValue(key, out var last))
        {
            var remaining = last + InviteCooldown - now;
            if (remaining > Duration.Zero)
            {
                await player.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CannotSendInvite, 4, (long)Math.Ceiling(remaining.TotalSeconds)));
                return false;
            }
        }

        player.LastInvites[key] = now;
        return true;
    }

    // A question one of them still has open can no longer be answered with a yes.
    public static void WithdrawInvitesWith(this PlayerComponentBundle player, PlayerComponentBundle other)
    {
        WithdrawInvites(player, other.CharacterId);
        WithdrawInvites(other, player.CharacterId);
    }

    private static void WithdrawInvites(PlayerComponentBundle inviter, long invitedId)
    {
        inviter.GroupRequestCharacterIds.TryRemove(invitedId, out _);
        inviter.FamilyRequestCharacterIds.TryRemove(invitedId, out _);
        inviter.MinilandInviteCharacterIds.TryRemove(invitedId, out _);
        inviter.TimeSpaceInviteRooms.TryRemove(invitedId, out _);
        inviter.ExchangeRequestCharacterIds.TryRemove(invitedId, out _);
        inviter.ReturnPointShareCharacterIds.TryRemove(invitedId, out _);
        if (inviter.Group.LeaderId == inviter.CharacterId)
        {
            inviter.Group.Invited.TryRemove(invitedId, out _);
        }
    }
}
