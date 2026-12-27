//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MateService.MateItems;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemType(ItemType.Teacher)]
    [OnItemEffect(ItemEffectType.ApplySkinPartner)]
    public sealed class MateItemHandler(IEnumerable<IMateItem> mateItems, IInventoryService inventoryService, ISessionRegistry sessionRegistry)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            var mateItem = mateItems.FirstOrDefault(m => m.Is(item));
            if (mateItem == null && item.ItemType != ItemType.Teacher)
            {
                return;
            }

            var owner = evt.ClientSession.Character;
            // The client names the mate the player has selected as the target of the item.
            if (evt.Packet.VisualType != VisualType.Npc)
            {
                await (mateItem?.RefuseTargetAsync(owner) ?? Task.CompletedTask);
                return;
            }

            if (!owner.Mates.TryGetValue(evt.Packet.VisualId, out var mate))
            {
                if (sessionRegistry.GetClientSessionsByMapInstance(owner.MapInstance.MapInstanceId)
                    .WherePlayer(p => p.Mates.ContainsKey(evt.Packet.VisualId)).Any())
                {
                    await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CannotUseOnOtherPlayersNosMates));
                }

                return;
            }

            if (mateItem == null)
            {
                return;
            }

            if (mateItem.WorksOn is { } worksOn && mate.MateType != worksOn)
            {
                await mateItem.RefuseTargetAsync(owner);
                return;
            }

            if (await mateItem.UseAsync(owner, mate, item))
            {
                await owner.UseUpOneAsync(inventoryService, evt.InventoryItem);
            }
        }
    }
}
