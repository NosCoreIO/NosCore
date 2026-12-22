using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Ecs.Components;

public record struct PlayerFlagsComponent(
    bool ExchangeBlocked,
    bool FriendRequestBlocked,
    bool WhisperBlocked,
    bool GroupRequestBlocked,
    bool HeroChatBlocked,
    bool FamilyRequestBlocked,
    bool EmoticonsBlocked,
    bool QuickGetUp,
    bool HpBlocked,
    bool MinilandInviteBlocked,
    bool MouseAimLock,
    bool BuffBlocked,
    bool PetAutoRelive,
    bool PartnerAutoRelive,
    bool GroupSharing,
    bool HatInvisible,
    bool LockInterface,
    bool ToggleCooldown,
    bool ToggleHp,
    AuthorityType Authority,
    bool UseSp,
    bool IsVehicled,
    bool Invisible,
    bool Camouflage,
    // The c_mode morph of the costume scroll's monster look being worn, 0 when none.
    int MonsterMorph = 0);
