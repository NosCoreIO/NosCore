//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.Tests.Shared
{
    public static class InventoryPlacement
    {
        // Puts the item straight into the given pocket slot, without the stacking or slot search of AddItemToPocket.
        public static InventoryItemInstance Hold(this PlayerComponentBundle character, IItemInstance item,
            NoscorePocketType pocket, short slot)
        {
            var held = InventoryItemInstance.Create(item, character.CharacterId);
            held.Type = pocket;
            held.Slot = slot;
            character.Inventory[held.ItemInstanceId] = held;
            return held;
        }
    }
}
