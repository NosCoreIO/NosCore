//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.ShopService
{
    public interface IShopBuyService
    {
        Task BuyAsync(ClientSession session, VisualType visualType, long visualId, short slot, short? amount);
    }
}
