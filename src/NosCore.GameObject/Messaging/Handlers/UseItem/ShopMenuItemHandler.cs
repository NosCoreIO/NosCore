//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.ShopService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    // A protection scroll opens the shop menu of the shoptype list its value names; the item is
    // only spent by the upgrade that menu's window sends back. The client ignores the menu packet
    // without its last field.
    [UsedImplicitly]
    [OnItemType(ItemType.Upgrade)]
    public sealed class ShopMenuItemHandler(INpcDialogService npcDialogService, INpcServiceCatalog npcServices)
    {
        [UsedImplicitly]
        public Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            var character = evt.ClientSession.Character;
            if (item.Effect != ItemEffectType.NoEffect || item.EffectValue is <= 0 or > byte.MaxValue
                || !npcServices.OffersAny((byte)item.EffectValue) || character.InExchangeOrShop)
            {
                return Task.CompletedTask;
            }

            npcDialogService.OpenRemotely(character, NpcDialogWindow.ShopMenu, (byte)item.EffectValue, item);
            return evt.ClientSession.SendPacketAsync(new GuriPacket
            {
                Type = GuriPacketType.ShopTypeMenu,
                Argument = (uint)VisualType.Player,
                EntityId = character.VisualId,
                Value = (uint)item.EffectValue,
                SecondValue = 0,
            });
        }
    }
}
