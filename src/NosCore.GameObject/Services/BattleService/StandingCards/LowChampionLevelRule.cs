//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.BattleService.StandingCards;

public sealed class LowChampionLevelRule(ICardCatalog cards) : IStandingCardRule
{
    public bool UsesBuffIcon => true;

    public bool Owns(short cardId) => cards.GetTriggeredCard(CardTrigger.LowChampionLevelCharacter)?.CardId == cardId;

    public IEnumerable<short> CardsDue(PlayerComponentBundle character, IReadOnlySet<short> held) =>
        cards.GetTriggeredCard(CardTrigger.LowChampionLevelCharacter) is { } card
        && character.HeroLevel > 0 && character.HeroLevel <= card.LastChampionLevel
        && (character.IsAlive || held.Contains(card.CardId))
            ? [card.CardId]
            : [];
}
