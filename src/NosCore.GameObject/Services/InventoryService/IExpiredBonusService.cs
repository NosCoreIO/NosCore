//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.InventoryService
{
    public interface IExpiredBonusService
    {
        // Ends every medal, booster and bag extension whose days have run out.
        Task RemoveExpiredAsync(PlayerComponentBundle player);
    }
}
