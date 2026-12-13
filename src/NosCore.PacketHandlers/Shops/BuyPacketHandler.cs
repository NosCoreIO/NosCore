//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ShopService;
using NosCore.Packets.ClientPackets.Shops;

namespace NosCore.PacketHandlers.Shops
{
    public class BuyPacketHandler(IShopBuyService shopBuyService) : PacketHandler<BuyPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(BuyPacket buyPacket, ClientSession clientSession) =>
            shopBuyService.BuyAsync(clientSession, buyPacket.VisualType, buyPacket.VisualId, buyPacket.Slot, buyPacket.Amount);
    }
}
