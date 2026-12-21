//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using System;
using System.Collections.Generic;

namespace NosCore.GameObject.Services.InventoryService
{
    public interface IInventoryService
    {
        int GetMaxSlots(InventoryHolder holder, NoscorePocketType pocket);
        bool EnoughPlace(InventoryHolder holder, List<IItemInstance> itemInstances, NoscorePocketType type);

        bool TryMoveItem(InventoryHolder holder, NoscorePocketType sourcetype, short sourceSlot, short amount, short destinationSlot,
            out InventoryItemInstance? sourcePocket, out InventoryItemInstance? destinationPocket);

        List<InventoryItemInstance>? AddItemToPocket(InventoryHolder holder, InventoryItemInstance newItem);
        List<InventoryItemInstance>? AddItemToPocket(InventoryHolder holder, InventoryItemInstance newItem, NoscorePocketType? type);

        List<InventoryItemInstance>?
            AddItemToPocket(InventoryHolder holder, InventoryItemInstance newItem, NoscorePocketType? type, short? slot);

        // Places every item or none of them: null when they do not all fit.
        List<InventoryItemInstance>? AddItemsToPocket(InventoryHolder holder, IReadOnlyCollection<InventoryItemInstance> newItems);

        bool CanAddItem(InventoryHolder holder, short itemVnum);
        bool HasRoomFor(InventoryHolder holder, IItemInstance itemInstance);
        bool HasRoomFor(InventoryHolder holder, IReadOnlyCollection<IItemInstance> itemInstances);
        InventoryItemInstance? DeleteFromTypeAndSlot(InventoryHolder holder, NoscorePocketType type, short slot);
        short? GetFreeSlot(InventoryHolder holder, NoscorePocketType type);

        InventoryItemInstance? MoveInPocket(InventoryHolder holder, short sourceSlot, NoscorePocketType sourceType,
            NoscorePocketType targetType);

        InventoryItemInstance? MoveInPocket(InventoryHolder holder, short sourceSlot, NoscorePocketType sourceType, NoscorePocketType targetType,
            short? targetSlot, bool swap);

        InventoryItemInstance? RemoveItemAmountFromInventory(InventoryHolder holder, short amount, Guid id);

        // Places the item like AddItemToPocket and says how much went into each stack.
        List<PlacedStack>? PlaceItem(InventoryHolder holder, InventoryItemInstance newItem);

        // Places every item or none, like AddItemsToPocket, and says how much went into each stack.
        List<PlacedStack>? PlaceItems(InventoryHolder holder, IReadOnlyCollection<InventoryItemInstance> newItems);

        // Returns the entries that now hold it, which may not be its old slot, and the amount that fits
        // nowhere without going over the stack limit.
        (List<InventoryItemInstance> Restored, short Left) RestoreConsumed(InventoryHolder holder, InventoryItemInstance source, short amount);

        // Takes the amount from the source and places every item, or does neither: null when the
        // source no longer holds the amount, empty when the items do not all fit.
        List<InventoryItemInstance>? ConsumeAndAdd(InventoryHolder holder, InventoryItemInstance source, short amount,
            IReadOnlyCollection<InventoryItemInstance> newItems);

        // The same for several sources taken at once, so a slot one of them empties can take an item.
        List<InventoryItemInstance>? ConsumeAndAdd(InventoryHolder holder, IReadOnlyCollection<(InventoryItemInstance Source, short Amount)> consumed,
            IReadOnlyCollection<InventoryItemInstance> newItems);

        void SortPocket(InventoryHolder holder, NoscorePocketType pocket);
    }
}
