//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ShopService;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Shop;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Shops
{
    public class MShopPacketHandler(IPersonalShopService personalShopService) : PacketHandler<MShopPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(MShopPacket mShopPacket, ClientSession clientSession)
        {
            if (!await personalShopService.CheckPlaceAsync(clientSession))
            {
                return;
            }

            switch (mShopPacket.Type)
            {
                case CreateShopPacketType.Open:
                    await personalShopService.OpenAsync(clientSession, mShopPacket.Name, mShopPacket.ItemList ?? []);
                    break;
                case CreateShopPacketType.Close:
                    await clientSession.Character.CloseShopAsync();
                    break;
                case CreateShopPacketType.Create:
                    await clientSession.SendPacketAsync(new IshopPacket());
                    break;
            }
        }
    }
}
