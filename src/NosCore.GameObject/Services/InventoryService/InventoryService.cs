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
    public class InventoryService(IOptions<WorldConfiguration> configuration, ILogger<InventoryService> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IInventoryService
    {
        public const byte RaidInventoryUpgradeSlots = 14;

        public const int WornSlots = (int)EquipmentType.MiniPet + 1;

        public int GetMaxSlots(InventoryHolder holder, NoscorePocketType pocket) => pocket switch
        {
            NoscorePocketType.Wear => WornSlots,
            NoscorePocketType.FirstPartnerInventory
                or NoscorePocketType.SecondPartnerInventory or NoscorePocketType.ThirdPartnerInventory => 17,
            NoscorePocketType.Main or NoscorePocketType.Equipment
                => configuration.Value.BackpackSize + BonusSlots(holder.StaticBonuses),
            NoscorePocketType.Etc
                => configuration.Value.BackpackSize + configuration.Value.EtcAdditionalSlots + BonusSlots(holder.StaticBonuses),
            NoscorePocketType.Raid when holder.StaticBonuses.Any(s => s.StaticBonusType == StaticBonusType.RaidInventoryUpgrade)
                => configuration.Value.PocketSizes.GetValueOrDefault(pocket) + RaidInventoryUpgradeSlots,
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
                return placement == null ? null : placement.Fits ? placement.Commit(holder.Inventory) : [];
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

                placement.Commit(holder.Inventory);
                return placement.Stacks.ToList();
            }
        }

        public List<InventoryItemInstance>? AddItemsToPocket(InventoryHolder holder, IReadOnlyCollection<InventoryItemInstance> newItems) =>
            PlaceItems(holder, newItems)?.Select(p => p.Stack).Distinct().ToList();

        public List<PlacedStack>? PlaceItems(InventoryHolder holder, IReadOnlyCollection<InventoryItemInstance> newItems)
        {
            lock (holder.Inventory.Gate)
            {
                var committed = new List<PocketPlacement>();
                foreach (var newItem in newItems)
                {
                    var placement = Plan(holder, newItem, null, null);
                    if (placement is not { Fits: true })
                    {
                        committed.Reverse();
                        committed.ForEach(p => p.Undo(holder.Inventory));
                        return null;
                    }

                    placement.Commit(holder.Inventory);
                    committed.Add(placement);
                }

                return committed.SelectMany(p => p.Stacks).ToList();
            }
        }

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

        // Decides where every unit of the item goes without changing anything, so a placement
        // that cannot be completed leaves the held stacks and the item as they were.
        private PocketPlacement? Plan(InventoryHolder holder, InventoryItemInstance newItem, NoscorePocketType? type, short? slot)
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
            var merges = new List<PocketPlacement.Merge>();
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
                    merges.Add(new PocketPlacement.Merge(stack, stack.ItemInstance.Amount, becomes));
                }

                if (amount <= 0)
                {
                    return new PocketPlacement(newItem, pocket, merges, [], true);
                }

                var chunks = (amount + maxAmount - 1) / maxAmount;
                var freeSlots = FreeSlots(holder, pocket).Take(chunks).ToList();
                if (freeSlots.Count < chunks)
                {
                    return new PocketPlacement(newItem, pocket, [], [], false);
                }

                var newStacks = new List<PocketPlacement.NewStack>();
                foreach (var freeSlot in freeSlots)
                {
                    var chunk = (short)Math.Min(amount, maxAmount);
                    amount -= chunk;
                    newStacks.Add(new PocketPlacement.NewStack(newStacks.Count == 0 ? newItem : SplitOff(newItem), freeSlot, chunk));
                }

                return new PocketPlacement(newItem, pocket, merges, newStacks, true);
            }

            var target = slot ?? (pocket == NoscorePocketType.Wear
                ? holder.Inventory.LoadBySlotAndType(newItem.ItemInstance.Item.EquipmentSlot, NoscorePocketType.Wear) == null
                    ? (short?)newItem.ItemInstance.Item.EquipmentSlot
                    : null
                : GetFreeSlot(holder, pocket));
            if (!target.HasValue)
            {
                return new PocketPlacement(newItem, pocket, [], [], false);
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

            return new PocketPlacement(newItem, pocket, merges, [new PocketPlacement.NewStack(newItem, target.Value, amount)], true);
        }

        internal static InventoryItemInstance SplitOff(InventoryItemInstance item)
        {
            var copy = (IItemInstance)item.ItemInstance.Clone();
            copy.Id = Guid.NewGuid();
            return new InventoryItemInstance(copy) { Id = Guid.NewGuid(), CharacterId = item.CharacterId };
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

        public bool HasRoomFor(InventoryHolder holder, IReadOnlyCollection<IItemInstance> itemInstances) =>
            HasRoomFor(holder, itemInstances.Select(i => (i, i.Amount)));

        public bool HasRoomFor(InventoryHolder holder, IEnumerable<(IItemInstance Item, short Amount)> parts)
        {
            lock (holder.Inventory.Gate)
            {
                return parts.GroupBy(p => p.Item.Item.Type).All(pocket =>
                    SlotsNeeded(holder, pocket, pocket.Key) <= Math.Max(0, GetMaxSlots(holder, pocket.Key) - holder.Inventory.CountItemInAnPocket(pocket.Key)));
            }
        }

        private int SlotsNeeded(InventoryHolder holder, IEnumerable<(IItemInstance Item, short Amount)> parts, NoscorePocketType type) =>
            type is NoscorePocketType.Etc or NoscorePocketType.Main
                ? parts.GroupBy(p => (p.Item.ItemVNum, p.Item.IsLimited))
                    .Sum(g => SlotsToStack(holder, g.Key.ItemVNum, g.Key.IsLimited, g.Sum(p => p.Amount)))
                : parts.Count();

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
    }
}
