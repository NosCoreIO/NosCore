//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ClientPackets.Shops;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ShopService
{
    public interface IPersonalShopService
    {
        // Sends the refusal and returns false when the player may not run a shop where they stand.
        Task<bool> CheckPlaceAsync(ClientSession session);

        Task OpenAsync(ClientSession session, string? name, IEnumerable<MShopItemSubPacket?> items);
    }
}
