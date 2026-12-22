//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Services.BattleService.StandingCards;

public sealed class WornPieceRule(ICardCatalog cards) : IStandingCardRule
{
    public bool Owns(short cardId) => cards.IsGrantedWhileWorn(cardId);

    public IEnumerable<short> CardsDue(PlayerComponentBundle character, IReadOnlySet<short> held) =>
        (character.Inventory?.LoadWornBySlot() ?? [])
        .OfType<InventoryItemInstance>()
        .SelectMany(worn => cards.GetItemBCards(worn.ItemInstance.ItemVNum))
        .Where(b => b.Effect() == BCardEffect.GuaranteedBuffOnOwnerOnly)
        .Select(b => (short)b.FirstData);
}
