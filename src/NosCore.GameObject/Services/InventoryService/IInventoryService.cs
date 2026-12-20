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
    public interface IInventoryService : IDictionary<Guid, InventoryItemInstance>
    {
        int GetMaxSlots(NoscorePocketType pocket);
        IEnumerable<InventoryItemInstance> GetAll();
        int CountItem(int itemVNum);
        bool EnoughPlace(List<IItemInstance> itemInstances, NoscorePocketType type);

        bool TryMoveItem(NoscorePocketType sourcetype, short sourceSlot, short amount, short destinationSlot,
            out InventoryItemInstance? sourcePocket, out InventoryItemInstance? destinationPocket);

        // Extra slots the character's backpacks and medals add to each of the three main pockets.
        int BonusSlots();

        List<InventoryItemInstance>? AddItemToPocket(InventoryItemInstance newItem);
        List<InventoryItemInstance>? AddItemToPocket(InventoryItemInstance newItem, NoscorePocketType? type);

        List<InventoryItemInstance>?
            AddItemToPocket(InventoryItemInstance newItem, NoscorePocketType? type, short? slot);

        // Places every item or none of them: null when they do not all fit.
        List<InventoryItemInstance>? AddItemsToPocket(IReadOnlyCollection<InventoryItemInstance> newItems);

        bool CanAddItem(short itemVnum);
        bool HasRoomFor(IItemInstance itemInstance);
        bool HasRoomFor(IReadOnlyCollection<IItemInstance> itemInstances);
        int CountItemInAnPocket(NoscorePocketType inv);
        InventoryItemInstance? DeleteById(Guid id);
        InventoryItemInstance? DeleteFromTypeAndSlot(NoscorePocketType type, short slot);
        InventoryItemInstance? LoadByItemInstanceId(Guid id);
        InventoryItemInstance? LoadBySlotAndType(short slot, NoscorePocketType type);

        // Every worn piece in one pass, indexed by equipment slot; a slot holding several items reads as empty,
        // as it does through LoadBySlotAndType.
        InventoryItemInstance?[] LoadWornBySlot();

        InventoryItemInstance? MoveInPocket(short sourceSlot, NoscorePocketType sourceType,
            NoscorePocketType targetType);

        InventoryItemInstance? MoveInPocket(short sourceSlot, NoscorePocketType sourceType, NoscorePocketType targetType,
            short? targetSlot, bool swap);

        InventoryItemInstance? RemoveItemAmountFromInventory(short amount, Guid id);
        bool TryConsume(InventoryItemInstance source, short amount);

        // Places the item like AddItemToPocket and says how much went into each stack.
        List<PlacedStack>? PlaceItem(InventoryItemInstance newItem);

        // Takes back exactly what a placement added, or nothing once any of its stacks has been used.
        bool TryUndoPlacement(IReadOnlyCollection<PlacedStack> placed);

        // Copies of every entry and its item as they stand at one moment.
        IReadOnlyList<InventoryItemInstance> Snapshot();
        // Returns the entries that now hold it, which may not be its old slot, and the amount that fits
        // nowhere without going over the stack limit.
        (List<InventoryItemInstance> Restored, short Left) RestoreConsumed(InventoryItemInstance source, short amount);

        // Takes the amount from the source and places every item, or does neither: null when the
        // source no longer holds the amount, empty when the items do not all fit.
        List<InventoryItemInstance>? ConsumeAndAdd(InventoryItemInstance source, short amount,
            IReadOnlyCollection<InventoryItemInstance> newItems);

        // The same for several sources taken at once, so a slot one of them empties can take an item.
        List<InventoryItemInstance>? ConsumeAndAdd(IReadOnlyCollection<(InventoryItemInstance Source, short Amount)> consumed,
            IReadOnlyCollection<InventoryItemInstance> newItems);

        void SortPocket(NoscorePocketType pocket);
    }
}
