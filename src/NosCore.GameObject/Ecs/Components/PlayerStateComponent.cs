using System;
using System.Collections.Immutable;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Ecs.Components;

public record struct PlayerStateComponent(
    AccountDto Account,
    ScriptDto? Script,
    bool IsChangingMapInstance,
    bool IsDisconnecting,
    OccupationState Occupation,
    Instant LastPortal,
    Instant LastSp,
    byte VehicleSpeed,
    short VehicleVNum,
    Instant ConnectedAt,
    string? SpeechBubble = null,
    Instant SpeechBubbleExpiresAt = default,
    Instant ReviveAskedAt = default,
    ArenaTeamType? TalentArenaTeam = null,
    bool InTalentArenaRing = false,
    RainbowBattleTeamType? RainbowBattleTeam = null,
    // Set while a Rainbow Battle player is frozen: the moment they thaw on their own.
    Instant? RainbowBattleThawsAt = null,
    int RainbowBattleKills = 0,
    // Set while the player is in a Sheep Farm raid.
    SheepFarmHunter? SheepFarm = null,
    // Set while the player is in a Bushi King Defence raid.
    BushiKingDefender? BushiKing = null,
    // Set while the player is in a Dodge Meteor raid.
    MeteorDodger? DodgeMeteor = null,
    string? Biography = null,
    // Failed attempts per time-space since login.
    ImmutableDictionary<short, short>? TimeSpaceFailures = null,
    ImmutableHashSet<short>? CompletedTimeSpaces = null,
    // The run step whose teleport question is open, until the player answers it.
    ScriptDto? OfferedScriptTeleport = null,
    // The run step whose teleport waits until the player is alive and out of any instance.
    ScriptDto? DelayedScriptTeleport = null,
    // The run step that already moved the player since login, so a repeated report of it moves nobody.
    Guid? TeleportedScriptRunId = null,
    // The run step whose rewards were handed over, so a repeated report of it gives nothing more.
    Guid? RewardedScriptRunId = null,
    // A raid won since login: the next seal used offers to invite that team again.
    bool HasWonRaid = false,
    // The Etc slot of the speaker whose message window is open: the client's answer leaves it out.
    short? OpenSpeakerSlot = null,
    Instant SpeakerReadyAt = default,
    // While a skill with a cast time winds up, the player can neither transform nor learn a skill.
    Instant CastEndsAt = default,
    // A magic wind-up can be broken by a blow; the flag says one did.
    bool MagicWindUp = false,
    bool WindUpInterrupted = false,
    // How far a player who is not alive is on the way back; meaningless while they are.
    LifeState DownState = LifeState.Fallen
);
