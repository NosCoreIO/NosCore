//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.BattleService.StandingCards;

public sealed class SpecialistWingsRule(ICardCatalog cards) : IStandingCardRule
{
    public bool Owns(short cardId) => cards.IsGrantedBy(cardId, ItemEffectType.ChangeSpecialistWings);

    public IEnumerable<short> CardsDue(PlayerComponentBundle character, IReadOnlySet<short> held) =>
        character.UseSp && cards.GetSpecialistWingsCard(character.MorphDesign) is { } card ? [card.CardId] : [];
}
