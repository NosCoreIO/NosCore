//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FairyOptionService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    // The Golden Tool: an overcharged fairy can be upgraded again.
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.FairyOverchargeRemoval)]
    public sealed class FairyOverchargeRemovalHandler(IInventoryService inventoryService)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            if (evt.FindTarget() is not { } target)
            {
                return;
            }

            if (target.ItemInstance is not WearableInstance fairy || !fairy.IsFairy())
            {
                await evt.SendMessageAsync(Game18NConstString.OnlyForOverchargedFairies);
                return;
            }

            if (!fairy.IsOvercharged)
            {
                await evt.SendMessageAsync(Game18NConstString.FairyNotOvercharged);
                return;
            }

            fairy.IsOvercharged = false;
            await evt.ClientSession.Character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            await evt.SendMessageAsync(Game18NConstString.FairyNoLongerOvercharged);
        }
    }
}
