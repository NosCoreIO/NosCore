//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Map;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Ecs.Extensions;

public static class DelayExtensions
{
    public static Task StartDelayAsync(this PlayerComponentBundle player, DelayPacket delay, object target, Instant now)
    {
        player.TrackDelay(delay.Type, delay.Delay, target, now);
        return player.SendPacketAsync(delay);
    }

    // A partner's bar is drawn over the partner's portrait, from its own packet.
    public static Task StartDelayAsync(this PlayerComponentBundle player, PdelayPacket delay, object target, Instant now)
    {
        player.TrackDelay(delay.Type, delay.Delay, target, now);
        return player.SendPacketAsync(delay);
    }

    private static void TrackDelay(this PlayerComponentBundle player, DelayPacketType type, int delay, object target, Instant now)
    {
        player.PendingDelayType = type;
        player.PendingDelayLength = Duration.FromMilliseconds(delay);
        player.PendingDelayReadyAt = now + player.PendingDelayLength;
        player.PendingDelayTarget = target;
    }

    // The client sends the bar's follow-up packet itself, so it is only honoured once the bar this
    // server started, for this same target, has run its full length without being interrupted.
    public static bool TryCompleteDelay(this PlayerComponentBundle player, DelayPacketType type, object target, Instant now)
    {
        if (player.PendingDelayType != type || !Equals(player.PendingDelayTarget, target)
            || now < player.PendingDelayReadyAt)
        {
            return false;
        }

        player.CancelDelay();
        return true;
    }

    // A step breaks a bar in progress; one pulling a map object is answered in the chat. The client ends a
    // bar it draws when its player walks, so one it completes after a step was drawn later than that step,
    // as over a slow connection. A bar on an item then only has to run its full length from the step on.
    public static Task CancelDelayByMovingAsync(this PlayerComponentBundle player, Instant now)
    {
        if (player.PendingDelayType is DelayPacketType.Locomotion or DelayPacketType.ItemInUse)
        {
            player.PendingDelayReadyAt = now + player.PendingDelayLength;
            return Task.CompletedTask;
        }

        var pulling = player.PendingDelayType == DelayPacketType.Button && player.PendingDelayTarget is MapButton
            && now < player.PendingDelayReadyAt;
        player.CancelDelay();
        return pulling
            ? player.SendPacketAsync(player.GenerateSayi(SayColorType.Red, Game18NConstString.InteractionCancelledAsYouMoved))
            : Task.CompletedTask;
    }

    // Moving, attacking or being hit breaks a bar in progress.
    public static void CancelDelay(this PlayerComponentBundle player)
    {
        player.PendingDelayType = null;
        player.PendingDelayTarget = null;
    }
}
