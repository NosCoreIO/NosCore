//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;

namespace NosCore.GameObject.Services.BattleService.StandingCards;

public sealed class StandingCardService(IEnumerable<IStandingCardRule> rules, IBuffService buffs, ICardCatalog cards,
    IVitalityService vitality, IBattleStatsProvider battleStats) : IStandingCardService, ISingletonService
{
    private readonly IStandingCardRule[] _rules = rules.ToArray();

    public async Task RefreshAsync(PlayerComponentBundle character)
    {
        var held = buffs.GetActiveBuffs(character).Select(b => b.CardId).ToHashSet();
        var due = _rules
            .SelectMany(rule => rule.CardsDue(character, held).Select(cardId => (Rule: rule, CardId: cardId)))
            .DistinctBy(d => d.CardId)
            .ToList();

        var changed = false;
        foreach (var stale in held.Where(id => _rules.Any(r => r.Owns(id)) && due.All(d => d.CardId != id)).ToList())
        {
            await buffs.RemoveAsync(character, stale);
            held.Remove(stale);
            changed = true;
        }

        foreach (var (rule, card) in due
                     .Where(d => !held.Contains(d.CardId))
                     .Select(d => (d.Rule, Card: cards.GetCard(d.CardId)))
                     .OrderByDescending(d => d.Card?.Level))
        {
            if (card == null || IsOutranked(card, held))
            {
                continue;
            }

            await ApplyAsync(character, rule, card);
            held.Add(card.CardId);
            changed = true;
        }

        if (changed)
        {
            await vitality.RefreshAndNotifyAsync(character);
            await character.SendPacketAsync(character.GenerateSc(battleStats));
        }
    }

    // Cards of one group replace each other, so giving the weaker one back would swap the two on every pass.
    private bool IsOutranked(CardDto card, IEnumerable<short> held) =>
        card.GroupId != 0 && held.Select(cards.GetCard).Any(h => h?.GroupId == card.GroupId && h.Level >= card.Level);

    private Task ApplyAsync(PlayerComponentBundle character, IStandingCardRule rule, CardDto card)
    {
        var bCards = cards.GetCardBCards(card.CardId);
        return rule.RunsOut
            ? buffs.ApplyAsync(character, card, bCards, character)
            : buffs.ApplyPermanentAsync(character, card, bCards);
    }
}
