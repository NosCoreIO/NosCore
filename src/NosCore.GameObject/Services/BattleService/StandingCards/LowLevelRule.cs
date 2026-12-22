//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.BattleService.StandingCards;

public sealed class LowLevelRule(ICardCatalog cards) : IStandingCardRule
{
    // Given while heroic levels are off, seen as high as level 85. No character above 85 without
    // heroic levels has been observed, so whether the card would stop there too is unknown.
    public const byte LastLevel = 85;

    public bool RunsOut => true;

    public bool Owns(short cardId) => cards.GetTriggeredCard(CardTrigger.LowLevelCharacter)?.CardId == cardId;

    public IEnumerable<short> CardsDue(PlayerComponentBundle character, IReadOnlySet<short> held) =>
        cards.GetTriggeredCard(CardTrigger.LowLevelCharacter) is { } card
        && character.Level <= LastLevel && character.HeroLevel == 0
        && (character.IsAlive || held.Contains(card.CardId))
            ? [card.CardId]
            : [];
}
