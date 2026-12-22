//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;

namespace NosCore.GameObject.Services.BazaarService
{
    public interface IBazaarService
    {
        // Shows a listing as it is stored now; false when it is no longer there.
        Task<bool> RefreshAsync(long id);

        // Refreshes the listings whose channel stopped, or could not reach the master, after changing them.
        Task RefreshMissedAsync();

        Task<int> DeleteUncollectedAsync();
    }
}
