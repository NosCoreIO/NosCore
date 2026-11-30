//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.InventoryService
{
    public interface IExpiredItemService
    {
        // Takes off and deletes every carried item whose usage time has run out.
        Task RemoveExpiredAsync(PlayerComponentBundle player);
    }
}
