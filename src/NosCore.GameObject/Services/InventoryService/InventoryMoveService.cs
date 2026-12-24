//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Shared.I18N;
using System;
using System.Linq;

namespace NosCore.GameObject.Services.InventoryService;

public interface IInventoryMoveService
{
    InventoryItemInstance? MoveInPocket(InventoryHolder holder, short sourceSlot, NoscorePocketType sourceType,
        NoscorePocketType targetType);

    InventoryItemInstance? MoveInPocket(InventoryHolder holder, short sourceSlot, NoscorePocketType sourceType, NoscorePocketType targetType,
        short? targetSlot, bool swap);

    bool TryMoveItem(InventoryHolder holder, NoscorePocketType sourcetype, short sourceSlot, short amount, short destinationSlot,
        out InventoryItemInstance? sourcePocket, out InventoryItemInstance? destinationPocket);

    void SortPocket(InventoryHolder holder, NoscorePocketType pocket);
}

// Moving what a character already holds: between pockets, within a pocket, and sorting a pocket.
public sealed class InventoryMoveService(IInventoryService inventoryService, IOptions<WorldConfiguration> configuration,
    ILogger<InventoryMoveService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IInventoryMoveService
{
    public InventoryItemInstance? MoveInPocket(InventoryHolder holder, short sourceSlot, NoscorePocketType sourceType,
        NoscorePocketType targetType)
    {
        return MoveInPocket(holder, sourceSlot, sourceType, targetType, null, false);
    }

    public InventoryItemInstance? MoveInPocket(InventoryHolder holder, short sourceSlot, NoscorePocketType sourceType,
        NoscorePocketType targetType,
        short? targetSlot, bool swap)
    {
        lock (holder.Inventory.Gate)
        {
            if ((sourceSlot == targetSlot) && (sourceType == targetType))
            {
                logger.LogWarning(logLanguage[LogLanguageKey.ITEM_MOVED_ONTO_ITSELF], sourceSlot, sourceType);
                return null;
            }

            var sourceInstance = holder.Inventory.LoadBySlotAndType(sourceSlot, sourceType);
            if (sourceInstance == null
                || (sourceInstance.ItemInstance is not (WearableInstance or SpecialistInstance)
                    && !IsMountBetweenBags(sourceInstance, targetType)
                    && !IsRaidItemBetweenBags(sourceInstance, targetType)))
            {
                logger.LogWarning(logLanguage[LogLanguageKey.ITEM_CANNOT_CHANGE_POCKET], sourceSlot, sourceType);
                return null;
            }

            if (sourceInstance.ItemInstance is WearableInstance && (targetType != NoscorePocketType.Equipment) &&
                (targetType != NoscorePocketType.Costume) && !targetType.IsWorn())
            {
                logger.LogWarning(logLanguage[LogLanguageKey.ITEM_REFUSED_BY_POCKET], sourceInstance.ItemInstance.ItemVNum, targetType);
                return null;
            }

            if (sourceInstance.ItemInstance is SpecialistInstance && (targetType != NoscorePocketType.Equipment) &&
                (targetType != NoscorePocketType.Specialist) && !targetType.IsWorn())
            {
                logger.LogWarning(logLanguage[LogLanguageKey.ITEM_REFUSED_BY_POCKET], sourceInstance.ItemInstance.ItemVNum, targetType);
                return null;
            }

            if (targetSlot.HasValue)
            {
                if (targetSlot.Value < 0 || targetSlot.Value >= inventoryService.GetMaxSlots(holder, targetType))
                {
                    logger.LogWarning(logLanguage[LogLanguageKey.ITEM_REFUSED_BY_POCKET], sourceInstance.ItemInstance.ItemVNum, targetType);
                    return null;
                }

                var targetInstance = holder.Inventory.LoadBySlotAndType(targetSlot.Value, targetType);

                if (swap && (targetInstance != null))
                {
                    // swap

                    sourceInstance.Slot = targetSlot.Value;
                    sourceInstance.Type = targetType;

                    targetInstance.Slot = sourceSlot;
                    targetInstance.Type = sourceType;
                }
                else if (targetInstance == null)
                {
                    sourceInstance.Slot = targetSlot.Value;
                    sourceInstance.Type = targetType;
                }
                else
                {
                    logger.LogWarning(logLanguage[LogLanguageKey.ITEM_SLOT_TAKEN], targetSlot.Value, targetType);
                    return null;
                }

                return sourceInstance;
            }

            // check for free target slot
            short? nextFreeSlot;
            if (targetType.IsWorn())
            {
                nextFreeSlot =
                    holder.Inventory.LoadBySlotAndType(sourceInstance.ItemInstance.Item.EquipmentSlot, targetType) == null
                        ? (short)sourceInstance.ItemInstance.Item.EquipmentSlot
                        : null;
            }
            else
            {
                nextFreeSlot = inventoryService.GetFreeSlot(holder, targetType);
            }

            if (nextFreeSlot.HasValue)
            {
                sourceInstance.Type = targetType;
                sourceInstance.Slot = nextFreeSlot.Value;
            }
            else
            {
                return null;
            }

            return sourceInstance;
        }
    }

    private static bool IsMountBetweenBags(InventoryItemInstance source, NoscorePocketType targetType) =>
        source.ItemInstance.Item.Type == NoscorePocketType.Mount
        && source.Type is NoscorePocketType.Mount or NoscorePocketType.Main
        && targetType is NoscorePocketType.Mount or NoscorePocketType.Main;

    private static bool IsRaidItemBetweenBags(InventoryItemInstance source, NoscorePocketType targetType) =>
        (source.Type, targetType) is (NoscorePocketType.Raid, NoscorePocketType.Main)
        || (source.ItemInstance.Item.IsRaidItem && (source.Type, targetType) is (NoscorePocketType.Main, NoscorePocketType.Raid));

    public bool TryMoveItem(InventoryHolder holder, NoscorePocketType sourcetype, short sourceSlot, short amount, short destinationSlot,
        out InventoryItemInstance? sourcePocket, out InventoryItemInstance? destinationPocket)
    {
        lock (holder.Inventory.Gate)
        {
            // load source and destination slots
            sourcePocket = holder.Inventory.LoadBySlotAndType(sourceSlot, sourcetype);
            destinationPocket = holder.Inventory.LoadBySlotAndType(destinationSlot, sourcetype);

            if ((sourceSlot == destinationSlot) || (amount <= 0)
                || (destinationSlot < 0) || (destinationSlot >= inventoryService.GetMaxSlots(holder, sourcetype)))
            {
                return false;
            }

            if ((sourcePocket != null) && (amount <= sourcePocket.ItemInstance?.Amount))
            {
                switch (destinationPocket)
                {
                    case null when sourcePocket.ItemInstance.Amount == amount:
                        sourcePocket.Slot = destinationSlot;
                        break;
                    case null:
                        var itemDest = (IItemInstance)sourcePocket.ItemInstance.Clone();
                        itemDest.Amount = amount;
                        itemDest.Id = Guid.NewGuid();
                        if (inventoryService.AddItemToPocket(holder, new InventoryItemInstance(itemDest)
                            {
                                Id = Guid.NewGuid(),
                                CharacterId = sourcePocket.CharacterId,
                                Slot = sourcePocket.Slot,
                                Type = sourcePocket.Type,
                            }, sourcetype, destinationSlot) is { Count: > 0 })
                        {
                            sourcePocket.ItemInstance.Amount -= amount;
                        }

                        break;
                    default:
                        if ((destinationPocket.ItemInstance?.ItemVNum == sourcePocket.ItemInstance.ItemVNum)
                            && (destinationPocket.ItemInstance.IsLimited == sourcePocket.ItemInstance.IsLimited)
                            && ((sourcePocket.ItemInstance.Item.Type == NoscorePocketType.Main) ||
                                (sourcePocket.ItemInstance.Item.Type == NoscorePocketType.Etc)))
                        {
                            if (destinationPocket.ItemInstance.Amount + amount > configuration.Value.MaxItemAmount)
                            {
                                var saveItemCount = destinationPocket.ItemInstance.Amount;
                                destinationPocket.ItemInstance.Amount = configuration.Value.MaxItemAmount;
                                sourcePocket.ItemInstance.Amount =
                                    (short)(saveItemCount + sourcePocket.ItemInstance.Amount -
                                        configuration.Value.MaxItemAmount);
                            }
                            else
                            {
                                destinationPocket.ItemInstance.Amount += amount;
                                sourcePocket.ItemInstance.Amount -= amount;

                                // item with amount of 0 should be removed
                                if (sourcePocket.ItemInstance.Amount == 0)
                                {
                                    inventoryService.DeleteFromTypeAndSlot(holder, sourcePocket.Type, sourcePocket.Slot);
                                }
                            }
                        }
                        else
                        {
                            // add and remove save pocket
                            destinationPocket = TakeItem(holder, destinationPocket.Slot, destinationPocket.Type);
                            if (destinationPocket == null)
                            {
                                return true;
                            }

                            destinationPocket.Slot = sourceSlot;
                            destinationPocket.Type = sourcetype;
                            sourcePocket = TakeItem(holder, sourcePocket.Slot, sourcePocket.Type);
                            if (sourcePocket == null)
                            {
                                return true;
                            }

                            sourcePocket.Slot = destinationSlot;
                            holder.Inventory.Items[destinationPocket.ItemInstanceId] = destinationPocket;
                            holder.Inventory.Items[sourcePocket.ItemInstanceId] = sourcePocket;
                        }

                        break;
                }
            }

            sourcePocket = holder.Inventory.LoadBySlotAndType(sourceSlot, sourcetype);
            destinationPocket = holder.Inventory.LoadBySlotAndType(destinationSlot, sourcetype);
            return true;
        }
    }

    private static InventoryItemInstance? TakeItem(InventoryHolder holder, short slot, NoscorePocketType type)
    {
        var itemInstance = holder.Inventory.Items.Select(s => s.Value).SingleOrDefault(i => (i.Slot == slot) && (i.Type == type));
        if (itemInstance == null)
        {
            return null;
        }

        holder.Inventory.Items.TryRemove(itemInstance.ItemInstanceId, out _);
        return itemInstance;
    }

    public void SortPocket(InventoryHolder holder, NoscorePocketType pocket)
    {
        lock (holder.Inventory.Gate)
        {
            var pocketItems = holder.Inventory.Items.Select(s => s.Value).Where(i => i.Type == pocket).ToList();
            var sorted = (pocket switch
            {
                NoscorePocketType.Specialist => pocketItems
                    .OrderBy(i => i.ItemInstance.Item.LevelJobMinimum)
                    .ThenBy(i => i.ItemInstance.ItemVNum),
                NoscorePocketType.Costume => pocketItems.OrderBy(i => i.ItemInstance.ItemVNum),
                _ => BagSortOrder.Sort(pocket, pocketItems)
            }).ToList();
            for (short slot = 0; slot < sorted.Count; slot++)
            {
                sorted[slot].Slot = slot;
            }
        }
    }
}
