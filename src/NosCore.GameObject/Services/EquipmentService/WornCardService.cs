//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Services.EquipmentService;

// Only the character's own equipment counts: the card does not come from a partner's gear.
public sealed class WornCardService(IBuffService buffService, ICardCatalog cardCatalog)
    : IWornCardService, ISingletonService
{
    public async Task RefreshAsync(PlayerComponentBundle character)
    {
        var wanted = (character.Inventory?.LoadWornBySlot() ?? [])
            .OfType<InventoryItemInstance>()
            .SelectMany(worn => cardCatalog.GetItemBCards(worn.ItemInstance.ItemVNum))
            .Where(b => b.Effect() == BCardEffect.GuaranteedBuffOnOwnerOnly)
            .Select(b => (short)b.FirstData)
            .ToHashSet();
        var held = buffService.GetActiveBuffs(character).Select(b => b.CardId).ToHashSet();

        foreach (var stale in held.Where(id => !wanted.Contains(id) && cardCatalog.IsGrantedWhileWorn(id)).ToList())
        {
            await buffService.RemoveAsync(character, stale);
        }

        foreach (var card in wanted.Where(id => !held.Contains(id)).Select(cardCatalog.GetCard).OfType<CardDto>())
        {
            await buffService.ApplyPermanentAsync(character, card, cardCatalog.GetCardBCards(card.CardId));
        }
    }
}
