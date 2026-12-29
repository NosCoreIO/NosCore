//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Production;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Services.ProductionService;

// These stations are placed by players and have no MapNpcId in the imported recipes.
internal sealed record CookingStation(short Dialog, short Effect, IReadOnlyList<Recipe> Recipes)
{
    private static readonly Dictionary<short, CookingStation> Stations = new()
    {
        [956] = new(10023, 3015, [
            Dish(2290, 1, (2116, 3), (2294, 5)),
            Dish(2288, 50, (2115, 3), (2295, 10)),
            Dish(2289, 30, (2117, 3), (2295, 18))
        ]),
        [957] = new(10024, 3015, [
            Dish(2291, 1, (2116, 5), (2294, 5), (2296, 1)),
            Dish(2292, 50, (2114, 5), (2115, 5), (2295, 12)),
            Dish(2293, 30, (2117, 5), (2118, 5), (2295, 22))
        ]),
        [959] = new(10026, 0, [
            Dish(2309, 1, (2296, 1), (2307, 5), (2308, 5)),
            Dish(2303, 50, (2294, 5), (2307, 1), (2308, 5)),
            Dish(2310, 30, (2294, 5), (2307, 5), (2308, 1))
        ])
    };

    public static CookingStation? For(short npcVNum) => Stations.GetValueOrDefault(npcVNum);

    public IEnumerable<Recipe> AvailableRecipes(IItemCatalog catalog) =>
        Recipes.Where(r => catalog.GetItem(r.ItemVNum) != null && r.Items.All(i => catalog.GetItem(i.ItemVNum) != null));

    public Task OpenAsync(ClientSession session, IItemCatalog catalog) => session.SendPacketsAsync(new IPacket[]
    {
        new MlistPacket
        {
            ItemVNums = AvailableRecipes(catalog).Select(r => r.ItemVNum).ToList(),
            EndOfList = PdtsePacket.CookingMarker
        },
        new WopenPacket { Type = WindowType.Production2 }
    });

    private static Recipe Dish(short item, short amount, params (short Item, short Amount)[] materials) => new()
    {
        ItemVNum = item,
        Amount = amount,
        Items = materials.Select(m => new RecipeItemDto { ItemVNum = m.Item, Amount = m.Amount }).ToList()
    };
}
