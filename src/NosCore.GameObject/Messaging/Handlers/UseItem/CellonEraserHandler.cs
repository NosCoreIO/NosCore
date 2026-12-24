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
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Networking;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.CellonEraser)]
    public sealed class CellonEraserHandler(IInventoryService inventoryService, IBattleStatsProvider battleStatsProvider)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var packet = evt.Packet;
            var session = evt.ClientSession;
            var character = session.Character;
            if (packet.TargetType is not { } targetType || packet.TargetSlot is not { } targetSlot
                || character.Inventory.LoadBySlotAndType(targetSlot, targetType.ToNoscorePocketType())?.ItemInstance
                    is not WearableInstance { Item.ItemType: ItemType.Jewelery } jewel)
            {
                return;
            }

            if (jewel.EquipmentOptions is not { Count: > 0 })
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NoOptionsOnItem));
                return;
            }

            jewel.ChangeOptions([]);
            jewel.Cellon = 0;
            await character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.AllOptionsRemoved));
            if (targetType.ToNoscorePocketType() == NoscorePocketType.Wear)
            {
                await session.SendPacketAsync(character.GenerateSc(battleStatsProvider));
            }
        }
    }
}
