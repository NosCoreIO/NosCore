//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.SaveService;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.InventoryService;

public sealed class BagTransferService(IInventoryService inventoryService, ISaveService saveService, IItemDeliveryService itemDelivery,
        IDao<IItemInstanceDto?, Guid> itemInstanceDao, ILogger<BagTransferService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    : IBagTransferService
{
    public async Task<bool> TakeOutAsync(ClientSession session, InventoryItemInstance source, short amount, Func<Task<bool>> store,
        long gold = 0)
    {
        if (!CanTransfer(session) || session.Character.Gold < gold || !session.Character.Inventory.TryConsume(source, amount))
        {
            return false;
        }

        session.Character.Gold -= gold;
        var stored = false;
        try
        {
            stored = await saveService.SaveAsync(session, store);
        }
        finally
        {
            if (!stored)
            {
                session.Character.Gold += gold;
                await itemDelivery.ReturnConsumedAsync(session.Character, source, amount);
            }
        }

        return stored;
    }

    public async Task<BagTransfer> PutInAsync(ClientSession session, Func<Task<BagArrival?>> take)
    {
        if (!CanTransfer(session))
        {
            return new BagTransfer(BagTransferState.Refused, []);
        }

        BagArrival? arrived = null;
        List<PlacedStack> placed = [];
        var full = false;
        var stored = false;
        try
        {
            stored = await saveService.SaveAsync(session, async () =>
            {
                if (await take() is not { } arrival || session.Character.Gold + arrival.Gold < 0)
                {
                    return false;
                }

                if (arrival.Item is { } item)
                {
                    placed = inventoryService.PlaceItem(session.Character,
                        InventoryItemInstance.Create(item, session.Character.CharacterId)) ?? [];
                    full = placed.Count == 0;
                    if (full)
                    {
                        return false;
                    }
                }

                arrived = arrival;
                session.Character.Gold += arrival.Gold;
                return arrival.Item is not { } moved || await DropIfStackedAwayAsync(moved.Id, placed);
            });
        }
        finally
        {
            if (!stored)
            {
                TakeBack(session, arrived, placed);
            }
        }

        return stored
            ? new BagTransfer(BagTransferState.Stored, placed)
            : new BagTransfer(full ? BagTransferState.NoRoom : BagTransferState.Refused, []);
    }

    // The last save of a leaving character may already be written, and another channel may have loaded it.
    private static bool CanTransfer(ClientSession session) => session.HasPlayerEntity && !session.Character.IsDisconnecting;

    // An item that only filled up other stacks would leave its own row behind.
    private async Task<bool> DropIfStackedAwayAsync(Guid itemId, List<PlacedStack> placed) =>
        placed.Any(p => p.Stack.ItemInstanceId == itemId)
        || await itemInstanceDao.FirstOrDefaultAsync(i => i.Id == itemId) == null
        || await itemInstanceDao.TryDeleteAsync(itemId) != null;

    private void TakeBack(ClientSession session, BagArrival? arrived, List<PlacedStack> placed)
    {
        session.Character.Gold -= arrived?.Gold ?? 0;
        if (placed.Count > 0 && !session.Character.Inventory.TryUndoPlacement(placed))
        {
            logger.LogError(logLanguage[LogLanguageKey.BAG_TRANSFER_KEPT], session.Character.CharacterId,
                placed[0].Stack.ItemInstance.ItemVNum, placed.Sum(p => p.Added));
        }
    }
}
