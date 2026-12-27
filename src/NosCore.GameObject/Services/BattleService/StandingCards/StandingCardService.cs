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

public sealed class StandingCardService(IEnumerable<IStandingCardRule> rules, IBuffService buffs, ICardCatalog cards) : IStandingCardService, ISingletonService
{
    private readonly IStandingCardRule[] _rules = rules.ToArray();

    // Runs for every player on every map tick, and almost always finds nothing to change.
    public async Task RefreshAsync(PlayerComponentBundle character)
    {
        var held = new HashSet<short>();
        foreach (var buff in buffs.GetActiveBuffs(character))
        {
            held.Add(buff.CardId);
        }

        var due = new Dictionary<short, IStandingCardRule>();
        foreach (var rule in _rules)
        {
            foreach (var cardId in rule.CardsDue(character, held))
            {
                due.TryAdd(cardId, rule);
            }
        }

        await RemoveStaleAsync(character, held, due);
        await ApplyMissingAsync(character, held, due);
    }

    private async Task RemoveStaleAsync(PlayerComponentBundle character, HashSet<short> held,
        Dictionary<short, IStandingCardRule> due)
    {
        List<short>? stale = null;
        foreach (var cardId in held)
        {
            if (!due.ContainsKey(cardId) && IsOwned(cardId))
            {
                (stale ??= []).Add(cardId);
            }
        }

        if (stale == null)
        {
            return;
        }

        foreach (var cardId in stale)
        {
            await buffs.RemoveAsync(character, cardId);
            held.Remove(cardId);
        }
    }

    private async Task ApplyMissingAsync(PlayerComponentBundle character, HashSet<short> held,
        Dictionary<short, IStandingCardRule> due)
    {
        List<(IStandingCardRule Rule, CardDto Card)>? missing = null;
        foreach (var (cardId, rule) in due)
        {
            if (!held.Contains(cardId) && cards.GetCard(cardId) is { } card)
            {
                (missing ??= []).Add((rule, card));
            }
        }

        if (missing == null)
        {
            return;
        }

        foreach (var (rule, card) in missing.OrderByDescending(m => m.Card.Level))
        {
            if (IsOutranked(card, held))
            {
                continue;
            }

            await ApplyAsync(character, rule, card);
            held.Add(card.CardId);
        }
    }

    private bool IsOwned(short cardId)
    {
        foreach (var rule in _rules)
        {
            if (rule.Owns(cardId))
            {
                return true;
            }
        }

        return false;
    }

    // Cards of one group replace each other, so giving the weaker one back would swap the two on every pass.
    private bool IsOutranked(CardDto card, IEnumerable<short> held) =>
        card.GroupId != 0 && held.Select(cards.GetCard).Any(h => h?.GroupId == card.GroupId && h.Level >= card.Level);

    private Task ApplyAsync(PlayerComponentBundle character, IStandingCardRule rule, CardDto card)
    {
        var bCards = cards.GetCardBCards(card.CardId);
        return rule.UsesBuffIcon
            ? buffs.ApplyAsync(character, card, bCards, character)
            : buffs.ApplyPermanentAsync(character, card, bCards);
    }
}
