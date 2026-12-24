//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Networking;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.BuffPotions)]
    [OnItemEffect(ItemEffectType.EreniasBlessing)]
    public sealed class BuffPotionHandler(IInventoryService inventoryService, IBuffService buffService, ICardCatalog cardCatalog)
    {
        private const int DrinkEffect = 203;

        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            var session = evt.ClientSession;
            var character = session.Character;
            if (!character.IsAlive)
            {
                return;
            }

            await character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            await buffService.InflictCardsAsync(character, character, cardCatalog.GetItemBCards(item.VNum));
            if (item.Effect == ItemEffectType.BuffPotions)
            {
                await character.MapInstance.SendPacketAsync(character.GenerateEff(DrinkEffect));
            }
        }
    }
}
