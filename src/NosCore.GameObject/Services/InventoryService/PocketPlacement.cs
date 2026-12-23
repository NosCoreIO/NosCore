//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.InventoryService;

// Where every unit of an item goes: onto stacks already held, into new stacks, or nowhere when it
// does not fit. Planned without changing anything, then committed, and undone if a later item of
// the same batch does not fit.
public sealed record PocketPlacement(InventoryItemInstance Item, NoscorePocketType Pocket,
    IReadOnlyList<PocketPlacement.Merge> Merges, IReadOnlyList<PocketPlacement.NewStack> NewStacks, bool Fits)
{
    public sealed record Merge(InventoryItemInstance Stack, short Was, short Becomes);

    public sealed record NewStack(InventoryItemInstance Entry, short Slot, short Amount);

    public short Amount { get; } = Item.ItemInstance.Amount;

    public NoscorePocketType PocketBefore { get; } = Item.Type;

    public short SlotBefore { get; } = Item.Slot;

    public IEnumerable<PlacedStack> Stacks =>
        Merges.Select(m => new PlacedStack(m.Stack, (short)(m.Becomes - m.Was), m.Becomes))
            .Concat(NewStacks.Select(n => new PlacedStack(n.Entry, n.Amount, n.Amount)));

    public List<InventoryItemInstance> Commit(Inventory inventory)
    {
        var changed = new List<InventoryItemInstance>();
        foreach (var merge in Merges)
        {
            merge.Stack.ItemInstance.Amount = merge.Becomes;
            changed.Add(merge.Stack);
        }

        Item.Type = Pocket;
        Item.ItemInstance.Amount = 0;
        foreach (var stack in NewStacks)
        {
            stack.Entry.Type = Pocket;
            stack.Entry.Slot = stack.Slot;
            stack.Entry.ItemInstance.Amount = stack.Amount;
            inventory.Items[stack.Entry.ItemInstanceId] = stack.Entry;
            changed.Add(stack.Entry);
        }

        return changed;
    }

    public void Undo(Inventory inventory)
    {
        foreach (var merge in Merges)
        {
            merge.Stack.ItemInstance.Amount = merge.Was;
        }

        foreach (var stack in NewStacks)
        {
            inventory.Items.TryRemove(stack.Entry.ItemInstanceId, out _);
        }

        Item.ItemInstance.Amount = Amount;
        Item.Type = PocketBefore;
        Item.Slot = SlotBefore;
    }
}
