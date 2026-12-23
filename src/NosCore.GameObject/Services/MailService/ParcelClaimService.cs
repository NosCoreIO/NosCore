//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Audit;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.GameObject.Services.SaveService;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MailService;

public sealed class ParcelClaimService(IInventoryService inventoryService, IMailHub mailHub, IItemGenerationService itemProvider,
        IDao<IItemInstanceDto?, Guid> itemInstanceDao, IDao<EquipmentOptionDto, Guid> equipmentOptionDao, IDao<MailDto, long> mailDao,
        ILogger<ParcelClaimService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage,
        IPlayerActionLogService playerActionLog, ISaveService saveService)
    : IParcelClaimService, ISingletonService
{
    private const bool IsCopy = false;

    public async Task<ParcelClaim> ClaimAsync(ClientSession session, long giftId)
    {
        var character = session.Character;
        var parcel = (await mailHub.GetMails(giftId, character.CharacterId, IsCopy)).FirstOrDefault(s => s.MailId == giftId);
        if (parcel?.ItemInstance is not { } attached)
        {
            return ParcelClaim.Nothing;
        }

        var mailId = parcel.MailDto.MailId;
        if (await mailDao.FirstOrDefaultAsync(m => m.MailId == mailId) == null)
        {
            // Claimed before, with a master server that was not told.
            await StopShowingAsync(character.CharacterId, giftId, mailId);
            return ParcelClaim.Nothing;
        }

        var itemInstance = await itemInstanceDao.FirstOrDefaultAsync(s => s.Id == attached.Id);
        if (itemInstance == null)
        {
            return ParcelClaim.Nothing;
        }

        var item = itemProvider.Convert(itemInstance);
        if (item is WearableInstance wearable)
        {
            wearable.EquipmentOptions = await equipmentOptionDao.Where(o => o.WearableInstanceId == item.Id).ToListAsync();
        }

        var amount = item.Amount;
        if (await MoveIntoBagAsync(session, mailId, item) is not { } placed)
        {
            return ParcelClaim.Nothing;
        }

        if (placed.Count == 0)
        {
            return ParcelClaim.NotEnoughSpace;
        }

        await StopShowingAsync(character.CharacterId, giftId, mailId);
        foreach (var action in PlayerAction.OfPlaced(PlayerActionType.ParcelClaimed, placed, parcel.MailDto.SenderId))
        {
            playerActionLog.Record(character, action);
        }

        return new ParcelClaim(ParcelClaimOutcome.Claimed, placed, item.ItemVNum, amount);
    }

    public async Task<bool> DeleteAsync(PlayerComponentBundle character, long giftId) =>
        (await mailHub.GetMails(giftId, character.VisualId, IsCopy)).Any(s => s.MailId == giftId)
        && await mailHub.DeleteMailAsync(giftId, character.VisualId, IsCopy);

    // The mail goes and the bag is stored in one transaction, so the item is in the parcel box or in the bag, never in both
    // or neither. Empty when the bag has no room, null when the claim failed.
    private async Task<List<PlacedStack>?> MoveIntoBagAsync(ClientSession session, long mailId, IItemInstance item)
    {
        var amount = item.Amount;
        List<PlacedStack>? placed = null;
        var saved = false;
        try
        {
            saved = await saveService.SaveAsync(session, async () =>
            {
                if (await mailDao.TryDeleteAsync(mailId) == null)
                {
                    return false;
                }

                placed = inventoryService.PlaceItem(session.Character, InventoryItemInstance.Create(item, session.Character.CharacterId));
                // An item that only filled up other stacks leaves its own row behind.
                return placed is { Count: > 0 }
                    && (placed.Any(p => p.Stack.ItemInstanceId == item.Id) || await itemInstanceDao.TryDeleteAsync(item.Id) != null);
            });
        }
        finally
        {
            if (!saved && placed is { Count: > 0 } && !session.Character.Inventory.TryUndoPlacement(placed))
            {
                logger.LogError(logLanguage[LogLanguageKey.PARCEL_CLAIMED_BUT_KEPT], mailId, session.Character.CharacterId,
                    item.ItemVNum, amount);
            }
        }

        return saved || placed is { Count: 0 } ? placed : null;
    }

    private async Task StopShowingAsync(long characterId, long giftId, long mailId)
    {
        try
        {
            await mailHub.StopShowingMailAsync(giftId, characterId, mailId);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, logLanguage[LogLanguageKey.PARCEL_STILL_SHOWN], giftId, mailId, characterId);
        }
    }
}
