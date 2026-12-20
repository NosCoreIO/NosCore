//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Services.ItemGenerationService;

public interface IDropRarityService
{
    sbyte Roll(ItemDto item);
}

public sealed class DropRarityService(IRandomProvider random) : IDropRarityService
{
    // A roll of 0-999 below the bound gives the rarity; past the last bound the item stays at 0.
    private static readonly (int Bound, sbyte Rarity)[] Bands =
    [
        (20, 7), (30, 6), (50, 5), (100, 4), (150, 3), (300, 2), (400, 1), (600, 0), (700, -1), (800, -2),
    ];

    public sbyte Roll(ItemDto item)
    {
        if (item.ItemType is not (ItemType.Weapon or ItemType.Armor))
        {
            return 0;
        }

        var roll = random.Next(0, 1000);
        foreach (var (bound, rarity) in Bands)
        {
            if (roll < bound)
            {
                return rarity;
            }
        }

        return 0;
    }
}
