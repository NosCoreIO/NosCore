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

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.ApplyCard)]
    public sealed class ApplyCardHandler(IBuffService buffService, ICardCatalog cardCatalog)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            var character = evt.ClientSession.Character;
            if (!character.IsAlive
                || cardCatalog.GetCard((short)item.EffectValue) is not { } card)
            {
                return;
            }

            await character.UseUpOneAsync(evt.InventoryItem);
            await buffService.ApplyAsync(character, card, cardCatalog.GetCardBCards(card.CardId), character);
        }
    }
}
