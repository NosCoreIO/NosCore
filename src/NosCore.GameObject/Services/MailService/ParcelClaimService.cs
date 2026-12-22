//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SaveService;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Audit;
using NosCore.GameObject.Services.PlayerActionLogService;

namespace NosCore.GameObject.Services.MailService;

public sealed class ParcelClaimService(IInventoryService inventoryService, IMailHub mailHttpClient, IItemGenerationService itemProvider,
        IDao<IItemInstanceDto?, Guid> itemInstanceDao, IDao<EquipmentOptionDto, Guid> equipmentOptionDao,
        ILogger<ParcelClaimService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage,
        IPlayerActionLogService playerActionLog, ISessionRegistry sessionRegistry, ISaveService saveService,
        IItemDeliveryService itemDelivery)
    : IParcelClaimService, ISingletonService
{
    private const bool IsCopy = false;

    public async Task<ParcelClaim> ClaimAsync(PlayerComponentBundle character, long giftId)
    {
        var characterId = character.VisualId;
        var mail = (await mailHttpClient.GetMails(giftId, characterId, IsCopy)).FirstOrDefault(s => s.MailId == giftId);
        if (mail?.ItemInstance == null)
        {
            return ParcelClaim.Nothing;
        }

        var itemInstance = await itemInstanceDao.FirstOrDefaultAsync(s => s.Id == mail.ItemInstance.Id);
        if (itemInstance == null)
        {
            return ParcelClaim.Nothing;
        }

        var item = itemProvider.Convert(itemInstance);
        // Removing the mail removes its attachment and the options stored against it.
        var options = item is WearableInstance
            ? (await equipmentOptionDao.Where(o => o.WearableInstanceId == item.Id).ToListAsync())
            : [];
        item.Id = Guid.NewGuid();
        var inventory = character.Inventory;
        var amount = item.Amount;
        // The parcel is only removed once the item is in the bag with its options stored, so a bag
        // that fills up meanwhile or a failed write leaves the parcel where it was.
        var placed = inventoryService.PlaceItem(character, InventoryItemInstance.Create(item, character.CharacterId));
        if (placed is not { Count: > 0 })
        {
            return ParcelClaim.NotEnoughSpace;
        }

        var claimed = false;
        Exception? failure = null;
        try
        {
            claimed = await StoreOptionsAsync(item, options)
                && await mailHttpClient.DeleteStoredMailAsync(giftId, characterId, IsCopy, mail.MailDto.MailId);
        }
        catch (Exception e)
        {
            failure = e;
        }

        // A call that threw may still have removed the mail, and then the item is the player's.
        bool? stillThere = claimed ? false
            : failure == null ? true
            : await IsStillInTheParcelBoxAsync(giftId, characterId, IsCopy, mail.MailDto.MailId);
        if (stillThere == null && !await TryRemoveMailAsync(giftId, characterId, IsCopy, mail.MailDto.MailId))
        {
            // Whether the parcel went is unknown, so the item stays with the player and the parcel is left to check.
            logger.LogError(failure, logLanguage[LogLanguageKey.PARCEL_CLAIM_UNCONFIRMED], giftId,
                mail.MailDto.MailId, characterId, item.ItemVNum, amount);
        }
        else if (stillThere == true)
        {
            if (await TakeBackAsync(inventory, placed, item, options.Count > 0))
            {
                if (failure != null)
                {
                    ExceptionDispatchInfo.Throw(failure);
                }

                return ParcelClaim.Nothing;
            }

            // Part of it was used meanwhile, so the claim stands and the parcel has to go.
            if (!await TryRemoveMailAsync(giftId, characterId, IsCopy, mail.MailDto.MailId))
            {
                logger.LogError(failure, logLanguage[LogLanguageKey.PARCEL_CLAIMED_BUT_KEPT], giftId,
                    characterId, item.ItemVNum, amount);
            }
        }

        // The parcel is gone from the master, so the bag is saved at once. A save the database refuses puts the
        // item back in the parcel box, as long as none of it was used meanwhile.
        if (sessionRegistry.GetSessionByCharacterId(character.CharacterId) is { } session
            && !await saveService.SaveAsync(session)
            && inventory.TryUndoPlacement(placed))
        {
            await itemDelivery.ReturnToParcelBoxAsync(character, item, amount);
            if (options.Count > 0)
            {
                _ = await itemInstanceDao.TryDeleteAsync(item.Id);
            }

            return ParcelClaim.Nothing;
        }

        foreach (var action in PlayerAction.OfPlaced(PlayerActionType.ParcelClaimed, placed, mail.MailDto.SenderId))
        {
            playerActionLog.Record(character, action);
        }

        return new ParcelClaim(ParcelClaimOutcome.Claimed, placed, item.ItemVNum, amount);
    }

    public async Task<bool> DeleteAsync(PlayerComponentBundle character, long giftId) =>
        (await mailHttpClient.GetMails(giftId, character.VisualId, IsCopy)).Any(s => s.MailId == giftId)
        && await mailHttpClient.DeleteMailAsync(giftId, character.VisualId, IsCopy);

    // The parcel box number of a removed mail can be given to a new one, so the stored mail is compared.
    // Null when the box cannot be read.
    private async Task<bool?> IsStillInTheParcelBoxAsync(long giftId, long characterId, bool isCopy, long storedMailId)
    {
        try
        {
            return (await mailHttpClient.GetMails(giftId, characterId, isCopy)).Any(m => m.MailDto.MailId == storedMailId);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private async Task<bool> StoreOptionsAsync(IItemInstance item, List<EquipmentOptionDto> options)
    {
        if (options.Count == 0 || item is not WearableInstance wearable)
        {
            return true;
        }

        wearable.EquipmentOptions = options.Select(o => o.CopyFor(item.Id)).ToList();
        return await itemInstanceDao.TryInsertOrUpdateAsync(item) != null
            && await equipmentOptionDao.TryInsertOrUpdateAsync(wearable.EquipmentOptions);
    }

    // The parcel is still there, so what was placed for it comes back out of the bag, all of it or, once
    // the player has used part of it, none.
    private async Task<bool> TakeBackAsync(Inventory inventory, List<PlacedStack> placed, IItemInstance item,
        bool storedOptions)
    {
        if (!inventory.TryUndoPlacement(placed))
        {
            return false;
        }

        if (storedOptions)
        {
            _ = await itemInstanceDao.TryDeleteAsync(item.Id);
        }

        return true;
    }

    private async Task<bool> TryRemoveMailAsync(long giftId, long characterId, bool isCopy, long storedMailId)
    {
        try
        {
            return await mailHttpClient.DeleteStoredMailAsync(giftId, characterId, isCopy, storedMailId);
        }
        catch (Exception)
        {
            return false;
        }
    }
}
