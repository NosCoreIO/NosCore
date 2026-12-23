//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Services.EquipmentService;

public sealed class EquipmentSetCatalog : IEquipmentSetCatalog, ISingletonService
{
    private sealed record WornSet(HashSet<short> Pieces, int[] Slots, WornEquipmentSet Bonus);

    // Keyed by the pieces of each set's first slot, so an ordinary piece costs one lookup.
    private readonly Dictionary<short, WornSet[]> _setsByPiece;

    public EquipmentSetCatalog(List<EquipmentSetDto> sets, List<EquipmentSetPieceDto> pieces, List<BCardDto> bCards, List<ItemDto> items)
    {
        var slots = items.ToDictionary(i => i.VNum, i => (int)i.EquipmentSlot);
        var effects = bCards.Where(b => b.EquipmentSetId.HasValue).ToLookup(b => b.EquipmentSetId.GetValueOrDefault());
        var setsById = sets.ToDictionary(s => s.EquipmentSetId);
        _setsByPiece = pieces
            .Where(p => slots.ContainsKey(p.ItemVNum))
            .GroupBy(p => p.EquipmentSetId)
            .Select(set => new WornSet(set.Select(p => p.ItemVNum).ToHashSet(),
                set.Select(p => slots[p.ItemVNum]).Distinct().ToArray(),
                new WornEquipmentSet(setsById[set.Key], effects[set.Key].ToArray())))
            .SelectMany(set => set.Pieces.Where(p => slots[p] == set.Slots[0]).Select(piece => (piece, set)))
            .GroupBy(s => s.piece, s => s.set)
            .ToDictionary(g => g.Key, g => g.ToArray());
    }

    public IEnumerable<WornEquipmentSet> GetWornSets(InventoryItemInstance?[] worn)
    {
        foreach (var piece in worn)
        {
            if (piece?.ItemInstance is not { } item || !_setsByPiece.TryGetValue(item.ItemVNum, out var sets))
            {
                continue;
            }

            foreach (var set in sets.Where(s => s.Slots.All(slot => slot < worn.Length
                && worn[slot]?.ItemInstance is { } other && s.Pieces.Contains(other.ItemVNum))))
            {
                yield return set.Bonus;
            }
        }
    }
}
