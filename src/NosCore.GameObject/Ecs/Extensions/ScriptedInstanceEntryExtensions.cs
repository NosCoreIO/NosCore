//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using System;
using System.Collections.Generic;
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
        var required = entrance.Definition?.RequiredItems;
        if (required is not { Count: > 0 })
        {
            player.Inventory.TimeSpaceEntry = null;
            return;
        }

        // A save while the party waits at the entrance can already have paid for this run.
        var packets = new List<IPacket>();
        lock (player.Inventory.Gate)
        {
            foreach (var item in required)
            {
                packets.Add(player.GenerateSayi(SayColorType.Yellow, Game18NConstString.YouHaveUsed, 2, item.VNum, item.Amount));
                packets.AddRange(inventoryService.RemoveItemAmountByVNum(player, item.VNum, item.Amount));
            }

            player.Inventory.TimeSpaceEntry = player.Inventory.RecordPayment();
        }

        await player.SendPacketsAsync(packets);
    }
}
