//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using NosCore.Algorithm.PartnerSkillMultiplierService;
using NosCore.GameObject.Ecs;
using System.Linq;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.SkillService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.BattleService;

// Characters index their skills by CastId (matches client packets). Non-player entities
// pick from the catalog's NpcMonsterSkill table and fall back to their basic attack when the
// requested cast is not in their roster.
public sealed class SkillResolver : ISkillResolver
{
    private const short BasicAttackAnimation = 11;

    private readonly ISkillCatalog _skills;
    private readonly INpcCombatCatalog _catalog;
    private readonly ICardCatalog _cards;
    private readonly IPartnerSkillMultiplierService _partnerSkillMultiplier;

    public SkillResolver(ISkillCatalog skills, INpcCombatCatalog catalog, ICardCatalog cards,
        IPartnerSkillMultiplierService partnerSkillMultiplier)
    {
        _skills = skills;
        _catalog = catalog;
        _cards = cards;
        _partnerSkillMultiplier = partnerSkillMultiplier;
    }

    public SkillInfo? Resolve(IAliveEntity caster, long castId)
    {
        return caster switch
        {
            PlayerComponentBundle character => ResolveCharacter(character, castId),
            INonPlayableEntity npc => ResolveNpc(npc, castId),
            _ => null,
        };
    }

    // Cards 2000-3999 come in families of seven, one per partner skill rank from F to S, and a skill names the
    // F card: the client shows card + rank - 1 in a partner skill's tooltip, and that is the card the cast causes.
    private const int FirstRankedCard = 2000;
    private const int LastRankedCard = 3999;

    public SkillInfo Describe(SkillDto skill, SpPartnerRank rank) =>
        BuildInfo(skill, null, skill.CastId, AtRank(_catalog.GetSkillBCards(skill.SkillVNum), rank));

    // A partner skill's level-scaled values scale with its rank instead of a level, as its tooltip shows them.
    private IReadOnlyList<BCardDto> AtRank(IReadOnlyList<BCardDto> bCards, SpPartnerRank rank)
    {
        if (rank is < SpPartnerRank.F or > SpPartnerRank.S || !bCards.Any(b => IsRanked(b) || IsRankScaled(b)))
        {
            return bCards;
        }

        var offset = (int)rank - (int)SpPartnerRank.F;
        var tenths = (int)Math.Round(_partnerSkillMultiplier.GetMultiplier((byte)rank) * 10);
        return bCards.Select(b =>
            IsRanked(b) ? Copy(b, b.FirstData, b.SecondData + offset, b.IsLevelScaled)
            : IsRankScaled(b) ? Copy(b, ScaleByRank(b.FirstData, IsFirstRankScaled(b)), ScaleByRank(b.SecondData, b.IsSecondLevelScaled),
                b.IsLevelScaled && b.IsLevelDivided)
            : b).ToList();

        int ScaleByRank(int value, bool scaled) => scaled ? value * tenths / 10 : value;
    }

    private static BCardDto Copy(BCardDto bCard, int firstData, int secondData, bool isLevelScaled) => new()
    {
        BCardId = bCard.BCardId,
        SkillVNum = bCard.SkillVNum,
        Type = bCard.Type,
        SubType = bCard.SubType,
        FirstData = firstData,
        SecondData = secondData,
        ThirdData = bCard.ThirdData,
        CastType = bCard.CastType,
        IsLevelScaled = isLevelScaled,
        IsLevelDivided = bCard.IsLevelDivided,
        AppliesToCaster = bCard.AppliesToCaster,
        Chance = bCard.Chance,
        IsSideEffect = bCard.IsSideEffect,
        Slot = bCard.Slot,
        Recipient = bCard.Recipient
    };

    private static bool IsRanked(BCardDto bCard) =>
        bCard.Effect().NamesCard() && bCard.SecondData is >= FirstRankedCard and <= LastRankedCard;

    private static bool IsRankScaled(BCardDto bCard) => IsFirstRankScaled(bCard) || bCard.IsSecondLevelScaled;

    private static bool IsFirstRankScaled(BCardDto bCard) => bCard.IsLevelScaled && !bCard.IsLevelDivided;

    private SkillInfo? ResolveCharacter(PlayerComponentBundle character, long castId)
    {
        // The same skill family can have multiple upgrades; client sends the base CastId
        // and the server picks the highest-tier version the character owns.
        var match = FindLearned(character, castId);
        if (match?.Skill == null) return null;

        var upgrades = character.UpgradesOf(match.Skill);
        var (range, targetRange) = match.Skill.ReachWith(upgrades);
        return BuildInfo(match.Skill, upgrades.FirstOrDefault(s => s.Effect > 0), castId, WithUpgrades(match.Skill, upgrades)) with
        {
            Range = range,
            TargetRange = targetRange,
            Element = upgrades.LastOrDefault(s => s.Element != 0)?.Element ?? match.Skill.Element,
        };
    }

