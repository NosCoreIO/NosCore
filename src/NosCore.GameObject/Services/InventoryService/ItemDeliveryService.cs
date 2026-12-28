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
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MailService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;

namespace NosCore.GameObject.Services.InventoryService
{
    public class ItemDeliveryService(IInventoryService inventoryService, IParcelPostService parcelPost,
        IOptions<WorldConfiguration> worldConfiguration)
        : IItemDeliveryService
    {
        public Task GiveAsync(PlayerComponentBundle player, IItemInstance item) => GiveAsync(player, item, Received(player, item));

        public Task GiveAsync(PlayerComponentBundle player, IItemInstance item, IPacket? line) =>
            GiveAsync(player, item, line, null);

        public Task RefundEntryAsync(PlayerComponentBundle player, IItemInstance item) =>
            GiveAsync(player, item, Received(player, item), player.Inventory.TimeSpaceEntry ?? player.Inventory.RecordPayment());

        private async Task GiveAsync(PlayerComponentBundle player, IItemInstance item, IPacket? line, ItemPayment? payment)
        {
            var amount = item.Amount;
            if (await PutInBagAsync(player, item, line))
            {
                return;
            }

            try
            {
                await player.SendPacketAsync(line);
            }
            finally
            {
                if (payment == null)
                {
                    await parcelPost.SendAsync(player, item, amount);
                }
                else
                {
                    await parcelPost.RefundAsync(player, item, amount, payment);
                }
            }
        }

        public async Task<bool> OfferAsync(PlayerComponentBundle player, IItemInstance item, IPacket? line = null)
        {
            if (await PutInBagAsync(player, item, line ?? Received(player, item)))
            {
                return true;
            }

            await player.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotEnoughSpace));
            return false;
        }

        private async Task<bool> PutInBagAsync(PlayerComponentBundle player, IItemInstance item, IPacket? line)
        {
            if (IsLeaving(player)
                || inventoryService.AddItemToPocket(player, InventoryItemInstance.Create(item, player.CharacterId)) is not { Count: > 0 } slots)
            {
                return false;
            }

            await player.SendPacketsAsync(slots.Select(s => s.GeneratePocketChange(s.Type.ToPocketType(), s.Slot)));
            await player.SendPacketAsync(line);
            return true;
        }

        // The last save of a player who logs out or changes channel may already be written, so what is put in the bag is lost.
        private static bool IsLeaving(PlayerComponentBundle player) =>
            player.IsDisconnecting || player.Sender is ClientSession { Departure.HasStarted: true };

        private static SayiPacket Received(PlayerComponentBundle player, IItemInstance item) =>
            player.GenerateSayi(SayColorType.Green, Game18NConstString.ReceivedThisItem, 2, item.ItemVNum.ToString(), item.Amount);

        public async Task<bool> HasRoomForAsync(PlayerComponentBundle player, IReadOnlyCollection<IItemInstance> items)
        {
            if (IsLeaving(player))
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
            if (parcels == 0 || await parcelPost.CountAsync(player.CharacterId) + parcels <= worldConfiguration.Value.ParcelBoxSize)
            {
                return true;
            }

            await player.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NoSpaceForQuestReward));
            return false;
        }

        public async Task ReturnConsumedAsync(PlayerComponentBundle player, InventoryItemInstance source, short amount, bool paid = false)
        {
            var (slot, pocket) = (source.Slot, source.Type);
            var (restored, left) = inventoryService.RestoreConsumed(player, source, amount);
            if (left > 0)
            {
                if (paid)
                {
                    await parcelPost.SendAsync(player, source.ItemInstance, left);
                }
                else
                {
                    await parcelPost.RefundAsync(player, source.ItemInstance, left);
                }
            }

            await player.SendPacketAsync(player.Inventory.LoadBySlotAndType(slot, pocket)
                .GeneratePocketChange(pocket.ToPocketType(), slot));
            await player.SendPacketsAsync(restored.Where(s => s.Slot != slot || s.Type != pocket)
                .Select(s => s.GeneratePocketChange(s.Type.ToPocketType(), s.Slot)));
        }
    }
}
