//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.ApplyCard)]
    public sealed class ApplyCardHandler(IInventoryService inventoryService, IBuffService buffService, ICardCatalog cardCatalog)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            var character = evt.ClientSession.Character;
            // Item.dat names the card in the BUFF row or in the effect value; 0 there means none, though a card 0 exists.
            var granted = cardCatalog.GetItemCard(item.VNum)
                ?? (item.EffectValue > 0 ? cardCatalog.GetCard((short)item.EffectValue) : null);
            if (!character.IsAlive || granted is not { } card)
            {
                return;
            }

            await character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            await buffService.ApplyAsync(character, card, cardCatalog.GetCardBCards(card.CardId), character);
        }
    }
}
