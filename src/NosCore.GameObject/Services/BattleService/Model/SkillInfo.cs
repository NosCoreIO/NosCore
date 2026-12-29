//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;

namespace NosCore.GameObject.Services.BattleService.Model;

// Unified skill description used by the orchestrator. Resolved once per cast, passed to
// target resolution / damage / buffs so each step stops re-reading the SkillDto.
public sealed record SkillInfo(
    short SkillVnum,
    long CastId,
    // Tenths of a second. BattleService puts in what the caster's cards leave of it, which the blow tells the clients.
    short Cooldown,
    short AttackAnimation,
    short CastEffect,
    short Effect,
    byte Type,
    TargetHitType HitType,
    byte Range,
    short TargetRange,
    byte TargetType,
    byte Element,
    short MpCost,
    IReadOnlyList<BCardDto> BCards,
    string? CellPattern = null,
    bool CellsAroundTarget = false,
    short CastAnimation = 0,
    // How long the caster winds up before the hit lands, in the steps CastTimes counts.
    short CastTime = 0,
    bool UsesSecondaryWeapon = false,
    SkillKind Kind = SkillKind.Attack,
    // The cards of a charge the caster spends on this attack.
    IReadOnlyList<BCardDto>? ChargeBCards = null,
    // Damage every blow deals as it is, neither rolled nor reduced.
    int? FixedDamage = null,
    // A blow that would kill leaves its target at 1 HP.
    bool SparesTarget = false,
    // Added to every landed blow because the caster struck from hiding.
    int AmbushDamage = 0,
    // Added to every landed blow from what the caster stored with an earlier skill.
    int StoredDamage = 0,
    // The caster was hidden when the attack started, before it was revealed.
    bool FromHiding = false,
    // A follow-up blow, such as the second basic attack of 78/31, deals this share of a normal one.
    int DamagePercent = 100,
    // Added to the attack by a combo and by what the caster's bar paid for or stands at.
    int AttackPercent = 0,
    // Share of the target's defence the caster's fuel lets this attack through.
    int DefenceIgnoredPercent = 0,
    // The caster's own card turns every enemy the skill reaches on it.
    bool ProvokesTargets = false,
    // Another skill opens this one: it is cast in a combo only.
    bool IsFollowUp = false,
    // The caster stays in the attack animation.
    bool HoldsPose = false,
    // The skill as its first blow, when a combo has changed this one.
    SkillInfo? FirstOfStreak = null)
{
    private const byte ChargeType = 4;
    public const byte DashType = 5;

    // A charge's cards make the caster's next attack stronger instead of landing when cast.
    public bool IsCharge => Type == ChargeType;

    // A dash rushes or leaps its caster to the cell its client picked.
    public bool IsDash => Type == DashType;

    public bool IsAoe => HitType is TargetHitType.SingleAoeTargetHit
                         or TargetHitType.AoeTargetHit
                         or TargetHitType.ZoneHit
                         or TargetHitType.SpecialZoneHit;

    // Whether a cast may land on more than one entity: a list of targets is only accepted for
    // such a skill. A skill counts when either its hit type or a non-zero target range says so,
    // since neither column alone is known to mark every one.
    public bool HitsSeveral => IsAoe || TargetRange > 0;

    // A strike that punishes whoever keeps their distance declares no area: it reaches as far as the skill is cast.
    public short AreaAroundCaster =>
        TargetRange == 0 && BCards.Any(b => b.Effect() == BCardEffect.BossMonstersSkillInflictDamageAfter) ? Range : TargetRange;

    // A monster's single hit with an area still strikes its target, even on a self skill.
    public bool StrikesAroundItsCaster => IsStrikeAroundCaster(SkillVnum, TargetType, HitType, TargetRange);

    public static bool IsStrikeAroundCaster(short skillVnum, byte targetType, TargetHitType hitType, short targetRange) =>
        skillVnum != 0 && targetType == SkillReach.SelfSkill
        && (hitType != TargetHitType.SingleTargetHit || targetRange == 0);

    // A targeted blow that also lands on everything within TargetRange cells of its target; 0 is the target's own cell.
    public bool SplashesAroundTarget => IsSplashAroundTarget(TargetType, HitType);

    public static bool IsSplashAroundTarget(byte targetType, TargetHitType hitType) =>
        targetType == SkillReach.TargetedSkill && hitType == TargetHitType.SingleTargetHitCombo;

    // Self-cast support for the caster's NosMate team: the caster, its owner and the owner's NosMates.
    public bool SupportsTeam => TargetType == SkillReach.SelfSkill && HitType == TargetHitType.ZoneHit;

    public bool SupportsItsSide => IsSupportForItsSide(TargetType, HitType, Kind, Range, BCards);

    // A support skill aimed at a selected character, such as Healing: it lands on a friend instead of striking.
    public bool SupportsItsTarget => TargetType == SkillReach.TargetedSkill && Kind == SkillKind.Support;

    // A monster's or NPC's self skill that only hands out cards or moves the caster: on itself, or on
    // itself and its side around it for one that reaches around the caster. A support skill never
    // strikes, whatever it reaches, and one aimed at a target but without a range lands on the caster.
    public static bool IsSupportForItsSide(byte targetType, TargetHitType hitType, SkillKind kind, byte range, IReadOnlyList<BCardDto> bCards) =>
        targetType == SkillReach.TargetedSkill && kind == SkillKind.Support && range == 0
        || targetType == SkillReach.SelfSkill
        && (kind == SkillKind.Support
            || hitType == TargetHitType.SingleAoeTargetHit
            || hitType == TargetHitType.SingleTargetHit && bCards.Count > 0
                && bCards.All(b => b.Effect() is BCardEffect.BuffChanceCausing or BCardEffect.SpecialBehaviourTeleportRandom));
}
