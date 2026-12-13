//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ShopService;
using NosCore.Packets.ClientPackets.Shops;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Shops
{
    public class ShoppingPacketHandler(IShopOpeningService shopOpening)
        : PacketHandler<ShoppingPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(ShoppingPacket shoppingPacket, ClientSession clientSession) =>
            shopOpening.OpenAsync(clientSession, shoppingPacket);
    }
}
