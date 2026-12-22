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
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    // Dropped on a weapon or armour, removes every shell option from it.
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.ShellOptionRemoval)]
    public sealed class MagicEraserHandler(IInventoryService inventoryService, IShellOptionService shellOptionService, IBattleStatsProvider battleStatsProvider)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var packet = evt.Packet;
            if (packet.TargetType is not { } targetType || packet.TargetSlot is not { } targetSlot)
            {
                return;
            }

            var session = evt.ClientSession;
            var character = session.Character;
            if (character.Inventory.LoadBySlotAndType(targetSlot, targetType.ToNoscorePocketType())?.ItemInstance
                is not WearableInstance equipment)
            {
                return;
            }

            if (equipment.Item.ItemType is not (ItemType.Weapon or ItemType.Armor))
            {
                await SendAsync(evt, Game18NConstString.YouCanOnlyRemoveArmorAndWeaponOption);
                return;
            }

            if ((await shellOptionService.LoadAsync(equipment.Id)).Count == 0)
            {
                await SendAsync(evt, Game18NConstString.NoOptionsOnItem);
                return;
            }

            await shellOptionService.ClearAsync(equipment.Id);
            equipment.EquipmentOptions = [];
            equipment.ShellRarity = null;
            equipment.ResetShellUpgrades();
            await character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            await SendAsync(evt, Game18NConstString.AllOptionsRemoved);
            if (targetType.ToNoscorePocketType() == NoscorePocketType.Wear)
            {
                await session.SendPacketAsync(character.GenerateSc(battleStatsProvider));
            }
        }

        private static Task SendAsync(ItemUsedEvent evt, Game18NConstString message) =>
            evt.ClientSession.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, message));
    }
}
