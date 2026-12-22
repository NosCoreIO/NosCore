//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.InventoryService
{
    public class InventoryService(IItemCatalog itemCatalog, IOptions<WorldConfiguration> configuration, ILogger<InventoryService> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IInventoryService
    {
        public const int WornSlots = (int)EquipmentType.MiniPet + 1;

        public int GetMaxSlots(InventoryHolder holder, NoscorePocketType pocket) => pocket switch
        {
            NoscorePocketType.Wear => WornSlots,
            NoscorePocketType.FirstPartnerInventory
                or NoscorePocketType.SecondPartnerInventory or NoscorePocketType.ThirdPartnerInventory => 17,
            NoscorePocketType.Main or NoscorePocketType.Equipment or NoscorePocketType.Etc
                => configuration.Value.BackpackSize + BonusSlots(holder.StaticBonuses),
            _ => configuration.Value.PocketSizes.GetValueOrDefault(pocket),
        };

        private static int BonusSlots(IEnumerable<StaticBonusDto> staticBonuses) => staticBonuses.Sum(s => s.StaticBonusType switch
        {
            StaticBonusType.BackPack => 12,
            StaticBonusType.InventoryTicketUpgrade => 60,
            StaticBonusType.MedalOfErenia => 8,
            StaticBonusType.AdventurersMedal => 4,
            _ => 0,
        });

        public bool CanAddItem(InventoryHolder holder, short itemVnum)
        {
            var type = itemCatalog.GetItem(itemVnum)?.Type;
            return type != null && GetFreeSlot(holder, type.Value).HasValue;
        }

        public List<InventoryItemInstance>? AddItemToPocket(InventoryHolder holder, InventoryItemInstance newItem)
        {
            return AddItemToPocket(holder, newItem, null, null);
        }

        public List<InventoryItemInstance>? AddItemToPocket(InventoryHolder holder, InventoryItemInstance newItem, NoscorePocketType? type)
        {
            return AddItemToPocket(holder, newItem, type, null);
        }

        public List<InventoryItemInstance>? AddItemToPocket(InventoryHolder holder, InventoryItemInstance newItem, NoscorePocketType? type,
            short? slot)
        {
            lock (holder.Inventory.Gate)
            {
                var placement = Plan(holder, newItem, type, slot);
                return placement == null ? null : placement.Fits ? Commit(holder, placement) : [];
            }
        }

        public List<PlacedStack>? PlaceItem(InventoryHolder holder, InventoryItemInstance newItem)
        {
            lock (holder.Inventory.Gate)
            {
                var placement = Plan(holder, newItem, null, null);
                if (placement is not { Fits: true })
                {
                    return placement == null ? null : [];
                }

                Commit(holder, placement);
                return Placed(placement).ToList();
            }
        }

        public List<InventoryItemInstance>? AddItemsToPocket(InventoryHolder holder, IReadOnlyCollection<InventoryItemInstance> newItems) =>
            PlaceItems(holder, newItems)?.Select(p => p.Stack).Distinct().ToList();

        public List<PlacedStack>? PlaceItems(InventoryHolder holder, IReadOnlyCollection<InventoryItemInstance> newItems)
        {
            lock (holder.Inventory.Gate)
            {
                var committed = new List<Placement>();
                foreach (var newItem in newItems)
                {
                    var placement = Plan(holder, newItem, null, null);
                    if (placement is not { Fits: true })
                    {
                        committed.Reverse();
                        committed.ForEach(p => Undo(holder, p));
                        return null;
                    }

                    Commit(holder, placement);
                    committed.Add(placement);
                }

                return committed.SelectMany(Placed).ToList();
            }
        }

        private static IEnumerable<PlacedStack> Placed(Placement placement) =>
            placement.Merges.Select(m => new PlacedStack(m.Stack, (short)(m.Becomes - m.Was), m.Becomes))
                .Concat(placement.NewStacks.Select(n => new PlacedStack(n.Entry, n.Amount, n.Amount)));

        public List<InventoryItemInstance>? ConsumeAndAdd(InventoryHolder holder, InventoryItemInstance source, short amount,
            IReadOnlyCollection<InventoryItemInstance> newItems) =>
            ConsumeAndAdd(holder, [(source, amount)], newItems);

        public List<InventoryItemInstance>? ConsumeAndAdd(InventoryHolder holder,
            IReadOnlyCollection<(InventoryItemInstance Source, short Amount)> consumed,
            IReadOnlyCollection<InventoryItemInstance> newItems)
        {
            lock (holder.Inventory.Gate)
            {
                if (consumed.GroupBy(c => c.Source.ItemInstanceId).Any(g => !holder.Inventory.Items.TryGetValue(g.Key, out var held)
                        || held.ItemInstance == null || g.Any(c => c.Amount <= 0) || held.ItemInstance.Amount < g.Sum(c => c.Amount)))
                {
                    return null;
                }

                foreach (var (source, amount) in consumed)
                {
                    holder.Inventory.TryConsume(source, amount);
                }

                if (AddItemsToPocket(holder, newItems) is { Count: > 0 } added)
                {
                    return added;
                }

                // Nothing else could write while the lock was held, so every emptied slot is still free.
                foreach (var (source, amount) in consumed)
                {
                    if (holder.Inventory.Items.TryGetValue(source.ItemInstanceId, out var left))
                    {
                        left.ItemInstance.Amount += amount;
                    }
                    else
                    {
                        source.ItemInstance.Amount = amount;
                        holder.Inventory.Items[source.ItemInstanceId] = source;
                    }
                }

                return [];
            }
        }

        private sealed record Merge(InventoryItemInstance Stack, short Was, short Becomes);

        private sealed record NewStack(InventoryItemInstance Entry, short Slot, short Amount);

        private sealed record Placement(InventoryItemInstance Item, NoscorePocketType Pocket, IReadOnlyList<Merge> Merges,
            IReadOnlyList<NewStack> NewStacks, bool Fits)
        {
            public short Amount { get; } = Item.ItemInstance.Amount;
            public NoscorePocketType PocketBefore { get; } = Item.Type;
            public short SlotBefore { get; } = Item.Slot;
        }

        // Decides where every unit of the item goes without changing anything, so a placement
        // that cannot be completed leaves the held stacks and the item as they were.
        private Placement? Plan(InventoryHolder holder, InventoryItemInstance newItem, NoscorePocketType? type, short? slot)
        {
            if (newItem?.ItemInstance == null || newItem.ItemInstance.Amount <= 0)
            {
                return null;
            }

            if (holder.Inventory.Items.ContainsKey(newItem.ItemInstanceId))
            {
                logger.LogError(logLanguage[LogLanguageKey.ITEM_ALREADY_IN_INVENTORY], newItem.ItemInstanceId);
                return null;
            }

            var pocket = type ?? newItem.Type;
            var amount = newItem.ItemInstance.Amount;
            var stackable = pocket is NoscorePocketType.Etc or NoscorePocketType.Main;
            var maxAmount = configuration.Value.MaxItemAmount;
            var merges = new List<Merge>();
            if (slot == null && stackable)
            {
                var stacks = holder.Inventory.Items.Values.Where(i => i.Type == pocket && i.ItemInstance.ItemVNum.Equals(newItem.ItemInstance.ItemVNum)
                    && i.ItemInstance.IsLimited == newItem.ItemInstance.IsLimited
                    && (i.ItemInstance.Amount < maxAmount)).ToList();
                foreach (var stack in stacks)
                {
                    if (amount <= 0)
                    {
                        break;
                    }

                    var total = stack.ItemInstance.Amount + amount;
                    var becomes = (short)Math.Min(total, maxAmount);
                    amount = (short)(total - becomes);
                    merges.Add(new Merge(stack, stack.ItemInstance.Amount, becomes));
                }

                if (amount <= 0)
                {
                    return new Placement(newItem, pocket, merges, [], true);
                }

                var chunks = (amount + maxAmount - 1) / maxAmount;
                var freeSlots = FreeSlots(holder, pocket).Take(chunks).ToList();
                if (freeSlots.Count < chunks)
                {
                    return new Placement(newItem, pocket, [], [], false);
                }

                var newStacks = new List<NewStack>();
                foreach (var freeSlot in freeSlots)
                {
                    var chunk = (short)Math.Min(amount, maxAmount);
                    amount -= chunk;
                    newStacks.Add(new NewStack(newStacks.Count == 0 ? newItem : SplitOff(newItem), freeSlot, chunk));
                }

                return new Placement(newItem, pocket, merges, newStacks, true);
            }

            var target = slot ?? (pocket == NoscorePocketType.Wear
                ? holder.Inventory.LoadBySlotAndType(newItem.ItemInstance.Item.EquipmentSlot, NoscorePocketType.Wear) == null
                    ? (short?)newItem.ItemInstance.Item.EquipmentSlot
                    : null
                : GetFreeSlot(holder, pocket));
            if (!target.HasValue)
            {
                return new Placement(newItem, pocket, [], [], false);
            }

            if (target < 0 || target >= GetMaxSlots(holder, pocket) || (stackable && amount > maxAmount)
                || holder.Inventory.Items.Any(s => (s.Value.Slot == target) && (s.Value.Type == pocket)))
            {
                return null;
            }

            if ((pocket == NoscorePocketType.Specialist) && !(newItem.ItemInstance is SpecialistInstance))
            {
                logger.LogError(logLanguage[LogLanguageKey.SPECIALIST_POCKET_REFUSED_ITEM], newItem.ItemInstance.ItemVNum);
                return null;
            }

            if (((pocket == NoscorePocketType.Equipment) || (pocket == NoscorePocketType.Wear))
                && newItem.ItemInstance is not (WearableInstance or SpecialistInstance or BoxInstance))
            {
                logger.LogError(logLanguage[LogLanguageKey.EQUIPMENT_POCKET_REFUSED_ITEM], newItem.ItemInstance.ItemVNum, pocket);
                return null;
            }

            return new Placement(newItem, pocket, merges, [new NewStack(newItem, target.Value, amount)], true);
        }

        private static InventoryItemInstance SplitOff(InventoryItemInstance item)
        {
            var copy = (IItemInstance)item.ItemInstance.Clone();
            copy.Id = Guid.NewGuid();
            return new InventoryItemInstance(copy) { Id = Guid.NewGuid(), CharacterId = item.CharacterId };
        }

        private List<InventoryItemInstance> Commit(InventoryHolder holder, Placement placement)
        {
            var changed = new List<InventoryItemInstance>();
            foreach (var merge in placement.Merges)
            {
                merge.Stack.ItemInstance.Amount = merge.Becomes;
                changed.Add(merge.Stack);
            }

            var item = placement.Item;
            item.Type = placement.Pocket;
            item.ItemInstance.Amount = 0;
            foreach (var stack in placement.NewStacks)
            {
                stack.Entry.Type = placement.Pocket;
                stack.Entry.Slot = stack.Slot;
                stack.Entry.ItemInstance.Amount = stack.Amount;
                holder.Inventory.Items[stack.Entry.ItemInstanceId] = stack.Entry;
                changed.Add(stack.Entry);
            }

            return changed;
        }

        private void Undo(InventoryHolder holder, Placement placement)
        {
            foreach (var merge in placement.Merges)
            {
                merge.Stack.ItemInstance.Amount = merge.Was;
            }

            foreach (var stack in placement.NewStacks)
            {
                holder.Inventory.Items.TryRemove(stack.Entry.ItemInstanceId, out _);
            }

            var item = placement.Item;
            item.ItemInstance.Amount = placement.Amount;
            item.Type = placement.PocketBefore;
            item.Slot = placement.SlotBefore;
        }

        public InventoryItemInstance? DeleteFromTypeAndSlot(InventoryHolder holder, NoscorePocketType type, short slot)
        {
            lock (holder.Inventory.Gate)
            {
                var inv = holder.Inventory.Items.Select(s => s.Value).FirstOrDefault(i => i.Slot.Equals(slot) && i.Type.Equals(type));
                if (inv != null)
                {
                    return holder.Inventory.Delete(inv);
                }

                logger.LogWarning(logLanguage[LogLanguageKey.INVENTORY_SLOT_EMPTY], slot, type);
                return null;
            }
        }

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
                        && !IsMountBetweenBags(sourceInstance, targetType)))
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
                    if (targetSlot.Value < 0 || targetSlot.Value >= GetMaxSlots(holder, targetType))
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
                    nextFreeSlot = GetFreeSlot(holder, targetType);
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

        public bool TryMoveItem(InventoryHolder holder, NoscorePocketType sourcetype, short sourceSlot, short amount, short destinationSlot,
            out InventoryItemInstance? sourcePocket, out InventoryItemInstance? destinationPocket)
        {
            lock (holder.Inventory.Gate)
            {
                // load source and destination slots
                sourcePocket = holder.Inventory.LoadBySlotAndType(sourceSlot, sourcetype);
                destinationPocket = holder.Inventory.LoadBySlotAndType(destinationSlot, sourcetype);

                if ((sourceSlot == destinationSlot) || (amount <= 0)
                    || (destinationSlot < 0) || (destinationSlot >= GetMaxSlots(holder, sourcetype)))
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
                            if (AddItemToPocket(holder, new InventoryItemInstance(itemDest)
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
                                        DeleteFromTypeAndSlot(holder, sourcePocket.Type, sourcePocket.Slot);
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

        public bool EnoughPlace(InventoryHolder holder, List<IItemInstance> itemInstances, NoscorePocketType type)
        {
            lock (holder.Inventory.Gate)
            {
                return SlotsNeeded(holder, itemInstances, type) <= GetMaxSlots(holder, type) - holder.Inventory.CountItemInAnPocket(type);
            }
        }

        public InventoryItemInstance? RemoveItemAmountFromInventory(InventoryHolder holder, short amount, Guid id)
        {
            lock (holder.Inventory.Gate)
            {
                if (amount <= 0)
                {
                    return null;
                }

                if (holder.Inventory.Items.TryGetValue(id, out var inv) && inv.ItemInstance != null)
                {
                    inv.ItemInstance.Amount -= amount;
                    if (inv.ItemInstance.Amount <= 0)
                    {
                        return holder.Inventory.Items.TryRemove(inv.ItemInstanceId, out _) ? null : inv;
                    }

                    return inv;
                }

                logger.LogError(logLanguage[LogLanguageKey.INVENTORY_ITEM_NOT_FOUND], id);
                return null;
            }
        }

        public bool HasRoomFor(InventoryHolder holder, IItemInstance itemInstance) => HasRoomFor(holder, [itemInstance]);

        public bool HasRoomFor(InventoryHolder holder, IReadOnlyCollection<IItemInstance> itemInstances)
        {
            lock (holder.Inventory.Gate)
            {
                return itemInstances.GroupBy(i => i.Item.Type).All(pocket =>
                    SlotsNeeded(holder, pocket, pocket.Key) <= GetMaxSlots(holder, pocket.Key) - holder.Inventory.CountItemInAnPocket(pocket.Key));
            }
        }

        private int SlotsNeeded(InventoryHolder holder, IEnumerable<IItemInstance> itemInstances, NoscorePocketType type) =>
            type is NoscorePocketType.Etc or NoscorePocketType.Main
                ? itemInstances.GroupBy(i => (i.ItemVNum, i.IsLimited))
                    .Sum(g => SlotsToStack(holder, g.Key.ItemVNum, g.Key.IsLimited, g.Sum(i => i.Amount)))
                : itemInstances.Count();

        private int SlotsToStack(InventoryHolder holder, short vnum, bool isLimited, int amount)
        {
            var maxAmount = configuration.Value.MaxItemAmount;
            var stackRoom = holder.Inventory.Items.Select(s => s.Value)
                .Where(i => i.ItemInstance?.ItemVNum == vnum && i.ItemInstance.IsLimited == isLimited && i.ItemInstance.Amount < maxAmount)
                .Sum(i => maxAmount - i.ItemInstance.Amount);
            var overflow = amount - stackRoom;
            return overflow <= 0 ? 0 : (overflow + maxAmount - 1) / maxAmount;
        }

        public (List<InventoryItemInstance> Restored, short Left) RestoreConsumed(InventoryHolder holder, InventoryItemInstance source, short amount)
        {
            lock (holder.Inventory.Gate)
            {
                if (holder.Inventory.Items.TryGetValue(source.ItemInstanceId, out var inv))
                {
                    var room = Math.Max(0, configuration.Value.MaxItemAmount - inv.ItemInstance.Amount);
                    var taken = (short)Math.Min(amount, room);
                    inv.ItemInstance.Amount += taken;
                    List<InventoryItemInstance> restored = taken > 0 ? [inv] : [];
                    var rest = (short)(amount - taken);
                    if (rest == 0)
                    {
                        return (restored, 0);
                    }

                    var split = SplitOff(inv);
                    split.Type = inv.Type;
                    split.ItemInstance.Amount = rest;
                    var placed = AddItemToPocket(holder, split, inv.Type) ?? [];
                    return ([.. restored, .. placed], placed.Count > 0 ? (short)0 : rest);
                }

                source.ItemInstance.Amount = amount;
                var back = AddItemToPocket(holder, source, source.Type, source.Slot) is { Count: > 0 } own
                    ? own
                    : AddItemToPocket(holder, source, source.Type) ?? [];
                return (back, back.Count > 0 ? (short)0 : amount);
            }
        }

        public short? GetFreeSlot(InventoryHolder holder, NoscorePocketType type)
        {
            lock (holder.Inventory.Gate)
            {
                return FreeSlots(holder, type).Select(slot => (short?)slot).FirstOrDefault();
            }
        }

        private IEnumerable<short> FreeSlots(InventoryHolder holder, NoscorePocketType type)
        {
            var maxSlots = GetMaxSlots(holder, type);
            var occupiedSlots = new HashSet<short>(
                holder.Inventory.Items.Select(s => s.Value).Where(i => i.Type == type).Select(i => i.Slot));
            for (short slot = 0; slot < maxSlots; slot++)
            {
                if (!occupiedSlots.Contains(slot))
                {
                    yield return slot;
                }
            }
        }

        private InventoryItemInstance? TakeItem(InventoryHolder holder, short slot, NoscorePocketType type)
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
}
