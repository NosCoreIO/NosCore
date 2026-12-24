//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.InventoryService;

public static class BagTransferServiceExtensions
{
    // For an item whose effect outlives a crash of the channel: the item is stored as used together with the effect.
    public static async Task<bool> UseUpOneAsync(this IBagTransferService bag, ClientSession session, InventoryItemInstance item,
        Func<Task<bool>> effect)
    {
        var (slot, pocket) = (item.Slot, item.Type);
        if (!await bag.TakeOutAsync(session, item, 1, effect))
        {
            return false;
        }

        await session.SendPacketAsync(session.Character.Inventory.LoadBySlotAndType(slot, pocket)
            .GeneratePocketChange(pocket.ToPocketType(), slot));
        return true;
    }
}
