//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Services.ProductionService
{
    public interface IChampionProductionService
    {
        bool IsChampionGear(ItemDto? item);

        bool HasOptions(IItemInstance sacrificed);

        IItemInstance Create(short itemVNum, short amount, IItemInstance sacrificed, bool keepsOptions);
    }
}
