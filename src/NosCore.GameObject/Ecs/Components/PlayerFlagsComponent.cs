using NosCore.Packets.Enumerations;
using NosCore.GameObject.Ecs.Lifecycles;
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
    FormState Form,
    bool Invisible,
    CamouflageType Camouflage,
    // The c_mode morph of the costume scroll's monster look, meaningful in the monster form alone.
    int MonsterMorph = 0,
    // The friend list's own box: the client opens it unticked at every login, so it is never stored.
    bool RejectsFriendRequests = false);
