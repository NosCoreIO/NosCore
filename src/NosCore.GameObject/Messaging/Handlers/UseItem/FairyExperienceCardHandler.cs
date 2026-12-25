//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.FairyExperienceCard)]
    [OnItemEffect(ItemEffectType.SteamDroneExperienceCard)]
    public sealed class FairyExperienceCardHandler(IInventoryService inventoryService, IExperienceProgressionService experienceProgression)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var character = evt.ClientSession.Character;
            var item = evt.InventoryItem.ItemInstance.Item;
            if (character.Inventory.LoadBySlotAndType(EquipmentType.Fairy, NoscorePocketType.Wear)?.ItemInstance is not WearableInstance fairy)
            {
                await evt.SendMessageAsync(Game18NConstString.NoFairyWithYou);
                return;
            }

            // The Steam Drones are the only champion fairies.
            if (!fairy.CanGrow || (item.Effect == ItemEffectType.SteamDroneExperienceCard && !fairy.Item.IsHeroic))
            {
                await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CantUseItem));
                return;
            }

            await character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ReceivedFairyXpFromItem, 4, item.EffectValue));
            await experienceProgression.AddExperienceAsync(character, 0, 0, 0, 0, item.EffectValue);
        }
    }
}
