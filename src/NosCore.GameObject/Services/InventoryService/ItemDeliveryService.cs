//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NodaTime;
using NodaTime.Serialization.SystemTextJson;
using NosCore.Core.Configuration;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MailService;
using NosCore.GameObject.Services.SaveService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.InventoryService
{
    public class ItemDeliveryService(IInventoryService inventoryService, IMailHub mailHub, IClock clock, IDao<IItemInstanceDto?, Guid> itemInstanceDao,
        IDao<EquipmentOptionDto, Guid> equipmentOptionDao, IParcelRecoveryService parcelRecovery,
        ILogger<ItemDeliveryService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage,
        IOptions<WorldConfiguration> worldConfiguration, ISessionRegistry sessionRegistry, ISaveService saveService)
        : IItemDeliveryService
    {
        public Task<DeliveryResult> DeliverAsync(PlayerComponentBundle player, IItemInstance item) =>
            DeliverAsync(player, item, ItemOverflow.Parcel);

        public async Task<DeliveryResult> DeliverAsync(PlayerComponentBundle player, IItemInstance item,
            ItemOverflow overflow, IPacket? received = null)
        {
            var amount = item.Amount;
            var slots = inventoryService.AddItemToPocket(player, InventoryItemInstance.Create(item, player.CharacterId));
            if (slots is { Count: > 0 })
            {
                await player.SendPacketsAsync(slots.Select(s => s.GeneratePocketChange(s.Type.ToPocketType(), s.Slot)));
                await player.SendPacketAsync(received ?? player.GenerateSayi(SayColorType.Green,
                    Game18NConstString.ReceivedThisItem, 2, item.ItemVNum.ToString(), amount));
                return DeliveryResult.Inventory;
            }

            if (overflow == ItemOverflow.Refuse)
            {
                await player.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotEnoughSpace));
                return DeliveryResult.Refused;
            }

            var parcels = (await mailHub.GetMails(-1, player.CharacterId, false)).Count(m => m.IsReceivedParcel);
            if (parcels >= worldConfiguration.Value.ParcelBoxSize)
            {
                await player.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NoSpaceForQuestReward));
                return DeliveryResult.Refused;
            }

            await SendToParcelBoxAsync(player, item, amount);
            return DeliveryResult.ParcelBox;
        }

        public async Task ReturnConsumedAsync(PlayerComponentBundle player, InventoryItemInstance source, short amount)
        {
            var (slot, pocket) = (source.Slot, source.Type);
            var (restored, left) = inventoryService.RestoreConsumed(player, source, amount);
            if (left > 0)
            {
                await SendToParcelBoxAsync(player, source.ItemInstance, left);
            }

            await player.SendPacketAsync(player.Inventory.LoadBySlotAndType(slot, pocket)
                .GeneratePocketChange(pocket.ToPocketType(), slot));
            await player.SendPacketsAsync(restored.Where(s => s.Slot != slot || s.Type != pocket)
                .Select(s => s.GeneratePocketChange(s.Type.ToPocketType(), s.Slot)));
        }

        public Task ReturnToParcelBoxAsync(PlayerComponentBundle player, IItemInstance item, short amount) =>
            SendToParcelBoxAsync(player, item, amount);

        // The parcel carries a stored copy of the item itself, so its options and what it holds come back with it.
        private async Task SendToParcelBoxAsync(PlayerComponentBundle player, IItemInstance item, short amount)
        {
            var parcel = (IItemInstance)item.Clone();
            parcel.Id = Guid.NewGuid();
            parcel.Amount = amount;
            Exception? failure = null;
            List<EquipmentOptionDto>? options = [];
            if (parcel is WearableInstance wearable)
            {
                try
                {
                    options = ((item as WearableInstance)?.EquipmentOptions
                            ?? (await equipmentOptionDao.Where(o => o.WearableInstanceId == item.Id).ToListAsync()))
                        .Select(o => o.CopyFor(parcel.Id)).ToList();
                    wearable.EquipmentOptions = options;
                }
                catch (Exception e)
                {
                    failure = e;
                    options = null;
                }
            }

            var mail = GiftHelper.GenerateMailRequest(clock, player, player.CharacterId, parcel, null, null, null, null, false,
                null, null);
            // Once a mail was attempted without a refusal, it may have gone out, so a retry must not send another.
            var mailMayBeSent = false;
            if (options != null)
            {
                try
                {
                    if (await StoreAsync(parcel, options))
                    {
                        mailMayBeSent = true;
                        if (await mailHub.SendMailAsync(mail))
                        {
                            await SaveAsync(player);
                            return;
                        }

                        mailMayBeSent = false;
                    }
                }
                catch (Exception e)
                {
                    failure = e;
                }

                // A refused mail removes its attachment, so the copy is written again for whoever recovers it.
                var kept = false;
                try
                {
                    kept = await StoreAsync(parcel, options);
                }
                catch (Exception e)
                {
                    failure ??= e;
                }

                if (kept)
                {
                    logger.LogError(failure, logLanguage[LogLanguageKey.PARCEL_RETURN_FAILED], parcel.ItemVNum, amount,
                        parcel.Rare, parcel.Upgrade, player.CharacterId, parcel.Id);
                    return;
                }
            }

            parcelRecovery.Hold(new HeldParcel(player.CharacterId, parcel, item.Id, options, mailMayBeSent ? null : mail));
            logger.LogError(failure, logLanguage[LogLanguageKey.PARCEL_NOT_STORED], parcel.ItemVNum, amount,
                player.CharacterId, JsonSerializer.Serialize(parcel, parcel.GetType().BaseType ?? typeof(object), DetailJson),
                JsonSerializer.Serialize(options, DetailJson));
        }

        // The parcel is stored at once; the character has to be too, or a channel that stops before the next
        // save gives back what paid for it (a quest, a raid seal, the item that went to the parcel box).
        private async Task SaveAsync(PlayerComponentBundle player)
        {
            if (sessionRegistry.GetSessionByCharacterId(player.CharacterId) is { } session)
            {
                await saveService.SaveAsync(session);
            }
        }

        private static readonly JsonSerializerOptions DetailJson =
            new JsonSerializerOptions().ConfigureForNodaTime(DateTimeZoneProviders.Tzdb);

        private async Task<bool> StoreAsync(IItemInstance parcel, List<EquipmentOptionDto> options) =>
            await itemInstanceDao.TryInsertOrUpdateAsync(parcel) != null
            && (options.Count == 0 || await equipmentOptionDao.TryInsertOrUpdateAsync(options));
    }
}
