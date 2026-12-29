//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.BattleService.StandingCards;

public sealed class FullBellyRule(ICardCatalog cards) : IStandingCardRule
{
    private const int FirstLimit = 25_000;
    private const int SecondLimit = 75_000;

    public bool UsesBuffIcon => true;

    public static int Limit(int tier) => tier switch
    {
        1 => FirstLimit,
        2 => SecondLimit,
        3 => 500_000,
        _ => 0
    };

    public bool Owns(short cardId) =>
        cards.GetCard(cardId)?.Trigger is CardTrigger.FullBellyI or CardTrigger.FullBellyII or CardTrigger.FullBellyIII;

    public IEnumerable<short> CardsDue(PlayerComponentBundle character, IReadOnlySet<short> held)
    {
        var trigger = character.Fullness switch
        {
            <= 0 => CardTrigger.None,
            <= FirstLimit => CardTrigger.FullBellyI,
            <= SecondLimit => CardTrigger.FullBellyII,
            _ => CardTrigger.FullBellyIII
        };
        return trigger != CardTrigger.None && cards.GetTriggeredCard(trigger) is { } card
            && (character.IsAlive || held.Contains(card.CardId)) ? [card.CardId] : [];
    }
}
