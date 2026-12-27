//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Messaging.Events;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.BCardEffects.Pulse;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Networking;

namespace NosCore.GameObject.Services.BattleService;

// The cards a card brings in or takes away: on the bearer, on its allies, or on a skill's target,
// each turned away when the recipient resists.
public sealed class BuffReactions(IBuffService buffService, ICardCatalog cardCatalog, IRandomProvider randomProvider,
    IDebuffResistanceService debuffResistanceService, IGameEventDispatcher gameEvents, ITargetResolver targetResolver,
    BuffVitals vitals)
{
    private const int AllianceRange = 5;
    private const int NearbyAllyRange = 2;
    private const int TauntEffect = 4968;
    private const int SendBackChance = 50;

    // In the packet traces about 10 500 blows, landed or not, put 26 of a monster's own cards on a player where their
    // chances alone would give some 770, and its skills' lines for the same recipients 3 where they would give 68. Lines
    // for everyone hit land at their full chance, on the same player and from monsters of the same level. Why is unknown.
    private const int BlowsPerMonsterCard = 30;

    // Lines without an interval act once, when the card lands: the HP and MP changes of types 22, 23
    // and 37, and the 37/51 spread.
    public async Task ActOnceAsync(IAliveEntity target, BuffInstance buff)
    {
        foreach (var bCard in buff.BCards.Where(b => b.ThirdData <= 0 && IsSpread(b.Effect())))
        {
            await SpreadAsync(target, bCard, 1);
        }

        foreach (var bCard in buff.BCards.Where(b => b.ThirdData <= 0 && IsCardChance(b.Effect())))
        {
            await CauseOrRemoveCardAsync(target, buff, bCard, 1);
        }

        // Type 87 subtype 4: a bad card that may strip one of its bearer's good cards as it lands.
        foreach (var bCard in buff.BCards.Where(b => b.Effect() == BCardEffect.RemoveEnemyBuffChance && randomProvider.RollsPercent(b.FirstData)))
        {
            var good = buffService.GetActiveBuffs(target).Where(b => b.BuffType == BuffType.Good && !b.Static).ToList();
            if (good.Count > 0)
            {
                await buffService.LiftAsync(target, good[randomProvider.Next(0, good.Count)].CardId);
            }
        }

        var totals = new VitalTotals();
        long drained = 0, casterShare = 0;
        foreach (var bCard in buff.BCards.Where(b => b.ThirdData <= 0))
        {
            var effect = bCard.Effect();
            if (BCardVitals.TryGet(effect, out var vital))
            {
                totals.Add(vital, vital.AmountOnce(bCard, target, target.Level));
            }
            else if (effect == BCardEffect.RecoveryAndDamagePercentEnemyHpDrained)
            {
                drained += BattleStatsProvider.ScaleByLevel(bCard, target.Level);
                casterShare = Math.Max(casterShare, bCard.SecondData);
            }
        }

        totals.HpLoss += drained;
        var hpChange = await ChangeBarsAsync(target, totals);
        var taken = Math.Min(drained, -hpChange);
        if (taken > 0 && buff.Caster is { } caster && target.MapInstance is { } map && BuffVitals.IsOn(caster, map))
        {
            await vitals.GiveAsync(caster, (int)(taken * casterShare / 100), 0);
        }
    }

    // A skill's own HP and MP lines act once on whoever it lands on, scaled by the caster's level.
    public Task ChangeBarsBySkillAsync(IAliveEntity target, IAliveEntity caster, IReadOnlyList<BCardDto> skillBCards, bool onCaster)
    {
        var totals = new VitalTotals();
        foreach (var bCard in skillBCards.Where(b => b.AppliesToCaster == onCaster))
        {
            if (BCardVitals.TryGet(bCard.Effect(), out var vital))
            {
                totals.Add(vital, vital.AmountOnce(bCard, target, caster.Level));
            }
            else if (HealsByCasterMaxHp(bCard, target, caster))
            {
                totals.HpGain += (long)caster.MaxHp * bCard.FirstData / 100;
            }
            else if (bCard.Effect() == BCardEffect.TeamArenaBuffRestoreHpPercent)
            {
                totals.HpGain += TeamArenaHpRestore.Amount(bCard, target);
            }
            else if (bCard.Effect() == BCardEffect.TeamArenaBuffRestoreMpPercent)
            {
                totals.MpGain += TeamArenaMpRestore.Amount(bCard, target);
            }
        }

        return ChangeBarsAsync(target, totals);
    }

    private static bool HealsByCasterMaxHp(BCardDto bCard, IAliveEntity target, IAliveEntity caster) => bCard.Effect() switch
    {
        BCardEffect.SummonAndRecoverHpRegenerateFromCasterMaxHp => true,
        BCardEffect.SummonAndRecoverHpRegenerateFromCasterMaxHpNotCaster =>
            (target.VisualType, target.VisualId) != (caster.VisualType, caster.VisualId),
        _ => false,
    };

    private async Task<int> ChangeBarsAsync(IAliveEntity target, VitalTotals totals)
    {
        var (hpGain, hpLoss, mpGain, mpLoss) = (totals.HpGain, totals.HpLoss, totals.MpGain, totals.MpLoss);
        if ((hpGain == 0 && hpLoss == 0 && mpGain == 0 && mpLoss == 0) || !target.IsAlive)
        {
            return 0;
        }

        hpGain = buffService.BlocksHpRecovery(target) ? 0 : hpGain;
        hpLoss = buffService.KeepsHp(target) ? 0 : hpLoss;
        mpGain = buffService.BlocksMpRecovery(target) ? 0 : mpGain;
        mpLoss = buffService.KeepsMp(target) ? 0 : mpLoss;
        var newHp = (int)Math.Clamp(target.Hp + hpGain - hpLoss, Math.Min(1, target.Hp), target.MaxHp);
        var newMp = (int)Math.Clamp(target.Mp + mpGain - mpLoss, 0, target.MaxMp);
        var hpChange = newHp - target.Hp;
        if (hpChange == 0 && newMp == target.Mp)
        {
            return 0;
        }

        var mpRanOut = target.Mp > 0 && newMp == 0;
        target.Hp = newHp;
        target.Mp = newMp;
        await target.ShowVitalsAsync(hpChange);
        if (mpRanOut)
        {
            await gameEvents.RaiseAsync(new MpDepletedEvent(target));
        }

        return hpChange;
    }

    // A skill's line lands either on its caster or on its targets, never on both.
    public async Task RaiseLandedAsync(IAliveEntity target, IReadOnlyList<BCardDto> bCards, bool onCaster = false)
    {
        foreach (var bCard in bCards)
        {
            if (bCard.AppliesToCaster == onCaster)
            {
                await gameEvents.RaiseAsync(new BCardLandedEvent(target, bCard));
            }
        }
    }

    public async Task InflictAsync(IAliveEntity target, IAliveEntity? caster, IReadOnlyList<BCardDto> skillBCards,
        bool onCaster)
    {
        await RaiseLandedAsync(target, skillBCards, onCaster);
        short? spentCard = null;
        for (var i = 0; i < skillBCards.Count; i++)
        {
            var bCard = skillBCards[i];
            var effect = bCard.Effect();
            if (effect == BCardEffect.ArmourPiercingOnAttackWhileActive)
            {
                await InflictWhileCasterHoldsAsync(target, caster, bCard, onCaster);
                continue;
            }

            if (NeedsHeldCard(effect))
            {
                if (bCard.AppliesToCaster == onCaster && buffService.HasBuff(target, (short)bCard.FirstData))
                {
                    await ApplyUnlessResistedAsync(target, (short)bCard.SecondData, caster);
                }

                continue;
            }

            if (effect == BCardEffect.FearSkillTimesUsed)
            {
                if (bCard.AppliesToCaster == onCaster)
                {
                    await ApplyUnlessResistedAsync(target, NextStep(target, (short)bCard.SecondData), caster);
                }

                continue;
            }

            if (effect is BCardEffect.AbsorbedSpiritApplyEffectIfPresent or BCardEffect.AbsorbedSpiritApplyEffectIfNotPresent)
            {
                var needsSpirit = effect == BCardEffect.AbsorbedSpiritApplyEffectIfPresent;
                if (bCard.AppliesToCaster == onCaster && buffService.HasBuff(target, (short)bCard.ThirdData) == needsSpirit
                    && randomProvider.RollsPercent(bCard.FirstData))
                {
                    await ApplyUnlessResistedAsync(target, (short)bCard.SecondData, caster);
                    spentCard = needsSpirit ? (short)bCard.ThirdData : spentCard;
                }

                continue;
            }

            if (bCard.AppliesToCaster != onCaster
                || effect is not (BCardEffect.BuffChanceCausing or BCardEffect.BuffChanceRemoving
                    or BCardEffect.LeonaPassiveSkillOnSpWearCausing or BCardEffect.LeonaPassiveSkillOnSpWearRemoving
                    or BCardEffect.MeditationSkillSacrifice
                    or BCardEffect.TriggerOnSelfAndOwnerChance or BCardEffect.TriggerOnAllyChance
                    or BCardEffect.InflictByCurrentHpChance
                    or BCardEffect.InflictByMissingHpChance or BCardEffect.TauntSkillTauntWhenKnockdown
                    or BCardEffect.TauntSkillTauntWhenNormal or BCardEffect.SpCardUpgradeMonsterAndPlayerEffect
                    or BCardEffect.TokenSystemSpendForGuaranteedReward or BCardEffect.TokenSystemSpendForGuaranteedEffect))
            {
                continue;
            }

            if (IsHeldBack(target, caster, bCard) && randomProvider.Next(0, BlowsPerMonsterCard) != 0)
            {
                continue;
            }

            // Sacrifice's own card goes to whoever casts it: they take the blows meant for its target.
            var recipient = effect == BCardEffect.MeditationSkillSacrifice ? caster : target;
            if (recipient == null || !randomProvider.RollsPercent(Chance(bCard, effect, recipient)))
            {
                continue;
            }

            var cardId = (short)(effect == BCardEffect.SpCardUpgradeMonsterAndPlayerEffect && recipient is not PlayerComponentBundle
                ? bCard.FirstData
                : bCard.SecondData);
            if (effect is BCardEffect.BuffChanceRemoving or BCardEffect.LeonaPassiveSkillOnSpWearRemoving)
            {
                await buffService.LiftAsync(recipient, cardId);
                continue;
            }

            if (caster != null && effect is BCardEffect.TauntSkillTauntWhenKnockdown or BCardEffect.TauntSkillTauntWhenNormal)
            {
                await ShowTauntAsync(recipient, caster);
            }

            await ApplyUnlessResistedAsync(recipient, cardId, caster);
        }

        // The absorbed spirit goes last, or the line for a caster without one would act as well.
        if (spentCard is { } spirit)
        {
            await buffService.RemoveAsync(target, spirit);
        }
    }

    private static bool IsHeldBack(IAliveEntity target, IAliveEntity? caster, BCardDto bCard) =>
        caster is INonPlayableEntity and not MateComponentBundle && (caster.VisualType, caster.VisualId) != (target.VisualType, target.VisualId)
        && bCard.Recipient is BCardRecipient.Enemy or BCardRecipient.EnemiesInArea
        && bCard.Effect() == BCardEffect.BuffChanceCausing;

    private static async Task ShowTauntAsync(IAliveEntity taunted, IAliveEntity caster)
    {
        if (taunted.MapInstance is not { } map)
        {
            return;
        }

        await map.SendPacketAsync(taunted.GenerateEff(TauntEffect));
        await map.SendPacketAsync(caster.GenerateEff(TauntEffect));
    }

    // Type 118 subtype 5: whoever the attack hits receives the card in SecondData while its caster holds the card in
    // FirstData. The line's recipient column reads as the caster's, but the card is always meant for the target.
    private async Task InflictWhileCasterHoldsAsync(IAliveEntity target, IAliveEntity? caster, BCardDto bCard, bool onCaster)
    {
        if (onCaster || caster == null || ReferenceEquals(caster, target) || !buffService.HasBuff(caster, (short)bCard.FirstData))
        {
            return;
        }

        await ApplyUnlessResistedAsync(target, (short)bCard.SecondData, caster);
    }

    // Whoever the line is for receives the card in SecondData when they already hold the one in FirstData.
    private static bool NeedsHeldCard(BCardEffect effect) => effect is BCardEffect.AbsorbedSpiritTriggersWhenActive
        or BCardEffect.AbsorbedSpiritTriggersWhenActiveNegated or BCardEffect.BuffSkillBooster
        or BCardEffect.TriggerBoundByFullMoonLight;

    // Type 72 subtype 21 names the last card of its group: the first use brings the one below it, the next use the named one.
    private short NextStep(IAliveEntity bearer, short lastCardId) =>
        cardCatalog.GetWeakerCard(lastCardId) is { } first && !buffService.HoldsCardAtLeast(bearer, first.CardId) ? first.CardId : lastCardId;

    private async Task ApplyUnlessResistedAsync(IAliveEntity recipient, short cardId, IAliveEntity? caster)
    {
        var card = cardCatalog.GetCard(cardId);
        if (card == null || await ResistsAsync(recipient, card))
        {
            return;
        }

        if (caster != null && SendsBack(recipient, card, caster))
        {
            // It lands whatever its caster resists, except on a monster that takes no bad effect at all.
            if (!TakesNoBadEffect(caster))
            {
                await GiveAsync(caster, card, recipient);
            }

            return;
        }

        await GiveAsync(recipient, card, caster);
    }

    // Type 64 subtype 5: a bad effect goes back to whoever caused it. The texts give no percentage.
    private bool SendsBack(IAliveEntity recipient, CardDto card, IAliveEntity caster) =>
        card.BuffType == BuffType.Bad
        && buffService.HasEffect(recipient, BCardEffect.TauntSkillReflectBadEffect)
        && recipient.MapInstance is { } map && BuffVitals.IsOn(caster, map) && caster.IsAlive
        && (caster.VisualType, caster.VisualId) != (recipient.VisualType, recipient.VisualId)
        && randomProvider.RollsPercent(SendBackChance);

    // Type 42 subtype 51: in the packet traces a card that silences the shadow element never lands on a monster without it.
    private bool LacksTheElement(IAliveEntity target, CardDto card) =>
        target is MonsterComponentBundle { NpcMonster: { } monster } && monster.Element != (byte)ElementType.Dark
        && cardCatalog.GetCardBCards(card.CardId).Any(bCard => bCard.Effect() == BCardEffect.NoCharacteristicValueDarkElementNullified);

    private static bool TakesNoBadEffect(IAliveEntity entity) => entity is INonPlayableEntity { NpcMonster.CantDebuff: true };

    // Type 131 subtype 2: a blackout lasts FirstData seconds less, and one that has nothing left does not land.
    private Task GiveAsync(IAliveEntity recipient, CardDto card, IAliveEntity? caster)
    {
        var bCards = cardCatalog.GetCardBCards(card.CardId);
        var secondsLess = card.DebuffFamily == DebuffFamily.Blackout && card.Duration > 0
            ? buffService.GetActiveBuffs(recipient).SelectMany(buff => buff.BCards)
                .Where(bCard => bCard.Effect() == BCardEffect.DurationReducedOnBlackout).Sum(bCard => bCard.FirstData)
            : 0;
        if (secondsLess <= 0)
        {
            return buffService.ApplyAsync(recipient, card, bCards, caster);
        }

        var left = card.Duration * 100 - secondsLess * 1000;
        return left > 0 ? buffService.ApplyAsync(recipient, card, bCards, caster, left) : Task.CompletedTask;
    }

    public static bool IsSpread(BCardEffect effect) => effect is BCardEffect.ApplyToAllianceChance
        or BCardEffect.RemoveFromAllianceChance or BCardEffect.ApplyToNearbyAllyChance or BCardEffect.RemoveFromNearbyAllyChance
        or BCardEffect.SpecialBehaviourInflictOnTeam;

    // Type 86 subtypes 2 and 5: each ally within 5 cells, or one ally within 2 cells, rolls to receive or
    // lose the named card. Type 46 subtype 31: every ally within FirstData cells receives it.
    public async Task SpreadAsync(IAliveEntity bearer, BCardDto bCard, long times)
    {
        var effect = bCard.Effect();
        var inflictsOnTeam = effect == BCardEffect.SpecialBehaviourInflictOnTeam;
        var toAll = inflictsOnTeam || effect is BCardEffect.ApplyToAllianceChance or BCardEffect.RemoveFromAllianceChance;
        if (!bearer.IsAlive || bearer.MapInstance is not { } map
            || cardCatalog.GetCard((short)bCard.SecondData) is not { } card)
        {
            return;
        }

        var allies = targetResolver.ResolveAlliesAround(bearer, map,
            inflictsOnTeam ? bCard.FirstData : toAll ? AllianceRange : NearbyAllyRange);
        if (allies.Count == 0)
        {
            return;
        }

        for (var interval = 0; interval < times; interval++)
        {
            var reached = toAll ? allies : [allies[randomProvider.Next(0, allies.Count)]];
            foreach (var ally in reached)
            {
                if (!inflictsOnTeam && !randomProvider.RollsPercent(bCard.FirstData))
                {
                    continue;
                }

                if (inflictsOnTeam || effect is BCardEffect.ApplyToAllianceChance or BCardEffect.ApplyToNearbyAllyChance)
                {
                    // A card that spreads itself skips its holders, or it would bounce back for ever.
                    var spreadsItself = bCard.CardId == card.CardId;
                    if (!(spreadsItself && buffService.HasBuff(ally, card.CardId)) && !await ResistsAsync(ally, card))
                    {
                        await GiveAsync(ally, card, bearer);
                    }
                }
                else
                {
                    await buffService.LiftAsync(ally, card.CardId);
                }
            }
        }
    }

    public static bool IsCardChance(BCardEffect effect) => effect is BCardEffect.BuffChanceCausing or BCardEffect.BuffChanceRemoving;

    // Type 25 subtypes 1 and 3 on a card: its bearer rolls to receive or lose the named card. A card never names itself.
    public async Task CauseOrRemoveCardAsync(IAliveEntity bearer, BuffInstance source, BCardDto bCard, long times)
    {
        var cardId = (short)bCard.SecondData;
        if (cardId == source.CardId)
        {
            return;
        }

        for (var interval = 0; interval < times && bearer.IsAlive; interval++)
        {
            if (!randomProvider.RollsPercent(bCard.FirstData))
            {
                continue;
            }

            if (bCard.Effect() == BCardEffect.BuffChanceRemoving)
            {
                await buffService.LiftAsync(bearer, cardId);
                continue;
            }

            if (cardCatalog.GetCard(cardId) is { } card && !await ResistsAsync(bearer, card))
            {
                await GiveAsync(bearer, card, source.Caster);
            }
        }
    }

    public async Task<bool> ResistsAsync(IAliveEntity target, CardDto card)
    {
        var resists = await TurnsAwayAsync(target, card);
        if (resists && card.BuffType == BuffType.Bad && target is PlayerComponentBundle player)
        {
            await player.SendPacketAsync(player.GenerateSayi(SayColorType.WhiteTimeout, Game18NConstString.ImmunitizedAgainstEffect));
        }

        return resists;
    }

    private async Task<bool> TurnsAwayAsync(IAliveEntity target, CardDto card)
    {
        if (card.BuffType == BuffType.Good)
        {
            return buffService.GetActiveBuffs(target).SelectMany(buff => buff.BCards).Any(bCard =>
                bCard.Effect() is BCardEffect.NegateGoodEffect or BCardEffect.AngerSkillBlockGoodEffect
                && card.Level < bCard.SecondData && randomProvider.RollsPercent(bCard.FirstData));
        }

        if (card.BuffType != BuffType.Bad)
        {
            return false;
        }

        if (TakesNoBadEffect(target) || LacksTheElement(target, card))
        {
            return true;
        }

        if (await BlockBadEffectAsync(target, card))
        {
            return true;
        }

        var modifier = debuffResistanceService.ChanceModifier(target, card, buffService.GetActiveBuffs(target));
        return modifier < 0 && !randomProvider.RollsPercent(100 + modifier);
    }

    // Type 86 subtype 4: the card turns away FirstData bad effects up to level SecondData, then ends.
    private async Task<bool> BlockBadEffectAsync(IAliveEntity target, CardDto card)
    {
        var buffs = target.BuffState();
        if (buffs == null)
        {
            return false;
        }

        foreach (var (cardId, buff) in buffs)
        {
            var block = buff.BCards.FirstOrDefault(b => b.Effect() == BCardEffect.BlockBadEffects && card.Level <= b.SecondData);
            if (block == null || buff.BadEffectsBlocked >= block.FirstData
                || !buffs.TryUpdate(cardId, buff with { BadEffectsBlocked = buff.BadEffectsBlocked + 1 }, buff))
            {
                continue;
            }

            if (buff.BadEffectsBlocked + 1 >= block.FirstData)
            {
                await buffService.RemoveAsync(target, cardId);
            }

            return true;
        }

        return false;
    }

    // The HP-scaled ones read the target's share of HP: a skill that marks a foe close to death lands
    // more often the more HP the foe is missing.
    // Type 64 subtypes 41 and 42: a taunt lands one card on a knocked-down target (unable to move or
    // attack) and another on a target in a normal state.
    private int Chance(BCardDto bCard, BCardEffect effect, IAliveEntity recipient) => effect switch
    {
        BCardEffect.TauntSkillTauntWhenKnockdown => IsKnockedDown(recipient) ? bCard.FirstData : 0,
        BCardEffect.TauntSkillTauntWhenNormal => IsKnockedDown(recipient) ? 0 : bCard.FirstData,
        BCardEffect.InflictByCurrentHpChance when recipient.MaxHp > 0 => (int)((long)bCard.FirstData * recipient.Hp / recipient.MaxHp),
        BCardEffect.InflictByMissingHpChance when recipient.MaxHp > 0 =>
            (int)((long)bCard.FirstData * (recipient.MaxHp - recipient.Hp) / recipient.MaxHp),
        BCardEffect.InflictByCurrentHpChance or BCardEffect.InflictByMissingHpChance => 0,
        // Type 49 subtype 3 always lands: FirstData names the card a monster gets, SecondData the one a player gets.
        BCardEffect.SpCardUpgradeMonsterAndPlayerEffect => 100,
        // Only the lines the caster's tokens paid for reach this point.
        BCardEffect.TokenSystemSpendForGuaranteedReward or BCardEffect.TokenSystemSpendForGuaranteedEffect => 100,
        _ => bCard.FirstData,
    };

    private bool IsKnockedDown(IAliveEntity target) =>
        buffService.HasEffect(target, BCardEffect.MoveMovementImpossible) && buffService.HasEffect(target, BCardEffect.SpecialAttackNoAttack);
}
