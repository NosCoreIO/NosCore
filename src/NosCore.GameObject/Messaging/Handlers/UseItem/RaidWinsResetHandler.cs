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
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.RaidService;
using NosCore.GameObject.Services.ScriptedInstanceService;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.RaidWinsReset)]
    public sealed class RaidWinsResetHandler(IInventoryService inventoryService, IScriptedInstanceService scriptedInstances,
        IRaidWinService raidWins)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var raids = await scriptedInstances.GetRaidsByWinsResetItemAsync(evt.InventoryItem.ItemInstance.ItemVNum);

            // A ticket that would give nothing back is kept.
            if (await raidWins.ResetWinsAsync(evt.ClientSession.Character, raids))
            {
                await evt.ClientSession.Character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            }
        }
    }
}
