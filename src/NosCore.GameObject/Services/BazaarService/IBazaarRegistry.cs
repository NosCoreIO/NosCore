//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.Data.WebApi;

namespace NosCore.GameObject.Services.BazaarService
{
    public interface IBazaarRegistry
    {
        Task LoadAsync();
        Task<bool> RefreshAsync(long bazaarItemId);
        IEnumerable<BazaarLink> GetAll();
        BazaarLink? GetById(long bazaarItemId);
        IEnumerable<BazaarLink> GetBySellerId(long sellerId);
    }
}
