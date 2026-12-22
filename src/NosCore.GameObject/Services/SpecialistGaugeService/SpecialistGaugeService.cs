//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Groups;

namespace NosCore.GameObject.Services.SpecialistGaugeService;

public sealed class SpecialistGaugeService(IBuffService buffService, ICardCatalog cardCatalog, INpcCombatCatalog combatCatalog,
    IRandomProvider random, List<SpecialistGaugeDto> gauges, List<SpecialistGaugeTierDto> tiers) : ISpecialistGaugeService, ISingletonService
{
    private const int HiddenGauge = -1;

    private readonly Dictionary<short, SpecialistGaugeDto> _gauges = gauges.ToDictionary(g => g.ItemVNum);
    private readonly ILookup<short, SpecialistGaugeTierDto> _tiers = tiers.OrderBy(t => t.Points).ToLookup(t => t.ItemVNum);

    public Task ResetAsync(PlayerComponentBundle character)
    {
        character.GaugePoints = 0;
        return GaugeOf(character) is { } gauge
            ? ShowAsync(character, gauge)
            : character.SendPacketAsync(new FtptPacket { Type = HiddenGauge });
    }

    public bool HoldsTokensFor(PlayerComponentBundle character, SkillDto skill) =>
        combatCatalog.GetSkillBCards(skill.SkillVNum)
            .Where(b => b.Effect() == BCardEffect.TokenSystemRequiresTokens)
            .All(b => b.FirstData <= character.GaugeTokens);

    public async Task<SkillInfo> SpendTokensAsync(IAliveEntity caster, SkillInfo skill)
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
        kept.RemoveAll(b => paid.Any(p => Improves(p, b)));
        character.GaugePoints -= price * SpecialistGaugeComponent.PointsPerToken;
        await ShowAsync(character, gauge);
        await buffService.RemoveEffectAsync(character, BCardEffect.TokenSystemEnhancementActive);
        return skill with { BCards = [.. kept, .. paid] };
    }

    public Task FillByCastAsync(PlayerComponentBundle character, SkillDto skill) =>
        FillAsync(character, combatCatalog.GetSkillBCards(skill.SkillVNum).Sum(b => b.Effect() switch
        {
            BCardEffect.TokenSystemGaugeIncrease => b.FirstData,
            BCardEffect.TokenSystemChanceToGainTokens when random.RollsPercent(b.FirstData) =>
                b.SecondData * SpecialistGaugeComponent.PointsPerToken,
            _ => 0,
        }));

    public async Task FillAsync(PlayerComponentBundle character, int points)
    {
        if (points <= 0 || GaugeOf(character) is not { } gauge)
        {
            return;
        }

        var before = character.GaugePoints;
        var gaugeTiers = _tiers[gauge.ItemVNum].ToList();
        if (gaugeTiers.Count > 0 && before >= gauge.Maximum)
        {
            if (buffService.HasBuff(character, gaugeTiers[^1].CardId))
            {
                return;
            }

            before = 0;
        }

        var after = Math.Min(gauge.Maximum, before + points);
        character.GaugePoints = after;
        await ShowAsync(character, gauge);
        if (gaugeTiers.LastOrDefault(t => before < t.Points && t.Points <= after) is { } reached
            && cardCatalog.GetCard(reached.CardId) is { } card)
        {
            await buffService.ApplyAsync(character, card, cardCatalog.GetCardBCards(card.CardId), character);
        }
    }

    public Task EndTierAsync(PlayerComponentBundle character, short cardId) =>
        GaugeOf(character) is { } gauge && character.GaugePoints >= gauge.Maximum && _tiers[gauge.ItemVNum].LastOrDefault()?.CardId == cardId
            ? ResetAsync(character)
            : Task.CompletedTask;

    // A token bar shows what the next token still needs beside the tokens it holds.
    private static Task ShowAsync(PlayerComponentBundle character, SpecialistGaugeDto gauge) =>
        character.SendPacketAsync(new FtptPacket
        {
            Type = (int)gauge.Type,
            Value = character.GaugePoints % SpecialistGaugeComponent.PointsPerToken,
            Unknown = character.GaugeTokens,
        });

    private SpecialistGaugeDto? GaugeOf(PlayerComponentBundle character) =>
        character.UseSp && character.Inventory.LoadBySlotAndType(EquipmentType.Sp, NoscorePocketType.Wear)?.ItemInstance is { } card
            ? _gauges.GetValueOrDefault(card.ItemVNum)
            : null;

    private static bool IsPaidWithTokens(BCardDto bCard) => bCard.Effect() is BCardEffect.TokenSystemSpendForGuaranteedReward
        or BCardEffect.TokenSystemSpendForGuaranteedEffect or BCardEffect.AttackForSpentTokens;

    // The card tokens pay for is a better one of the family the skill gives anyway.
    private bool Improves(BCardDto paid, BCardDto given) =>
        paid.Effect() != BCardEffect.AttackForSpentTokens && given.Effect() == BCardEffect.BuffChanceCausing
        && given.AppliesToCaster == paid.AppliesToCaster
        && cardCatalog.GetCard((short)paid.SecondData) is { GroupId: not 0 } card
        && cardCatalog.GetCard((short)given.SecondData)?.GroupId == card.GroupId;
}
