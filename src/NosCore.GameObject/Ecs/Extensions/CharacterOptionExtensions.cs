//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using System;

namespace NosCore.GameObject.Ecs.Extensions;

public static class CharacterOptionExtensions
{
    public static void SetOption(this PlayerComponentBundle player, GopPacketType option, bool value)
    {
        switch (option)
        {
            case GopPacketType.ExchangeBlocked: player.ExchangeBlocked = value; break;
            case GopPacketType.FriendRequestBlocked: player.FriendRequestBlocked = value; break;
            case GopPacketType.FamilyRequestBlocked: player.FamilyRequestBlocked = value; break;
            case GopPacketType.WhisperBlocked: player.WhisperBlocked = value; break;
            case GopPacketType.GroupRequestBlocked: player.GroupRequestBlocked = value; break;
            case GopPacketType.PetAutoRelive: player.PetAutoRelive = value; break;
            case GopPacketType.PartnerAutoRelive: player.PartnerAutoRelive = value; break;
            case GopPacketType.GroupSharing: player.GroupSharing = value; break;
            case GopPacketType.MouseAimLock: player.MouseAimLock = value; break;
            case GopPacketType.HeroChatBlocked: player.HeroChatBlocked = value; break;
            case GopPacketType.QuickGetUp: player.QuickGetUp = value; break;
            case GopPacketType.EmoticonsBlocked: player.EmoticonsBlocked = value; break;
            case GopPacketType.HpBlocked: player.HpBlocked = value; break;
            case GopPacketType.BuffBlocked: player.BuffBlocked = value; break;
            case GopPacketType.MinilandInviteBlocked: player.MinilandInviteBlocked = value; break;
            case GopPacketType.HatInVisible: player.HatInvisible = value; break;
            case GopPacketType.LockInterface: player.LockInterface = value; break;
            case GopPacketType.ToggleCooldown: player.ToggleCooldown = value; break;
            case GopPacketType.ToggleHp: player.ToggleHp = value; break;
            default: throw new ArgumentOutOfRangeException(nameof(option), option, null);
        }
    }
}
