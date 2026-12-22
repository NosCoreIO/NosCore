//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.BattleService.StandingCards;

public sealed class SpouseInGroupRule(ICardCatalog cards) : IStandingCardRule
{
    public bool Owns(short cardId) => cards.GetTriggeredCard(CardTrigger.SpouseInGroup)?.CardId == cardId;

    public IEnumerable<short> CardsDue(PlayerComponentBundle character, IReadOnlySet<short> held) =>
        character.SpouseId is { } spouseId && character.Group.IsMember(spouseId)
        && cards.GetTriggeredCard(CardTrigger.SpouseInGroup) is { } card
            ? [card.CardId]
            : [];
}
