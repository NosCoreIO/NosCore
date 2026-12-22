//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.BCardEffects;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.BattleService;

// Gear, buffs and a monster's own cards that give a chance, on a landed hit, to put a card on the
// opponent or on oneself: FirstData is the chance, SecondData the card. Each line's effect class says
// when it rolls and on whom (OnHitTrigger). A weapon card only rolls on a hit with that weapon.
public sealed class OnHitBuffService(IBuffService buffService, IEquipmentStatsService equipmentStatsService,
        INpcCombatCatalog npcCombatCatalog)
    : IOnHitBuffService
{
    public async Task TriggerAsync(IAliveEntity attacker, IAliveEntity defender, bool defenderKilled,
        IReadOnlyList<BCardDto> skillBCards, bool usesSecondaryWeapon, ElementType skillElement = ElementType.Neutral)
    {
        var attackerCards = Cards(attacker);
        var defenderCards = Cards(defender);
        if (!defenderKilled)
        {
            await InflictMonsterCardsAsync(attacker, defender, skillBCards);
            await InflictAsync(defender, attacker, attackerCards, OnHitTrigger.EnemyWhenHitting,
                usesSecondaryWeapon
                    ? OnHitTrigger.EnemyWhenHittingWithSecondaryWeapon
                    : OnHitTrigger.EnemyWhenHittingWithMainWeapon);
            await InflictAsync(defender, defender, defenderCards, OnHitTrigger.SelfWhenHit);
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

        await InflictAsync(attacker, attacker, attackerCards, OnHitTrigger.SelfWhenHitting);
        await InflictMonsterSelfCardsAsync(attacker, skillBCards);
        await InflictAsync(attacker, defender, defenderCards, OnHitTrigger.AttackerWhenHit);
    }

    public Task DodgedAsync(IAliveEntity defender) =>
        InflictAsync(defender, defender, Cards(defender), OnHitTrigger.SelfWhenDodging);

    // A card the skill used already rolls for is not rolled a second time.
    private Task InflictMonsterCardsAsync(IAliveEntity attacker, IAliveEntity defender, IReadOnlyList<BCardDto> skillBCards)
    {
        if (attacker is MateComponentBundle || attacker is not INonPlayableEntity { NpcMonster: { } monster } || !defender.IsAlive)
        {
            return Task.CompletedTask;
        }

        var cards = npcCombatCatalog.GetNpcBCards(monster.NpcMonsterVNum)
            .Where(c => c.Slot == 0 && c.Recipient == BCardRecipient.Enemy && c.Effect() == BCardEffect.BuffChanceCausing
                && !skillBCards.Any(s => s.Effect() == BCardEffect.BuffChanceCausing && s.SecondData == c.SecondData))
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

    private List<BCardDto> Cards(IAliveEntity entity) =>
        buffService.GetActiveBuffs(entity).SelectMany(b => b.BCards)
            .Concat(equipmentStatsService.Resolve(entity).BCards ?? [])
            .ToList();

    private Task InflictAsync(IAliveEntity target, IAliveEntity caster, List<BCardDto> cards, params OnHitTrigger[] triggers)
    {
        var chances = cards.Where(c => BCardEffectDispatch.OnHitTriggerOf(c.Effect()) is { } trigger && triggers.Contains(trigger))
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