    // Every learned upgrade adds its effects to the skill's own, except that a card it causes takes the
    // place of the same card, or one of the same card group, that the skill already causes.
    private IReadOnlyList<BCardDto> WithUpgrades(SkillDto skill, IReadOnlyList<SkillDto> upgrades)
    {
        var bCards = _catalog.GetSkillBCards(skill.SkillVNum);
        if (upgrades.Count == 0)
        {
            return bCards;
        }

        var merged = new List<BCardDto>(bCards);
        foreach (var upgrade in upgrades)
        {
            foreach (var bCard in _catalog.GetSkillBCards(upgrade.SkillVNum))
            {
                merged.RemoveAll(earlier => Replaces(bCard, earlier));
                merged.Add(bCard);
            }
        }

        return merged;
    }

    private bool Replaces(BCardDto bCard, BCardDto earlier)
    {
        if (bCard.Effect() != BCardEffect.BuffChanceCausing || earlier.Effect() != BCardEffect.BuffChanceCausing)
        {
            return false;
        }

        return bCard.SecondData == earlier.SecondData
            || _cards.GetCard((short)bCard.SecondData) is { GroupId: not 0 } card
            && _cards.GetCard((short)earlier.SecondData)?.GroupId == card.GroupId;
    }

    // The packet guard spends cooldown and mana on this same skill, so both must pick it the same way.
    // Upgrades are type 2. A few active skills, every class's Capture among them, carry a
    // non-zero UpgradeSkill without being one, so they are only taken when no base skill is.
    public static CharacterSkill? FindLearned(PlayerComponentBundle character, long castId)
    {
        // Class and specialist skills reuse the same cast ids (Ice Bolt and Volcano's Magma Plating are both 3),
        // so only the set the character can cast right now is searched: the specialist's while transformed,
        // the class's otherwise.
        var transformed = character.UseSp;
        var owned = character.Skills?.Values
            .Where(s => s.Skill != null && !s.Skill.IsPassive() && s.Skill.CastId == castId
                && s.Skill.IsSpecialist() == transformed)
            .ToList();
        if (owned == null) return null;
        return owned.FirstOrDefault(s => s.Skill.UpgradeSkill == 0)
            ?? owned.FirstOrDefault(s => s.Skill.SkillType != 2);
    }

    private SkillInfo? ResolveNpc(INonPlayableEntity npc, long castId)
    {
        var mob = npc.NpcMonster;
        if (mob == null) return null;

        var resolvedSkill = ResolveNpcSkill(mob, castId);
        return resolvedSkill != null
            ? BuildInfo(resolvedSkill, null, castId, _catalog.GetSkillBCards(resolvedSkill.SkillVNum))
            : BasicAttack(mob);
    }

    public SkillInfo? ResolveBasic(IAliveEntity caster) =>
        caster is INonPlayableEntity { NpcMonster: { } mob } ? BasicAttack(mob) : null;

    // A basic attack is no skill: its reach and cooldown are the monster's own, it carries no
    // cards, and BasicSkill is only the effect its hit plays.
    private static SkillInfo BasicAttack(NpcMonsterDto mob)
    {
        return new SkillInfo(
            SkillVnum: 0,
            CastId: 0,
            Cooldown: mob.BasicCooldown,
            AttackAnimation: BasicAttackAnimation,
            CastEffect: 0,
            Effect: mob.BasicSkill,
            Type: mob.AttackClass,
            HitType: TargetHitType.SingleTargetHit,
            Range: mob.BasicRange,
            TargetRange: mob.BasicArea,
            TargetType: 1,
            Element: mob.Element,
            MpCost: 0,
            BCards: System.Array.Empty<BCardDto>());
    }

    private SkillDto? ResolveNpcSkill(NpcMonsterDto mob, long castId)
    {
        foreach (var sk in _catalog.GetSkills(mob.NpcMonsterVNum))
        {
            if (_skills.GetSkill(sk.SkillVNum) is { } s && (s.CastId == castId || castId == 0))
            {
                return s;
            }
        }
        return null;
    }

    private SkillInfo BuildInfo(SkillDto main, SkillDto? upgrade, long castId, IReadOnlyList<BCardDto> bCards)
    {
        return new SkillInfo(
            SkillVnum: main.SkillVNum,
            CastId: castId,
            Cooldown: main.Cooldown,
            AttackAnimation: main.AttackAnimation,
            CastEffect: upgrade?.CastEffect ?? main.CastEffect,
            Effect: upgrade?.Effect ?? main.Effect,
            Type: main.Type,
            HitType: (TargetHitType)main.HitType,
            Range: main.Range,
            TargetRange: main.TargetRange,
            TargetType: main.TargetType,
            Element: main.Element,
            MpCost: main.MpCost,
            BCards: bCards,
            CellPattern: main.CellPattern,
            CellsAroundTarget: main.CellsAroundTarget,
            CastAnimation: main.CastAnimation,
            CastTime: main.CastTime,
            UsesSecondaryWeapon: main.UsesSecondaryWeapon,
            Kind: main.Kind,
            ProvokesTargets: bCards.Any(IsProvocation),
            IsFollowUp: _catalog.IsFollowUpSkill(main.SkillVNum),
            HoldsPose: main.HoldsPose);
    }

    // Type 63 subtype 1 sits on the card the caster gives itself, not on a card of the enemies.
    private bool IsProvocation(BCardDto bCard) => bCard.AppliesToCaster && bCard.Effect() == BCardEffect.BuffChanceCausing
        && _cards.GetCardBCards((short)bCard.SecondData).Any(b => b.Effect() == BCardEffect.FocusEnemyAttentionSkillFocusEnemyAttention);
}
