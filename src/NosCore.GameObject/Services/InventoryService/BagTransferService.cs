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
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapInstanceGenerationService;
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
        var payment = new Payment(gold, source, amount);
        if (!TryTake(session, payment, out var debit))
        {
            return false;
        }

        var stored = false;
        try
        {
            stored = await SaveOffMapAsync(session, store);
        }
        finally
        {
            if (!stored)
            {
                await GiveBackAsync(session, payment, debit);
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
            stored = await SaveOffMapAsync(session, async () =>
            {
                if (await take() is not { } arrival)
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

                if (!session.Character.TryAddGold(arrival.Gold))
                {
                    return false;
                }

                arrived = arrival;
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

    public async Task<bool> PayThenAsync(ClientSession session, Payment payment, Func<Task<bool>> buy)
    {
        if (!TryTake(session, payment, out var debit))
        {
            return false;
        }

        var paid = false;
        var bought = false;
        try
        {
            paid = await SaveOffMapAsync(session);
            if (paid)
            {
                debit?.Confirm();
                bought = await buy();
            }
        }
        finally
        {
            if (!bought)
            {
                await GiveBackAsync(session, payment, debit);
                if (paid)
                {
                    await SaveOffMapAsync(session);
                }
            }
        }

        if (bought)
        {
            await ShowPaidAsync(session, payment);
        }

        return bought;
    }

    // Everybody else on the map plays on while the character is stored.
    private Task<bool> SaveOffMapAsync(ClientSession session, Func<Task<bool>>? alongside = null) =>
        MapExecutor.StepAwayAsync(() => alongside == null ? saveService.SaveAsync(session) : saveService.SaveAsync(session, alongside));

    private static bool TryTake(ClientSession session, Payment payment, out ItemPayment? debit)
    {
        debit = null;
        if (!CanTransfer(session) || !session.Character.TryAddGold(-payment.Gold))
        {
            return false;
        }

        if (payment.Item is not { } item || session.Character.Inventory.TryPay(item, payment.Amount, out debit))
        {
            return true;
        }

        session.Character.TryAddGold(payment.Gold);
        return false;
    }

    private async Task GiveBackAsync(ClientSession session, Payment payment, ItemPayment? debit)
    {
        session.Character.TryAddGold(payment.Gold);
        if (payment.Item is { } item)
        {
            await itemDelivery.ReturnConsumedAsync(session.Character, item, payment.Amount, debit);
        }
    }

    private static async Task ShowPaidAsync(ClientSession session, Payment payment)
    {
        if (payment.Gold != 0)
        {
            await session.Character.SendGoldAsync();
        }

        if (payment.Item is { } item)
        {
            await session.SendPacketAsync(session.Character.Inventory.LoadBySlotAndType(item.Slot, item.Type)
                .GeneratePocketChange(item.Type.ToPocketType(), item.Slot));
        }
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
        session.Character.TryAddGold(-(arrived?.Gold ?? 0));
        if (placed.Count > 0 && !session.Character.Inventory.TryUndoPlacement(placed))
        {
            logger.LogError(logLanguage[LogLanguageKey.BAG_TRANSFER_KEPT], session.Character.CharacterId,
                placed[0].Stack.ItemInstance.ItemVNum, placed.Sum(p => p.Added));
        }
    }
}
