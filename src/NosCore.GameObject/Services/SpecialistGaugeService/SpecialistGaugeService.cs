//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.BCardEffects.Gauge;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Groups;

namespace NosCore.GameObject.Services.SpecialistGaugeService;

public sealed class SpecialistGaugeService(IBuffService buffService, ICardCatalog cardCatalog, INpcCombatCatalog combatCatalog,
    IRandomProvider random, IGameEventDispatcher gameEvents, List<SpecialistGaugeDto> gauges, List<SpecialistGaugeTierDto> tiers) : ISpecialistGaugeService, ISingletonService
{
    private const int HiddenGauge = -1;
    private const int HighHeatingSteps = 2;
    private const int BalancedGap = 10;
    private const int HolyEnergyPerSecond = 5;
    private const int HolyEnergyField = 101;
    private static readonly Duration HolyEnergyLasts = Duration.FromSeconds(16);
    private static readonly Duration DrainInterval = Duration.FromSeconds(1);

    private readonly Dictionary<short, SpecialistGaugeDto> _gauges = gauges.ToDictionary(g => g.ItemVNum);
    private readonly ILookup<short, SpecialistGaugeTierDto> _tiers = tiers.OrderBy(t => t.Points).ToLookup(t => t.ItemVNum);

    public async Task ResetAsync(PlayerComponentBundle character)
    {
        character.GaugePoints = 0;
        character.SecondGaugePoints = 0;
        await TellRangeAsync(character);
        await (GaugeOf(character) is { } gauge
            ? ShowAsync(character, gauge)
            : character.SendPacketAsync(new FtptPacket { Type = HiddenGauge }));
        await HoldTierAsync(character, tiers);
    }

    public bool HoldsTokensFor(PlayerComponentBundle character, SkillDto skill) =>
        combatCatalog.GetSkillBCards(skill.SkillVNum)
            .Where(b => b.Effect() == BCardEffect.TokenSystemRequiresTokens)
            .All(b => b.FirstData <= character.GaugeTokens);

    public bool HasFullHolyEnergy(PlayerComponentBundle character) =>
        GaugeOf(character) is { Type: SpecialistGaugeType.HolyEnergy } gauge && character.GaugePoints >= gauge.Maximum;

    public async Task<SkillInfo> PrepareStrikeAsync(IAliveEntity caster, SkillInfo skill, IAliveEntity? helped = null)
    {
        skill = await SpendTokensAsync(caster, skill);
        if (caster is not PlayerComponentBundle character || GaugeOf(character) is not { } gauge)
        {
            return skill;
        }

        var strike = gauge.Type switch
        {
            SpecialistGaugeType.Heat => HeatStrike.Prepare(skill, character.GaugePoints, IsHighlyHeated(character)),
            SpecialistGaugeType.Gravity => GravityStrike.Prepare(skill, character.GaugePoints, character.SecondGaugePoints),
            SpecialistGaugeType.Fuel => FuelStrike.Prepare(skill, character.GaugePoints, cardCatalog),
            SpecialistGaugeType.HolyEnergy => new GaugeStrike(skill, -EnergyFromHelping(skill, helped)),
            _ => SynchronisationStrike.Prepare(skill, SynchronisationLevel.Of(character, buffService.GetActiveBuffs(character))),
        };
        await FillAsync(character, -strike.Cost, -strike.SecondCost);
        return strike.Skill;
    }

    private static int EnergyFromHelping(SkillInfo skill, IAliveEntity? helped) =>
        helped is null or MateComponentBundle
            ? 0
            : skill.BCards.Where(b => b.Effect() == BCardEffect.HolyEnergyFromLowHpTarget && helped.Hp * 100L < (long)helped.MaxHp * b.FirstData)
                .Sum(b => b.SecondData);

    public async Task DrainAsync(PlayerComponentBundle character, Instant now)
    {
        if (character.GaugePoints == 0 || GaugeOf(character) is not { Type: SpecialistGaugeType.HolyEnergy })
        {
            return;
        }

        if (!character.IsAlive)
        {
            await FillAsync(character, -character.GaugePoints);
        }
        else if (now - character.LastSkillUse >= HolyEnergyLasts && now - character.LastGaugeDrain >= DrainInterval)
        {
            character.LastGaugeDrain = now;
            await FillAsync(character, -HolyEnergyPerSecond);
        }
    }

    public bool IsHighlyHeated(PlayerComponentBundle character) =>
        GaugeOf(character) is { Type: SpecialistGaugeType.Heat } gauge
        && _tiers[gauge.ItemVNum].TakeLast(HighHeatingSteps).FirstOrDefault() is { } highHeating
        && character.GaugePoints >= highHeating.Points;

    private async Task<SkillInfo> SpendTokensAsync(IAliveEntity caster, SkillInfo skill)
    {
        if (!skill.BCards.Any(IsPaidWithTokens))
        {
            return skill;
        }

        var kept = skill.BCards.Where(b => !IsPaidWithTokens(b)).ToList();
        if (caster is not PlayerComponentBundle character || GaugeOf(character) is not { } gauge
            || !buffService.HasEffect(character, BCardEffect.TokenSystemEnhancementActive)
            || skill.BCards.Where(b => IsPaidWithTokens(b) && b.FirstData <= character.GaugeTokens)
                .Select(b => b.FirstData).DefaultIfEmpty(0).Max() is not (> 0 and var price))
        {
            return skill with { BCards = kept };
        }

        var paid = skill.BCards.Where(b => IsPaidWithTokens(b) && b.FirstData == price).ToList();
        kept.RemoveAll(b => paid.Any(p => p.Effect() != BCardEffect.AttackForSpentTokens && cardCatalog.IsInFamilyOf(b, p)));
        character.GaugePoints -= price * SpecialistGaugeComponent.PointsPerToken;
        await ShowAsync(character, gauge);
        await buffService.RemoveEffectAsync(character, BCardEffect.TokenSystemEnhancementActive);
        return skill with
        {
            BCards = [.. kept, .. paid],
            AttackPercent = skill.AttackPercent + paid.Where(b => b.Effect() == BCardEffect.AttackForSpentTokens).Sum(b => b.SecondData),
        };
    }

    public async Task<bool> BuysCooldownResetAsync(PlayerComponentBundle character, SkillDto skill)
    {
        if (GaugeOf(character) is not { Type: SpecialistGaugeType.Fuel }
            || combatCatalog.GetSkillBCards(skill.SkillVNum).FirstOrDefault(b => b.Effect() == BCardEffect.FuelPointsConsumeForCooldownReset) is not { } line
            || line.FirstData > character.GaugePoints)
        {
            return false;
        }

        await FillAsync(character, -line.FirstData);
        return random.RollsPercent(line.SecondData);
    }

    public async Task FillByCastAsync(PlayerComponentBundle character, SkillDto skill)
    {
        var (points, secondPoints) = (0, 0);
        foreach (var line in combatCatalog.GetSkillBCards(skill.SkillVNum))
        {
            var (first, second) = line.Effect() == BCardEffect.TokenSystemChanceToGainTokens
                ? (random.RollsPercent(line.FirstData) ? line.SecondData * SpecialistGaugeComponent.PointsPerToken : 0, 0)
                : GaugeFill.Points(line);
            points += first;
            secondPoints += second;
            if (line.Effect() == BCardEffect.MaxMpSpentForFuelPoints)
            {
                character.Mp = Math.Max(0, character.Mp - character.MaxMp * line.FirstData / 100);
                await character.SendPacketAsync(character.GenerateStat());
            }
        }

        if (skill.CastId == 0)
        {
            var held = buffService.GetActiveBuffs(character).SelectMany(b => b.BCards).ToList();
            points -= held.Where(b => b.Effect() == BCardEffect.SquadAndGravityGravPointsReducedPerBasicAttack).Sum(b => b.FirstData);
            secondPoints -= held.Where(b => b.Effect() == BCardEffect.SquadAndGravityAntiGravPointsReducedPerBasicAttack).Sum(b => b.FirstData);
        }

        await FillAsync(character, points, secondPoints);
    }

    public async Task FillAsync(PlayerComponentBundle character, int points, int secondPoints = 0)
    {
        if ((points == 0 && secondPoints == 0) || GaugeOf(character) is not { } gauge)
        {
            return;
        }

        var before = character.GaugePoints;
        var gaugeTiers = _tiers[gauge.ItemVNum].ToList();
        if (gauge.Type is not (SpecialistGaugeType.Gravity or SpecialistGaugeType.HolyEnergy) && gaugeTiers.Count > 0 && points > 0 && before >= gauge.Maximum)
        {
            if (buffService.HasBuff(character, gaugeTiers[^1].CardId))
            {
                return;
            }

            before = 0;
        }

        character.GaugePoints = Math.Clamp(before + points, 0, gauge.Maximum);
        character.SecondGaugePoints = Math.Clamp(character.SecondGaugePoints + secondPoints, 0, gauge.Maximum);
        await ShowAsync(character, gauge);
        await TellRangeAsync(character);
        await HoldTierAsync(character, gaugeTiers);
        if (gauge.Type == SpecialistGaugeType.Fuel && character.GaugePoints == 0)
        {
            await WeakenFuelledCardsAsync(character);
        }
    }

    private Task TellRangeAsync(PlayerComponentBundle character) =>
        buffService.GetActiveBuffs(character).SelectMany(b => b.BCards).Any(b => b.Effect() == BCardEffect.HeatPointsAttackRangeByHeatPoints)
            ? gameEvents.RaiseAsync(new AttackRangeChangedEvent(character))
            : Task.CompletedTask;

    // A card that burns fuel gives way to the weaker card of its family when the fuel runs out.
    private async Task WeakenFuelledCardsAsync(PlayerComponentBundle character)
    {
        foreach (var fuelled in buffService.GetActiveBuffs(character)
                     .Where(b => b.BCards.Any(c => c.Effect() == BCardEffect.FuelPointsSpentForDamageNegated)).ToList())
        {
            await buffService.RemoveAsync(character, fuelled.CardId);
            if (cardCatalog.GetWeakerCard(fuelled.CardId) is { } weaker)
            {
                await buffService.ApplyAsync(character, weaker, cardCatalog.GetCardBCards(weaker.CardId), character);
            }
        }
    }

    private async Task HoldTierAsync(PlayerComponentBundle character, IReadOnlyList<SpecialistGaugeTierDto> gaugeTiers)
    {
        var reached = ReachedTier(gaugeTiers, character.GaugePoints, character.SecondGaugePoints);
        foreach (var other in gaugeTiers.Where(t => t != reached
                     && (t.Side != reached?.Side || t.Points > character.GaugePoints) && buffService.HasBuff(character, t.CardId)))
        {
            await buffService.RemoveAsync(character, other.CardId);
        }

        if (reached != null && !buffService.HasBuff(character, reached.CardId) && cardCatalog.GetCard(reached.CardId) is { } card)
        {
            await buffService.ApplyAsync(character, card, cardCatalog.GetCardBCards(card.CardId), character);
        }
    }

    // The higher of the two values counts, unless both are high enough and close enough to balance out.
    private static SpecialistGaugeTierDto? ReachedTier(IReadOnlyList<SpecialistGaugeTierDto> gaugeTiers, int points, int secondPoints)
    {
        var (side, leading) = points >= secondPoints ? (SpecialistGaugeSide.First, points) : (SpecialistGaugeSide.Second, secondPoints);
        var reached = gaugeTiers.LastOrDefault(t => t.Side == side && t.Points <= leading);
        var balanced = gaugeTiers.FirstOrDefault(t => t.Side == SpecialistGaugeSide.Balanced);
        return balanced != null && reached?.Points <= balanced.Points && Math.Min(points, secondPoints) >= balanced.Points
            && Math.Abs(points - secondPoints) <= BalancedGap
            ? balanced
            : reached;
    }

    public Task EndTierAsync(PlayerComponentBundle character, short cardId) =>
        GaugeOf(character) is { Type: not (SpecialistGaugeType.Gravity or SpecialistGaugeType.HolyEnergy) } gauge && character.GaugePoints >= gauge.Maximum && _tiers[gauge.ItemVNum].LastOrDefault()?.CardId == cardId
            ? ResetAsync(character)
            : Task.CompletedTask;

    // The client drops the packet when its third field is missing, so a bar with nothing to say there sends its maximum.
    private static Task ShowAsync(PlayerComponentBundle character, SpecialistGaugeDto gauge)
    {
        var (value, second) = gauge.Type switch
        {
            SpecialistGaugeType.Gravity => (character.GaugePoints, character.SecondGaugePoints),
            SpecialistGaugeType.Heat or SpecialistGaugeType.Fuel or SpecialistGaugeType.Sharpness => (character.GaugePoints, gauge.Maximum),
            SpecialistGaugeType.HolyEnergy => (character.GaugePoints, HolyEnergyField),
            _ => (character.GaugePoints % SpecialistGaugeComponent.PointsPerToken, character.GaugeTokens),
        };
        return character.SendPacketAsync(new FtptPacket { Type = (int)gauge.Type, Value = value, Unknown = second });
    }

    private SpecialistGaugeDto? GaugeOf(PlayerComponentBundle character) =>
        character.UseSp && character.Inventory.LoadBySlotAndType(EquipmentType.Sp, NoscorePocketType.Wear)?.ItemInstance is { } card
            ? _gauges.GetValueOrDefault(card.ItemVNum)
            : null;

    private static bool IsPaidWithTokens(BCardDto bCard) => bCard.Effect() is BCardEffect.TokenSystemSpendForGuaranteedReward
        or BCardEffect.TokenSystemSpendForGuaranteedEffect or BCardEffect.AttackForSpentTokens;
}
