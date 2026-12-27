//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.BCardEffects;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.BattleService;

// Gear, buffs and a monster's own cards that give a chance, on a landed hit, to put a card on the
// opponent or on oneself: FirstData is the chance, SecondData the card. Each line's effect class says
// when it rolls and on whom (OnHitTrigger). A weapon card only rolls on a hit with that weapon. A worn piece's plain
// chance to cause a card (25/11) says on whom, and the piece says when: weapons roll on the wearer's own hits,
// everything else on the hits the wearer takes.
public sealed class OnHitBuffService(IBuffService buffService, IHeldEffectService heldEffects,
        INpcCombatCatalog npcCombatCatalog, IItemCatalog itemCatalog, ICardCatalog cardCatalog, IRandomProvider random)
    : IOnHitBuffService
{
    // In the packet traces about 10 500 blows, landed or not, put 26 of these cards on a player where their chances alone
    // would give some 770. What holds the others back is unknown.
    private const int BlowsPerMonsterCardRoll = 30;

    public async Task TriggerAsync(IAliveEntity attacker, IAliveEntity defender, bool defenderKilled,
        IReadOnlyList<BCardDto> skillBCards, bool usesSecondaryWeapon, ElementType skillElement = ElementType.Neutral)
    {
        var attackerCards = heldEffects.Of(attacker);
        var defenderCards = heldEffects.Of(defender);
        if (!defenderKilled)
        {
            await InflictMonsterCardsAsync(attacker, defender, skillBCards, BCardEffect.TimeCircleSkillsCancelAllBuff);
            await RollMonsterCardsAsync(attacker, defender, skillBCards);
            await InflictAsync(defender, attacker, attackerCards, OnHitTrigger.EnemyWhenHitting,
                usesSecondaryWeapon
                    ? OnHitTrigger.EnemyWhenHittingWithSecondaryWeapon
                    : OnHitTrigger.EnemyWhenHittingWithMainWeapon);
            await InflictAsync(defender, defender, defenderCards, OnHitTrigger.SelfWhenHit);
            await SpreadWornCardsAsync(defender, defenderCards);
            if (skillElement == ElementType.Dark)
            {
                await InflictAsync(defender, defender, defenderCards, OnHitTrigger.SelfWhenHitByDarkness);
            }

            if (attacker.IsSunWolf())
            {
                await buffService.ProlongAsync(defender, BCardEffect.DrainSunWolfDurationIncreasedChance);
                await InflictAsync(defender, attacker, defenderCards, OnHitTrigger.SelfWhenHitBySunWolf);
            }
        }

        await InflictAsync(attacker, attacker, attackerCards, OnHitTrigger.SelfWhenHitting,
            usesSecondaryWeapon
                ? OnHitTrigger.SelfWhenHittingWithSecondaryWeapon
                : OnHitTrigger.SelfWhenHittingWithMainWeapon);
        await InflictMonsterSelfCardsAsync(attacker, skillBCards);
        await InflictAsync(attacker, defender, defenderCards, OnHitTrigger.AttackerWhenHit);
    }

    public async Task DodgedAsync(IAliveEntity attacker, IAliveEntity defender, IReadOnlyList<BCardDto> skillBCards)
    {
        await RollMonsterCardsAsync(attacker, defender, skillBCards);
        await InflictAsync(defender, defender, heldEffects.Of(defender), OnHitTrigger.SelfWhenDodging);
    }

    public Task AbsorbedAsync(IAliveEntity defender) =>
        cardCatalog.GetTriggeredCard(CardTrigger.BlowAbsorbed) is { } charge
            ? buffService.ApplyAsync(defender, charge, cardCatalog.GetCardBCards(charge.CardId), defender)
            : Task.CompletedTask;

    private Task RollMonsterCardsAsync(IAliveEntity attacker, IAliveEntity defender, IReadOnlyList<BCardDto> skillBCards) =>
        random.Next(0, BlowsPerMonsterCardRoll) == 0
            ? InflictMonsterCardsAsync(attacker, defender, skillBCards, BCardEffect.BuffChanceCausing)
            : Task.CompletedTask;

    // A card the skill used already rolls for is not rolled a second time.
    private Task InflictMonsterCardsAsync(IAliveEntity attacker, IAliveEntity defender, IReadOnlyList<BCardDto> skillBCards, BCardEffect effect)
    {
        if (attacker is MateComponentBundle || attacker is not INonPlayableEntity { NpcMonster: { } monster } || !defender.IsAlive)
        {
            return Task.CompletedTask;
        }

        var cards = npcCombatCatalog.GetNpcBCards(monster.NpcMonsterVNum)
            .Where(c => c.Slot == 0 && c.Recipient == BCardRecipient.Enemy
                && c.Effect() == effect
                && !skillBCards.Any(s => s.Effect() == c.Effect() && s.SecondData == c.SecondData))
            .ToList();
        return cards.Count == 0 ? Task.CompletedTask : buffService.InflictCardsAsync(defender, attacker, cards);
    }

    // A monster's own cards marked for itself, such as a Ram's chance to fly into a Rage when it attacks.
    private Task InflictMonsterSelfCardsAsync(IAliveEntity attacker, IReadOnlyList<BCardDto> skillBCards)
    {
        if (attacker is MateComponentBundle || attacker is not INonPlayableEntity { NpcMonster: { } monster } || !attacker.IsAlive)
        {
            return Task.CompletedTask;
        }

        var cards = npcCombatCatalog.GetNpcBCards(monster.NpcMonsterVNum)
            .Where(c => c.Slot == 0 && c.Recipient == BCardRecipient.Caster && c.Effect() == BCardEffect.BuffChanceCausing
                && !skillBCards.Any(s => s.AppliesToCaster && s.Effect() == BCardEffect.BuffChanceCausing && s.SecondData == c.SecondData))
            .ToList();
        return cards.Count == 0 ? Task.CompletedTask : buffService.InflictCardsAsync(attacker, attacker, cards);
    }

    private OnHitTrigger? TriggerOf(BCardDto bCard) =>
        BCardEffectDispatch.OnHitTriggerOf(bCard.Effect())
        ?? (bCard.Effect() == BCardEffect.BuffChanceCausing ? WornTriggerOf(bCard) : null);

    private OnHitTrigger? WornTriggerOf(BCardDto bCard) => (WornSlotOf(bCard), bCard.Recipient) switch
    {
        (null, _) => null,
        (EquipmentType.MainWeapon, BCardRecipient.Enemy) => OnHitTrigger.EnemyWhenHittingWithMainWeapon,
        (EquipmentType.MainWeapon, BCardRecipient.Caster) => OnHitTrigger.SelfWhenHittingWithMainWeapon,
        (EquipmentType.SecondaryWeapon, BCardRecipient.Enemy) => OnHitTrigger.EnemyWhenHittingWithSecondaryWeapon,
        (EquipmentType.SecondaryWeapon, BCardRecipient.Caster) => OnHitTrigger.SelfWhenHittingWithSecondaryWeapon,
        (_, BCardRecipient.Enemy) => OnHitTrigger.AttackerWhenHit,
        (_, BCardRecipient.Caster) => OnHitTrigger.SelfWhenHit,
        _ => null,
    };

    private EquipmentType? WornSlotOf(BCardDto bCard) =>
        bCard.ItemVNum is { } vnum && itemCatalog.GetItem(vnum) is { Type: NoscorePocketType.Equipment } item
            ? item.EquipmentSlot
            : null;

    private async Task SpreadWornCardsAsync(IAliveEntity wearer, IReadOnlyList<BCardDto> cards)
    {
        foreach (var card in cards.Where(c => c.Effect() == BCardEffect.ApplyToAllianceChance && WornSlotOf(c) is not null))
        {
            await buffService.SpreadToAlliesAsync(wearer, card);
        }
    }

    private Task InflictAsync(IAliveEntity target, IAliveEntity caster, IReadOnlyList<BCardDto> cards, params OnHitTrigger[] triggers)
    {
        var chances = cards.Where(c => TriggerOf(c) is { } trigger && triggers.Contains(trigger))
            .Select(c => new BCardDto
            {
                Type = BCardEffect.BuffChanceCausing.Type(),
                SubType = BCardEffect.BuffChanceCausing.SubType(),
                FirstData = c.FirstData,
                SecondData = c.SecondData,
            })
            .ToList();
        return chances.Count == 0 || !target.IsAlive ? Task.CompletedTask : buffService.InflictCardsAsync(target, caster, chances);
    }
}
