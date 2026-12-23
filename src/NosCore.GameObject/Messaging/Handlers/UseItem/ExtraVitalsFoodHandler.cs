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
using NosCore.GameObject.Services.ExtraVitalsService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Networking;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemType(ItemType.Food)]
    public sealed class ExtraVitalsFoodHandler(IInventoryService inventoryService, ICardCatalog cardCatalog, IExtraVitalsService extraVitals)
    {
        private const int EatEffect = 203;

        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var character = evt.ClientSession.Character;
            if (!character.IsAlive
                || !await extraVitals.FillAsync(character, cardCatalog.GetItemBCards(evt.InventoryItem.ItemInstance.ItemVNum)))
            {
                return;
            }

            await character.MapInstance.SendPacketAsync(character.GenerateEff(EatEffect));
            await character.UseUpOneAsync(inventoryService, evt.InventoryItem);
        }
    }
}
