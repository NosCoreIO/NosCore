//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Algorithm.HeroExperienceService;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.BattleService.StandingCards;

public sealed class LowLevelRule(ICardCatalog cards, IHeroExperienceService heroExperienceService) : IStandingCardRule
{
    public bool UsesBuffIcon => true;

    public bool Owns(short cardId) => cards.GetTriggeredCard(CardTrigger.LowLevelCharacter)?.CardId == cardId;

    public IEnumerable<short> CardsDue(PlayerComponentBundle character, IReadOnlySet<short> held) =>
        cards.GetTriggeredCard(CardTrigger.LowLevelCharacter) is { } card
        && character.Level <= heroExperienceService.MinCharacterLevel && character.HeroLevel == 0
        && (character.IsAlive || held.Contains(card.CardId))
            ? [card.CardId]
            : [];
}
