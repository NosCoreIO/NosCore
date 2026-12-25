//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MailService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;

namespace NosCore.GameObject.Services.InventoryService
{
    public class ItemDeliveryService(IInventoryService inventoryService, IParcelPostService parcelPost,
        IOptions<WorldConfiguration> worldConfiguration)
        : IItemDeliveryService
    {
        public Task<DeliveryResult> DeliverAsync(PlayerComponentBundle player, IItemInstance item) =>
            DeliverAsync(player, item, ItemOverflow.Parcel);

        public async Task<DeliveryResult> DeliverAsync(PlayerComponentBundle player, IItemInstance item,
            ItemOverflow overflow, IPacket? received = null)
        {
            var amount = item.Amount;
            received ??= player.GenerateSayi(SayColorType.Green, Game18NConstString.ReceivedThisItem, 2, item.ItemVNum.ToString(), amount);
            // The last save of a leaving character may already be written, so what it gets now only reaches it by parcel.
            var leaving = player.IsDisconnecting;
            var slots = leaving ? null : inventoryService.AddItemToPocket(player, InventoryItemInstance.Create(item, player.CharacterId));
            if (slots is { Count: > 0 })
            {
                await player.SendPacketsAsync(slots.Select(s => s.GeneratePocketChange(s.Type.ToPocketType(), s.Slot)));
                await player.SendPacketAsync(received);
                return DeliveryResult.Inventory;
            }

            if (overflow == ItemOverflow.Refuse && !leaving)
            {
                await player.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotEnoughSpace));
                return DeliveryResult.Refused;
            }

            // A full parcel box refuses a player who can still make room, not one who is gone.
            if (!leaving && overflow != ItemOverflow.AlwaysParcel && !await HasParcelRoomForAsync(player, 1))
            {
                return DeliveryResult.Refused;
            }

            if (overflow == ItemOverflow.AnnouncedParcel && !leaving)
            {
                await player.SendPacketAsync(received);
            }

            await parcelPost.SendAsync(player, item, amount);
            return DeliveryResult.ParcelBox;
        }

        public async Task<bool> HasRoomForAsync(PlayerComponentBundle player, IReadOnlyCollection<IItemInstance> items)
        {
            if (player.IsDisconnecting)
            {
                return true;
            }

            var fitting = new List<IItemInstance>();
            foreach (var item in items)
            {
                if (inventoryService.HasRoomFor(player, [.. fitting, item]))
                {
                    fitting.Add(item);
                }
            }

            var parcels = items.Count - fitting.Count;
            return parcels == 0 || await HasParcelRoomForAsync(player, parcels);
        }

        private async Task<bool> HasParcelRoomForAsync(PlayerComponentBundle player, int parcels)
        {
            if (await parcelPost.CountAsync(player.CharacterId) + parcels <= worldConfiguration.Value.ParcelBoxSize)
            {
                return true;
            }

            await player.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NoSpaceForQuestReward));
            return false;
        }

        public async Task ReturnConsumedAsync(PlayerComponentBundle player, InventoryItemInstance source, short amount)
        {
            var (slot, pocket) = (source.Slot, source.Type);
            var (restored, left) = inventoryService.RestoreConsumed(player, source, amount);
            if (left > 0)
            {
                await parcelPost.SendAsync(player, source.ItemInstance, left);
            }

            await player.SendPacketAsync(player.Inventory.LoadBySlotAndType(slot, pocket)
                .GeneratePocketChange(pocket.ToPocketType(), slot));
            await player.SendPacketsAsync(restored.Where(s => s.Slot != slot || s.Type != pocket)
                .Select(s => s.GeneratePocketChange(s.Type.ToPocketType(), s.Slot)));
        }
    }
}
