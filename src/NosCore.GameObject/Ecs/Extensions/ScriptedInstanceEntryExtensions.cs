//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Ecs.Extensions;

public static class ScriptedInstanceEntryExtensions
{
    public static InstanceGift? MissingRequiredItem(this PlayerComponentBundle player, ScriptedInstance entrance) =>
        (entrance.Definition?.RequiredItems ?? [])
            .FirstOrDefault(item => player.Inventory.CountItem(item.VNum) < item.Amount);

    public static bool HasClearedRequiredTimeSpaces(this PlayerComponentBundle player, ScriptedInstance entrance) =>
        (entrance.Definition?.RequiredTimeSpaces ?? [])
            .All(id => player.CompletedTimeSpaces?.Contains(id) == true);

    public static async Task TakeRequiredItemsAsync(this PlayerComponentBundle player, IInventoryService inventoryService, ScriptedInstance entrance)
    {
        foreach (var item in entrance.Definition?.RequiredItems ?? [])
        {
            await player.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, Game18NConstString.YouHaveUsed, 2,
                item.VNum, item.Amount));
            await player.SendPacketsAsync(inventoryService.RemoveItemAmountByVNum(player, item.VNum, item.Amount));
        }

        // A save while the party waits at the entrance can already have paid for this run.
        player.Inventory.TimeSpaceEntry = entrance.Definition?.RequiredItems.Count > 0
            ? player.Inventory.RecordPayment()
            : null;
    }
}
