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
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.Shared.I18N;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MailService;

public sealed class ParcelClaimService(IBagTransferService bag, IMailHub mailHub, IItemGenerationService itemProvider,
        IDao<IItemInstanceDto?, Guid> itemInstanceDao, IDao<EquipmentOptionDto, Guid> equipmentOptionDao, IDao<MailDto, long> mailDao,
        ILogger<ParcelClaimService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage,
        IPlayerActionLogService playerActionLog)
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
        var (isStored, item) = await MapExecutor.StepAwayAsync(() => ReadAsync(mailId, attached.Id));
        if (!isStored)
        {
            // Claimed before, with a master server that was not told.
            await StopShowingAsync(character.CharacterId, giftId, mailId);
            return ParcelClaim.Nothing;
        }

        if (item == null)
        {
            return ParcelClaim.Nothing;
        }

        var amount = item.Amount;
        var (state, placed) = await bag.PutInAsync(session, async () =>
            await mailDao.TryDeleteAsync(mailId) != null ? new BagArrival(item) : null);
        if (state != BagTransferState.Stored)
        {
            return state == BagTransferState.NoRoom ? ParcelClaim.NotEnoughSpace : ParcelClaim.Nothing;
        }

        await StopShowingAsync(character.CharacterId, giftId, mailId);
        foreach (var action in PlayerAction.OfPlaced(PlayerActionType.ParcelClaimed, placed, parcel.MailDto.SenderId))
        {
            playerActionLog.Record(character, action);
        }

        return new ParcelClaim(ParcelClaimOutcome.Claimed, placed, item.ItemVNum, amount);
    }

    private async Task<(bool IsStored, IItemInstance? Item)> ReadAsync(long mailId, Guid itemId)
    {
        if (await mailDao.FirstOrDefaultAsync(m => m.MailId == mailId) == null)
        {
            return (false, null);
        }

        if (await itemInstanceDao.FirstOrDefaultAsync(s => s.Id == itemId) is not { } stored)
        {
            return (true, null);
        }

        var item = itemProvider.Convert(stored);
        if (item is IItemWithOptions wearable)
        {
            wearable.EquipmentOptions = await equipmentOptionDao.Where(o => o.WearableInstanceId == item.Id).ToListAsync();
        }

        return (true, item);
    }

    public async Task<bool> DeleteAsync(PlayerComponentBundle character, long giftId) =>
        (await mailHub.GetMails(giftId, character.VisualId, IsCopy)).Any(s => s.MailId == giftId)
        && await mailHub.DeleteMailAsync(giftId, character.VisualId, IsCopy);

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
