//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.ServerPackets.Chats;
using NodaTime;

namespace NosCore.GameObject.Ecs.Extensions;

public static class PlayerChatExtensions
{
    public static BubblePacket GenerateBubble(this PlayerComponentBundle player, string message) => new()
    {
        CharacterId = player.VisualId,
        Message = message
    };

    // The bubble is only relayed while it lasts; one that stops being relayed fades in the client.
    public static BubblePacket? GenerateActiveBubble(this PlayerComponentBundle player, Instant now) =>
        player.SpeechBubble is { } message && player.SpeechBubbleExpiresAt > now
            ? player.GenerateBubble(message)
            : null;

    public static TalkPacket GenerateTalk(this PlayerComponentBundle player, string message)
    {
        return new TalkPacket
        {
            CharacterId = player.VisualId,
            Message = message
        };
    }
}
